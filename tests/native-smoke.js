"use strict";

const fs = require("fs");
const path = require("path");
const { spawn } = require("child_process");

const projectRoot = path.resolve(__dirname, "..");
const smokeRoot = path.join(projectRoot, ".smoke");
const localRoot = path.join(smokeRoot, "local");
const apoConfig = path.join(smokeRoot, "apo-config");
const hostPath = path.join(projectRoot, "dist", "SurroundStudio.NativeHost.exe");
const activeConfig = path.join(apoConfig, "SurroundStudio", "active.txt");
const REQUEST_TIMEOUT_MS = 8000;

if (!smokeRoot.startsWith(projectRoot + path.sep)) {
  throw new Error("refusing to clean smoke path outside project");
}
fs.rmSync(smokeRoot, { recursive: true, force: true });
fs.mkdirSync(apoConfig, { recursive: true });

const child = spawn(hostPath, [], {
  env: {
    ...process.env,
    SURROUND_STUDIO_LOCAL_ROOT: localRoot,
    SURROUND_STUDIO_APO_CONFIG_PATH: apoConfig,
    SURROUND_STUDIO_APO_INSTALL_PATH: smokeRoot
  },
  stdio: ["pipe", "pipe", "pipe"]
});

let buffer = Buffer.alloc(0);
const pending = new Map();
child.stdout.on("data", (chunk) => {
  buffer = Buffer.concat([buffer, chunk]);
  while (buffer.length >= 4) {
    const length = buffer.readUInt32LE(0);
    if (length <= 0 || length > 1024 * 1024) {
      throw new Error("invalid native response length");
    }
    if (buffer.length < length + 4) break;
    const message = JSON.parse(buffer.subarray(4, length + 4).toString("utf8"));
    buffer = buffer.subarray(length + 4);
    const entry = pending.get(message.requestId);
    if (entry) {
      clearTimeout(entry.timeout);
      pending.delete(message.requestId);
      entry.resolve(message);
    }
  }
});

function request(type, payload = {}) {
  return new Promise((resolve, reject) => {
    const requestId = type + "-" + Date.now() + "-" + Math.random().toString(16).slice(2);
    const timeout = setTimeout(() => {
      pending.delete(requestId);
      reject(new Error("native request timeout: " + type));
    }, REQUEST_TIMEOUT_MS);
    pending.set(requestId, { resolve, reject, timeout });
    const message = Buffer.from(JSON.stringify({ requestId, type, ...payload }), "utf8");
    const frame = Buffer.alloc(message.length + 4);
    frame.writeUInt32LE(message.length, 0);
    message.copy(frame, 4);
    child.stdin.write(frame);
  });
}

function readActive() {
  return fs.readFileSync(activeConfig, "utf8");
}

function assertIncludes(text, tokens) {
  for (const token of tokens) {
    if (!text.includes(token)) throw new Error("missing APO token: " + token);
  }
}

function assertSafeCopyGrammar(text) {
  const copyLines = text.split(/\r?\n/u).filter((line) => line.startsWith("Copy:"));
  if (copyLines.length === 0) throw new Error("no Copy lines generated");
  for (const line of copyLines) {
    if (/\*[A-Z0-9]+-\d/iu.test(line)) {
      throw new Error("unsafe subtraction in Equalizer APO Copy expression: " + line);
    }
    if (line.includes("-0.") && !line.includes("+-0.")) {
      throw new Error("negative Copy coefficient is not separated with +: " + line);
    }
  }
}

(async () => {
  const ping = await request("ping");
  if (!ping.ok || ping.payload.protocolVersion !== 2) throw new Error("protocol handshake failed");

  await request("setEnabled", { enabled: true });
  const playback = await request("playback", {
    playback: {
      domain: "music.yandex.ru",
      url: "https://music.yandex.ru/",
      title: "Smoke Track",
      artist: "Smoke Artist",
      album: "Tests",
      playing: true
    }
  });
  if (!playback.ok || !playback.payload.state.effectiveActive) {
    throw new Error("DSP did not become active");
  }

  const activeText = readActive();
  assertIncludes(activeText, [
    "Device: all",
    "Stage: pre-mix",
    "If: outputChannelCount >= 6 and (inputChannelCount == 2 or inputChannelCount == 6)",
    "Copy: L=",
    " LFE=",
    " RL=",
    " RR=",
    "Channel: LFE",
    "Stage: post-mix"
  ]);
  if (!activeText.includes("+-")) {
    throw new Error("spatial profile no longer extracts stereo ambience");
  }
  assertSafeCopyGrammar(activeText);
  if (activeText.includes("Smoke Track") || activeText.includes("Smoke Artist") || /https?:\/\//iu.test(activeText)) {
    throw new Error("track metadata leaked into APO config");
  }

  const gainSettings = { ...playback.payload.state.settings, rearOutputGainDb: 2 };
  const rearGain = await request("saveSettings", { settings: gainSettings });
  if (!rearGain.ok) throw new Error("Spatial rear output gain was not saved");
  assertIncludes(readActive(), [
    "# Spatial post-matrix rear output gain",
    "Channel: RL RR",
    "Preamp: 2 dB"
  ]);

  const nativePreset = await request("applyPreset", { presetName: "native51" });
  if (!nativePreset.ok) throw new Error("native51 preset failed");
  const nativeText = readActive();
  if (nativeText.includes("outputChannelCount >= 6")) {
    throw new Error("native51 unexpectedly rematrixes discrete channels");
  }
  assertIncludes(nativeText, ["Stage: post-mix", "Channel: ALL"]);

  const disallowed = await request("playback", {
    playback: {
      domain: "example.com",
      url: "https://example.com/",
      title: "Not allowed",
      artist: "",
      album: "",
      playing: true
    }
  });
  if (!disallowed.ok || disallowed.payload.state.effectiveActive) {
    throw new Error("disallowed domain activated DSP");
  }
  if (!readActive().includes("# BYPASS")) throw new Error("disallowed domain did not write bypass");

  child.stdin.end();
  await new Promise((resolve, reject) => {
    const timeout = setTimeout(() => reject(new Error("native host did not exit")), REQUEST_TIMEOUT_MS);
    child.once("exit", (code) => {
      clearTimeout(timeout);
      code === 0 ? resolve() : reject(new Error("host exit " + code));
    });
  });

  if (!readActive().includes("# BYPASS")) throw new Error("disconnect did not restore bypass");
  process.stdout.write("native-smoke: ok\n");
})().catch((error) => {
  child.kill();
  for (const entry of pending.values()) clearTimeout(entry.timeout);
  process.stderr.write((error.stack || error.message) + "\n");
  process.exitCode = 1;
});
