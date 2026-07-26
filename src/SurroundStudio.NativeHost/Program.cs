using System.Buffers.Binary;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using SurroundStudio.Core;

namespace SurroundStudio.NativeHost;

internal static class Program
{
    private const int MaximumMessageBytes = 256 * 1024;
    private const int ProtocolVersion = 2;

    private static int Main()
    {
        Directory.CreateDirectory(AppPaths.LocalRoot);
        var controller = new StudioController();
        var connected = false;

        try
        {
            try
            {
                controller.ResetRuntime();
            }
            catch (Exception error)
            {
                Log("Startup bypass: " + error);
            }

            using var input = Console.OpenStandardInput();
            using var output = Console.OpenStandardOutput();

            while (TryReadMessage(input, out var requestJson))
            {
                if (!connected)
                {
                    connected = true;
                    try
                    {
                        controller.SetExtensionConnected(true);
                    }
                    catch (Exception error)
                    {
                        Log("Connection state: " + error);
                    }
                }

                var response = HandleRequest(controller, requestJson);
                WriteMessage(output, response);
            }
            return 0;
        }
        catch (Exception error)
        {
            Log(error.ToString());
            return 1;
        }
        finally
        {
            if (connected)
            {
                try
                {
                    controller.SetExtensionConnected(false);
                }
                catch (Exception error)
                {
                    Log("Disconnect bypass: " + error);
                }
            }
        }
    }

    private static object HandleRequest(StudioController controller, string requestJson)
    {
        string requestId = string.Empty;
        try
        {
            using var document = JsonDocument.Parse(
                requestJson,
                new JsonDocumentOptions { MaxDepth = 16, AllowTrailingCommas = false });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidDataException("Native-сообщение должно быть JSON-объектом.");
            }

            requestId = Limit(ReadString(root, "requestId"), 160);
            var type = Limit(ReadString(root, "type"), 80);
            if (requestId.Length == 0 || type.Length == 0)
            {
                throw new InvalidDataException("В сообщении отсутствуют requestId или type.");
            }

            return type switch
            {
                "ping" => Success(requestId, new
                {
                    pong = true,
                    protocolVersion = ProtocolVersion,
                    product = "KAI 5.1"
                }),
                "getState" => Success(requestId, new { state = controller.GetState() }),
                "getDiagnostics" => Success(requestId, new
                {
                    state = controller.GetState(),
                    diagnostics = controller.GetDiagnostics()
                }),
                "setEnabled" => Success(requestId, new
                {
                    state = controller.SetEnabled(ReadBoolean(root, "enabled"))
                }),
                "applyPreset" => Success(requestId, new
                {
                    state = controller.ApplyPreset(ReadString(root, "presetName"))
                }),
                "saveSettings" => Success(requestId, new
                {
                    state = controller.SaveSettings(ReadObject<StudioSettings>(root, "settings"))
                }),
                "playback" => Success(requestId, new
                {
                    state = controller.UpdatePlayback(ReadObject<PlaybackMetadata>(root, "playback"))
                }),
                "rebuild" => Success(requestId, new { state = controller.RebuildConfig() }),
                "openApp" => Success(requestId, new { started = OpenDesktopApp() }),
                _ => Failure(requestId, "Неизвестная команда Native Host: " + type)
            };
        }
        catch (Exception error)
        {
            Log("Request error: " + error);
            return Failure(requestId, error.Message);
        }
    }

    private static object Success(string requestId, object payload) => new
    {
        requestId,
        ok = true,
        payload
    };

    private static object Failure(string requestId, string error) => new
    {
        requestId,
        ok = false,
        error
    };

    private static T ReadObject<T>(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var property))
        {
            throw new InvalidDataException("В сообщении отсутствует поле " + name + ".");
        }
        return property.Deserialize<T>(StateStore.JsonOptions)
            ?? throw new InvalidDataException("Не удалось прочитать поле " + name + ".");
    }

    private static string ReadString(JsonElement root, string name) =>
        root.TryGetProperty(name, out var property) && property.ValueKind == JsonValueKind.String
            ? property.GetString() ?? string.Empty
            : string.Empty;

    private static bool ReadBoolean(JsonElement root, string name) =>
        root.TryGetProperty(name, out var property) &&
        (property.ValueKind == JsonValueKind.True ||
         (property.ValueKind == JsonValueKind.String &&
          bool.TryParse(property.GetString(), out var parsed) &&
          parsed));

    private static bool TryReadMessage(Stream input, out string json)
    {
        json = string.Empty;
        Span<byte> lengthBuffer = stackalloc byte[4];
        var firstByte = input.ReadByte();
        if (firstByte < 0)
        {
            return false;
        }
        lengthBuffer[0] = (byte)firstByte;
        ReadExactly(input, lengthBuffer[1..]);
        var length = BinaryPrimitives.ReadInt32LittleEndian(lengthBuffer);
        if (length <= 0 || length > MaximumMessageBytes)
        {
            throw new InvalidDataException("Недопустимый размер native-сообщения: " + length);
        }

        var payload = new byte[length];
        ReadExactly(input, payload);
        json = Encoding.UTF8.GetString(payload);
        return true;
    }

    private static void WriteMessage(Stream output, object response)
    {
        var payload = JsonSerializer.SerializeToUtf8Bytes(response, StateStore.JsonOptions);
        Span<byte> lengthBuffer = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(lengthBuffer, payload.Length);
        output.Write(lengthBuffer);
        output.Write(payload);
        output.Flush();
    }

    private static void ReadExactly(Stream input, Span<byte> buffer)
    {
        var offset = 0;
        while (offset < buffer.Length)
        {
            var read = input.Read(buffer[offset..]);
            if (read <= 0)
            {
                throw new EndOfStreamException("Native-сообщение оборвалось до конца кадра.");
            }
            offset += read;
        }
    }

    private static bool OpenDesktopApp()
    {
        var appPath = Path.Combine(AppContext.BaseDirectory, "SurroundStudio.App.exe");
        if (!File.Exists(appPath))
        {
            return false;
        }
        Process.Start(new ProcessStartInfo(appPath) { UseShellExecute = true });
        return true;
    }

    private static string Limit(string value, int length) =>
        value.Length <= length ? value : value[..length];

    private static void Log(string message)
    {
        try
        {
            File.AppendAllText(
                AppPaths.LogPath,
                $"{DateTime.UtcNow:O} {message}{Environment.NewLine}",
                Encoding.UTF8);
        }
        catch
        {
            // Native Messaging stdout must remain protocol-only.
        }
    }
}
