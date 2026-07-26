using System.Globalization;

namespace SurroundStudio.App;

internal sealed record UiTranslation(string English, string German, string French);

internal static class LanguagePreference
{
    private static readonly string PreferencePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SurroundStudio",
        "ui-language.txt");

    public static string Current { get; private set; } = Read();

    public static IReadOnlyList<(string Code, string Name)> Choices { get; } = new[]
    {
        ("ru", "Русский"),
        ("en", "English"),
        ("de", "Deutsch"),
        ("fr", "Français")
    };

    public static void Save(string language)
    {
        Current = Normalize(language);
        Directory.CreateDirectory(Path.GetDirectoryName(PreferencePath)!);
        File.WriteAllText(PreferencePath, Current);
    }

    private static string Read()
    {
        try
        {
            if (File.Exists(PreferencePath))
            {
                return Normalize(File.ReadAllText(PreferencePath).Trim());
            }
        }
        catch
        {
            // Use the Windows UI language if the preference file is unavailable.
        }

        var systemLanguage = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        return systemLanguage is "ru" or "en" or "de" or "fr" ? systemLanguage : "en";
    }

    private static string Normalize(string language) =>
        language.Trim().ToLowerInvariant() is "ru" or "de" or "fr" ? language.Trim().ToLowerInvariant() : "en";
}

internal static class UiText
{
    private static readonly IReadOnlyDictionary<string, UiTranslation> Translations =
        new Dictionary<string, UiTranslation>(StringComparer.Ordinal)
        {
            ["ПОДКЛЮЧЕНИЕ"] = new("CONNECTION", "VERBINDUNG", "CONNEXION"),
            ["Все изменения сохранены"] = new("All changes saved", "Alle Änderungen gespeichert", "Toutes les modifications sont enregistrées"),
            ["Нет активного трека"] = new("No active track", "Kein aktiver Titel", "Aucune piste active"),
            ["Расширение не подключено"] = new("Extension not connected", "Erweiterung nicht verbunden", "Extension non connectée"),
            ["Профиль: обход"] = new("Profile: bypass", "Profil: Umgehung", "Profil : contournement"),
            ["Профиль: "] = new("Profile: ", "Profil: ", "Profil : "),
            ["Диагностика ещё не запускалась."] = new("Diagnostics have not been run yet.", "Die Diagnose wurde noch nicht ausgeführt.", "Le diagnostic n’a pas encore été lancé."),
            ["Применить"] = new("Apply", "Anwenden", "Appliquer"),
            ["Включить обработку DSP"] = new("Enable DSP processing", "DSP-Verarbeitung aktivieren", "Activer le traitement DSP"),
            ["Автоматически отключать DSP вне поддерживаемых сайтов"] = new("Disable DSP automatically outside supported sites", "DSP außerhalb unterstützter Websites automatisch deaktivieren", "Désactiver automatiquement le DSP hors des sites pris en charge"),
            ["Преобразовывать стерео в 5.1"] = new("Convert stereo to 5.1", "Stereo in 5.1 umwandeln", "Convertir la stéréo en 5.1"),
            ["Применять trim и задержки по расстоянию"] = new("Apply trim and distance delays", "Trim und Laufzeitverzögerungen anwenden", "Appliquer le trim et les délais selon la distance"),
            ["Бас-менеджмент для синтезированного 5.1"] = new("Bass management for synthesized 5.1", "Bassmanagement für synthetisiertes 5.1", "Gestion des basses pour le 5.1 synthétisé"),
            ["Включить встроенный эквалайзер"] = new("Enable built-in equalizer", "Integrierten Equalizer aktivieren", "Activer l’égaliseur intégré"),
            ["Микс и профили"] = new("Mix and profiles", "Mix und Profile", "Mixage et profils"),
            ["Калибровка комнаты"] = new("Room calibration", "Raumkalibrierung", "Calibration de la pièce"),
            ["Сайты и правила"] = new("Sites and rules", "Websites und Regeln", "Sites et règles"),
            ["Диагностика"] = new("Diagnostics", "Diagnose", "Diagnostic"),
            ["Раздел KAI 5.1"] = new("KAI 5.1 section", "KAI 5.1-Bereich", "Section KAI 5.1"),
            ["Текущий раздел KAI 5.1"] = new("Current KAI 5.1 section", "Aktueller KAI 5.1-Bereich", "Section KAI 5.1 actuelle"),
            ["DSP работает локально в Windows.\nРасширение передаёт только\nметаданные и play/pause."] = new(
                "DSP runs locally in Windows.\nThe extension sends only\nmetadata and play/pause.",
                "DSP läuft lokal in Windows.\nDie Erweiterung sendet nur\nMetadaten und Play/Pause.",
                "Le DSP fonctionne localement sous Windows.\nL’extension transmet uniquement\nles métadonnées et lecture/pause."),
            ["Светлая тема"] = new("Light theme", "Helles Design", "Thème clair"),
            ["Тёмная тема"] = new("Dark theme", "Dunkles Design", "Thème sombre"),
            ["KAI 5.1 · локальная версия"] = new("KAI 5.1 · local edition", "KAI 5.1 · lokale Version", "KAI 5.1 · version locale"),
            ["Язык интерфейса"] = new("Interface language", "Oberflächensprache", "Langue de l’interface"),
            ["Управление пространственным звуком"] = new("Spatial audio control", "Raumklang-Steuerung", "Contrôle du son spatial"),
            ["Chrome → Equalizer APO → физический выход 5.1"] = new("Chrome → Equalizer APO → physical 5.1 output", "Chrome → Equalizer APO → physischer 5.1-Ausgang", "Chrome → Equalizer APO → sortie physique 5.1"),
            ["KAI Spatial заполняет шесть каналов из браузерного стерео, даже когда Chrome сообщает пустой 6-канальный контейнер. Для настоящего дискретного 5.1 выбери Native 5.1."] = new(
                "KAI Spatial fills all six channels from browser stereo even when Chrome reports an otherwise empty six-channel container. Select Native 5.1 for genuine discrete 5.1.",
                "KAI Spatial füllt alle sechs Kanäle aus Browser-Stereo, selbst wenn Chrome einen ansonsten leeren Sechskanal-Container meldet. Wähle Native 5.1 für echtes diskretes 5.1.",
                "KAI Spatial remplit les six canaux à partir de la stéréo du navigateur, même lorsque Chrome signale un conteneur six canaux autrement vide. Sélectionnez Native 5.1 pour un véritable signal 5.1 discret."),
            ["Сейчас играет"] = new("Now playing", "Aktuelle Wiedergabe", "Lecture en cours"),
            ["Состояние тракта"] = new("Signal path", "Signalweg", "Chaîne du signal"),
            ["Автоматический режим включает APO только во время воспроизведения на разрешённом сайте."] = new(
                "Automatic mode enables APO only while media is playing on an allowed site.",
                "Der Automatikmodus aktiviert APO nur während der Wiedergabe auf einer erlaubten Website.",
                "Le mode automatique active APO uniquement pendant la lecture sur un site autorisé."),
            ["Вернуть исходные настройки"] = new("Restore defaults", "Werkseinstellungen", "Réglages par défaut"),
            ["Вернуть все исходные настройки KAI 5.1? Профили, уровни, калибровка, встроенный EQ, привязки Room EQ и правила будут сброшены. Импортированные TXT-файлы останутся на диске."] = new(
                "Restore all KAI 5.1 defaults? Profiles, levels, calibration, built-in EQ, Room EQ links and rules will be reset. Imported TXT files will remain on disk.",
                "Alle KAI-5.1-Standardeinstellungen wiederherstellen? Profile, Pegel, Kalibrierung, integrierter EQ, Room-EQ-Verknüpfungen und Regeln werden zurückgesetzt. Importierte TXT-Dateien bleiben auf dem Datenträger.",
                "Rétablir tous les réglages par défaut de KAI 5.1 ? Les profils, niveaux, la calibration, l’égaliseur intégré, les liens Room EQ et les règles seront réinitialisés. Les fichiers TXT importés resteront sur le disque."),
            ["Сброс настроек"] = new("Reset settings", "Einstellungen zurücksetzen", "Réinitialiser les réglages"),
            ["Исходные настройки восстановлены"] = new("Defaults restored", "Standardeinstellungen wiederhergestellt", "Réglages par défaut restaurés"),
            ["Профиль звучания"] = new("Sound profile", "Klangprofil", "Profil sonore"),
            ["Выбранный профиль"] = new("Selected profile", "Ausgewähltes Profil", "Profil sélectionné"),
            ["Выбор меняет значения в форме. Нажми «Применить», чтобы записать их в Equalizer APO."] = new(
                "The selection changes the values in the form. Click Apply to write them to Equalizer APO.",
                "Die Auswahl ändert die Werte im Formular. Klicke auf Anwenden, um sie in Equalizer APO zu schreiben.",
                "La sélection modifie les valeurs du formulaire. Cliquez sur Appliquer pour les écrire dans Equalizer APO."),
            ["Уровни и пространство"] = new("Levels and space", "Pegel und Raum", "Niveaux et espace"),
            ["Живой сигнал 5.1"] = new("Live 5.1 signal", "5.1-Livesignal", "Signal 5.1 en direct"),
            ["Фактические пики каналов стандартного аудиовыхода Windows. Индикатор ничего не меняет в системной громкости."] = new(
                "Actual channel peaks from the default Windows audio output. The meter does not change system volume.",
                "Tatsächliche Kanalspitzen des Windows-Standardausgangs. Die Anzeige ändert die Systemlautstärke nicht.",
                "Niveaux de crête réels des canaux de la sortie Windows par défaut. L’indicateur ne modifie pas le volume système."),
            ["Ожидание данных от аудиовыхода…"] = new("Waiting for audio output data…", "Warten auf Audiodaten…", "En attente des données audio…"),
            ["Поканальные уровни аудиовыхода"] = new("Audio output channel levels", "Kanalpegel des Audioausgangs", "Niveaux des canaux de sortie audio"),
            ["Измерение недоступно — Windows не вернула уровни сигнала."] = new(
                "Metering unavailable — Windows did not return signal levels.",
                "Messung nicht verfügbar — Windows hat keine Signalpegel zurückgegeben.",
                "Mesure indisponible — Windows n’a renvoyé aucun niveau de signal."),
            ["Стандартный аудиовыход Windows"] = new("Default Windows audio output", "Windows-Standardaudioausgang", "Sortie audio Windows par défaut"),
            ["поканальный мониторинг"] = new("per-channel metering", "kanalweise Messung", "mesure par canal"),
            ["требуется выход 5.1"] = new("5.1 output required", "5.1-Ausgang erforderlich", "sortie 5.1 requise"),
            ["Не удалось определить конфигурацию аудиовыхода."] = new(
                "Could not determine the audio output configuration.",
                "Die Konfiguration des Audioausgangs konnte nicht ermittelt werden.",
                "Impossible de déterminer la configuration de la sortie audio."),
            ["KAI автоматически ограничивает небезопасное усиление, сохраняя запас до цифровой перегрузки."] = new(
                "KAI automatically limits unsafe gain while preserving headroom before digital clipping.",
                "KAI begrenzt unsichere Verstärkung automatisch und bewahrt dabei Reserve vor digitalem Clipping.",
                "KAI limite automatiquement les gains dangereux tout en conservant une marge avant l’écrêtage numérique."),
            ["Общая громкость"] = new("Master volume", "Gesamtlautstärke", "Volume général"),
            ["Общий уровень"] = new("Overall level", "Gesamtpegel", "Niveau général"),
            ["Дополнительное снижение"] = new("Additional attenuation", "Zusätzliche Absenkung", "Atténuation supplémentaire"),
            ["0 дБ — максимальный безопасный уровень. Для общей громкости используй Windows или усилитель."] = new("0 dB is the maximum safe level. Use Windows or your amplifier for overall volume.", "0 dB ist der maximale sichere Pegel. Verwende Windows oder deinen Verstärker für die Gesamtlautstärke.", "0 dB est le niveau maximal sûr. Utilisez Windows ou votre amplificateur pour le volume général."),
            ["Запас до перегрузки"] = new("Clipping headroom", "Übersteuerungsreserve", "Marge avant écrêtage"),
            ["Фронты L/R"] = new("Front L/R", "Front L/R", "Avant G/D"),
            ["Центр"] = new("Center", "Center", "Centre"),
            ["Тылы"] = new("Surrounds", "Surround-Lautsprecher", "Surrounds"),
            ["Только фронты (стерео)"] = new("Front speakers only (stereo)", "Nur Frontlautsprecher (Stereo)", "Enceintes avant uniquement (stéréo)"),
            ["СТЕРЕО"] = new("STEREO", "STEREO", "STÉRÉO"),
            ["Сабвуфер / LFE"] = new("Subwoofer / LFE", "Subwoofer / LFE", "Caisson / LFE"),
            ["Разделение тылов"] = new("Surround separation", "Surround-Trennung", "Séparation des surrounds"),
            ["Дополнительная задержка тылов"] = new("Additional surround delay", "Zusätzliche Surround-Verzögerung", "Délai surround supplémentaire"),
            ["Встроенный эквалайзер"] = new("Built-in equalizer", "Integrierter Equalizer", "Égaliseur intégré"),
            ["Глобальная настройка тембра для всех шести каналов. Работает отдельно от Room EQ и автоматически учитывается в запасе до перегрузки."] = new(
                "Global tone shaping for all six channels. It works independently of Room EQ and is automatically included in clipping headroom.",
                "Globale Klangregelung für alle sechs Kanäle. Sie arbeitet unabhängig vom Room EQ und wird automatisch in der Übersteuerungsreserve berücksichtigt.",
                "Réglage tonal global des six canaux. Il fonctionne indépendamment du Room EQ et est automatiquement pris en compte dans la marge avant écrêtage."),
            ["Ровный"] = new("Flat", "Linear", "Plat"),
            ["Тёплый"] = new("Warm", "Warm", "Chaleureux"),
            ["Вокал"] = new("Vocal", "Stimme", "Voix"),
            ["Детальный"] = new("Detailed", "Detailreich", "Détaillé"),
            ["Больше баса"] = new("More bass", "Mehr Bass", "Plus de basses"),
            ["Сбросить в 0 дБ"] = new("Reset to 0 dB", "Auf 0 dB zurücksetzen", "Réinitialiser à 0 dB"),
            ["Полоса эквалайзера {0} Гц"] = new("{0} Hz equalizer band", "Equalizer-Band {0} Hz", "Bande d’égaliseur {0} Hz"),
            ["дБ"] = new("dB", "dB", "dB"),
            ["мс"] = new("ms", "ms", "ms"),
            ["Расстояния задают физическую задержку, trim выравнивает громкость, а необязательные REW-фильтры подключаются отдельно к каждому каналу."] = new(
                "Distances set physical delay, trim balances volume, and optional REW filters are connected separately for each channel.",
                "Abstände bestimmen die physische Verzögerung, Trim gleicht die Lautstärke aus und optionale REW-Filter werden je Kanal separat eingebunden.",
                "Les distances définissent le délai physique, le trim équilibre le volume et les filtres REW facultatifs sont associés séparément à chaque canal."),
            ["Что такое Room EQ?"] = new("What is Room EQ?", "Was ist Room EQ?", "Qu’est-ce que Room EQ ?"),
            ["Room EQ — необязательная коррекция акустики комнаты. Сначала измерь каждую колонку микрофоном в REW, экспортируй фильтры Equalizer APO в TXT и импортируй соответствующий файл для канала. Это не встроенный эквалайзер тембра: без измерений оставь «Нет фильтра». Раздел не нужен для обычного стерео→5.1."] = new(
                "Room EQ is optional correction for room acoustics. First measure every speaker with a microphone in REW, export Equalizer APO filters as TXT, then import the matching file for each channel. It is not the built-in tone equalizer: without measurements, leave No filter. This section is not required for normal stereo-to-5.1 upmixing.",
                "Room EQ ist eine optionale Korrektur der Raumakustik. Miss zuerst jeden Lautsprecher mit einem Mikrofon in REW, exportiere die Equalizer-APO-Filter als TXT und importiere die passende Datei je Kanal. Es ist nicht der integrierte Klang-EQ: ohne Messung bleibt Kein Filter. Für normales Stereo-zu-5.1 ist dieser Bereich nicht erforderlich.",
                "Room EQ est une correction facultative de l’acoustique de la pièce. Mesurez d’abord chaque enceinte avec un microphone dans REW, exportez les filtres Equalizer APO en TXT, puis importez le fichier correspondant à chaque canal. Ce n’est pas l’égaliseur tonal intégré : sans mesure, laissez Aucun filtre. Cette section n’est pas nécessaire pour un upmix stéréo vers 5.1 normal."),
            ["Колонки"] = new("Speakers", "Lautsprecher", "Enceintes"),
            ["Измеряй расстояние от точки прослушивания до акустического центра каждой колонки."] = new(
                "Measure the distance from the listening position to the acoustic center of each speaker.",
                "Miss den Abstand von der Hörposition zum akustischen Zentrum jedes Lautsprechers.",
                "Mesurez la distance entre la position d’écoute et le centre acoustique de chaque enceinte."),
            ["Канал"] = new("Channel", "Kanal", "Canal"),
            ["Trim, дБ"] = new("Trim, dB", "Trim, dB", "Trim, dB"),
            ["Расстояние, м"] = new("Distance, m", "Abstand, m", "Distance, m"),
            ["Импорт"] = new("Import", "Import", "Import"),
            ["Действие"] = new("Action", "Aktion", "Action"),
            ["Фронт левый"] = new("Front left", "Front links", "Avant gauche"),
            ["Фронт правый"] = new("Front right", "Front rechts", "Avant droit"),
            ["Сабвуфер"] = new("Subwoofer", "Subwoofer", "Caisson"),
            ["Тыл левый"] = new("Surround left", "Surround links", "Surround gauche"),
            ["Тыл правый"] = new("Surround right", "Surround rechts", "Surround droit"),
            ["Нет фильтра · необязательно"] = new("No filter · optional", "Kein Filter · optional", "Aucun filtre · facultatif"),
            ["Фильтр REW активен"] = new("REW filter active", "REW-Filter aktiv", "Filtre REW actif"),
            ["Импорт REW"] = new("Import REW", "REW importieren", "Importer REW"),
            ["Заменить"] = new("Replace", "Ersetzen", "Remplacer"),
            ["Удалить EQ"] = new("Remove EQ", "EQ entfernen", "Supprimer l’EQ"),
            ["Кроссоверы"] = new("Crossovers", "Frequenzweichen", "Fréquences de coupure"),
            ["Бас-менеджмент работает только внутри синтезированного стерео→5.1 и не перезаписывает дискретный LFE настоящего 5.1."] = new(
                "Bass management works only inside synthesized stereo→5.1 and does not overwrite the discrete LFE of genuine 5.1.",
                "Das Bassmanagement arbeitet nur im synthetisierten Stereo→5.1 und überschreibt nicht den diskreten LFE von echtem 5.1.",
                "La gestion des basses ne fonctionne que dans le stéréo→5.1 synthétisé et ne remplace pas le LFE discret du vrai 5.1."),
            ["Задние RL/RR (типичная 5.1)"] = new("Rear RL/RR (typical 5.1)", "Hinten RL/RR (typisches 5.1)", "Arrière RL/RR (5.1 typique)"),
            ["Боковые SL/SR"] = new("Side SL/SR", "Seitlich SL/SR", "Latéraux SL/SR"),
            ["Автоматически (рекомендуется)"] = new("Automatic (recommended)", "Automatisch (empfohlen)", "Automatique (recommandé)"),
            ["Физическая раскладка"] = new("Physical layout", "Physische Anordnung", "Disposition physique"),
            ["Фронты HP"] = new("Front HP", "Front-HP", "HP avant"),
            ["Центр HP"] = new("Center HP", "Center-HP", "HP central"),
            ["Тылы HP"] = new("Surround HP", "Surround-HP", "HP surround"),
            ["Сабвуфер LP"] = new("Subwoofer LP", "Subwoofer-LP", "LP caisson"),
            ["Гц"] = new("Hz", "Hz", "Hz"),
            ["Расширение передаёт только домен, название и исполнителя. Аудио остаётся в Windows и никуда не загружается."] = new(
                "The extension sends only the domain, title and artist. Audio stays in Windows and is never uploaded.",
                "Die Erweiterung sendet nur Domain, Titel und Interpret. Das Audio bleibt in Windows und wird nirgendwo hochgeladen.",
                "L’extension transmet uniquement le domaine, le titre et l’artiste. L’audio reste dans Windows et n’est jamais envoyé."),
            ["Разрешённые сайты"] = new("Allowed sites", "Erlaubte Websites", "Sites autorisés"),
            ["Один домен на строку. Автоматический режим не затронет остальные сайты."] = new(
                "One domain per line. Automatic mode will not affect other sites.",
                "Eine Domain pro Zeile. Der Automatikmodus beeinflusst keine anderen Websites.",
                "Un domaine par ligne. Le mode automatique n’affectera pas les autres sites."),
            ["Автопрофили"] = new("Automatic profiles", "Automatische Profile", "Profils automatiques"),
            ["Все непустые условия строки должны совпасть. Пример: music.yandex.ru + Hans Zimmer → Immersive."] = new(
                "All non-empty conditions in a row must match. Example: music.yandex.ru + Hans Zimmer → Immersive.",
                "Alle nicht leeren Bedingungen einer Zeile müssen übereinstimmen. Beispiel: music.yandex.ru + Hans Zimmer → Immersive.",
                "Toutes les conditions non vides d’une ligne doivent correspondre. Exemple : music.yandex.ru + Hans Zimmer → Immersive."),
            ["Добавить правило"] = new("Add rule", "Regel hinzufügen", "Ajouter une règle"),
            ["Удалить выбранное"] = new("Remove selected", "Auswahl entfernen", "Supprimer la sélection"),
            ["Вкл"] = new("On", "Ein", "Actif"),
            ["Домен"] = new("Domain", "Domain", "Domaine"),
            ["Исполнитель"] = new("Artist", "Interpret", "Artiste"),
            ["Название"] = new("Title", "Titel", "Titre"),
            ["Профиль"] = new("Profile", "Profil", "Profil"),
            ["Проверка конфигурации 5.1, подключения Equalizer APO и связи расширения с локальной программой."] = new(
                "Checks the 5.1 configuration, Equalizer APO connection, and the extension link to the local app.",
                "Prüft die 5.1-Konfiguration, die Equalizer-APO-Anbindung und die Verbindung der Erweiterung zur lokalen App.",
                "Vérifie la configuration 5.1, la connexion à Equalizer APO et le lien entre l’extension et l’application locale."),
            ["Состояние системы"] = new("System status", "Systemstatus", "État du système"),
            ["Обновить"] = new("Refresh", "Aktualisieren", "Actualiser"),
            ["Звук Windows"] = new("Windows Sound", "Windows-Sound", "Son Windows"),
            ["Папка APO"] = new("APO folder", "APO-Ordner", "Dossier APO"),
            ["Копировать отчёт"] = new("Copy report", "Bericht kopieren", "Copier le rapport"),
            ["Отчёт скопирован"] = new("Report copied", "Bericht kopiert", "Rapport copié"),
            ["Порядок проверки"] = new("Verification steps", "Prüfschritte", "Étapes de vérification"),
            ["1. В Windows выбери конфигурацию «5.1 Surround».\n2. В Device Selector подключи Equalizer APO к активным колонкам Realtek/HDMI.\n3. Перезапусти аудиослужбу или компьютер и проверь шесть каналов тестом Windows.\n4. Только после этого настраивай уровни, расстояния и REW."] = new(
                "1. Select the “5.1 Surround” configuration in Windows.\n2. In Device Selector, connect Equalizer APO to the active Realtek/HDMI speakers.\n3. Restart the audio service or the PC and verify all six channels with the Windows test.\n4. Only then configure levels, distances and REW.",
                "1. Wähle in Windows die Konfiguration „5.1 Surround“.\n2. Verbinde Equalizer APO im Device Selector mit den aktiven Realtek-/HDMI-Lautsprechern.\n3. Starte den Audiodienst oder den PC neu und prüfe alle sechs Kanäle mit dem Windows-Test.\n4. Konfiguriere erst danach Pegel, Abstände und REW.",
                "1. Sélectionnez la configuration « 5.1 Surround » dans Windows.\n2. Dans Device Selector, associez Equalizer APO aux enceintes Realtek/HDMI actives.\n3. Redémarrez le service audio ou le PC, puis vérifiez les six canaux avec le test Windows.\n4. Configurez ensuite seulement les niveaux, les distances et REW."),
            ["Не удалось применить конфиг"] = new("Could not apply configuration", "Konfiguration konnte nicht angewendet werden", "Impossible d’appliquer la configuration"),
            ["Изменения применены"] = new("Changes applied", "Änderungen angewendet", "Modifications appliquées"),
            ["Профиль KAI 5.1"] = new("KAI 5.1 profile", "KAI 5.1-Profil", "Profil KAI 5.1"),
            ["Equalizer APO / REW (*.txt)|*.txt|Все файлы (*.*)|*.*"] = new(
                "Equalizer APO / REW (*.txt)|*.txt|All files (*.*)|*.*",
                "Equalizer APO / REW (*.txt)|*.txt|Alle Dateien (*.*)|*.*",
                "Equalizer APO / REW (*.txt)|*.txt|Tous les fichiers (*.*)|*.*"),
            ["ОШИБКА DSP"] = new("DSP ERROR", "DSP-FEHLER", "ERREUR DSP"),
            ["ОЖИДАНИЕ"] = new("STANDBY", "BEREIT", "EN ATTENTE"),
            ["DSP ВЫКЛ"] = new("DSP OFF", "DSP AUS", "DSP DÉSACTIVÉ"),
            ["воспроизведение"] = new("playing", "Wiedergabe", "lecture"),
            ["пауза"] = new("paused", "pausiert", "pause"),
            ["Расширение подключено · ожидание стриминга"] = new("Extension connected · waiting for playback", "Erweiterung verbunden · wartet auf Wiedergabe", "Extension connectée · en attente de lecture"),
            ["ошибка"] = new("error", "Fehler", "erreur"),
            ["обход"] = new("bypass", "Umgehung", "contournement"),
            ["ГОТОВО К РАБОТЕ"] = new("READY", "BETRIEBSBEREIT", "PRÊT"),
            ["ТРЕБУЕТСЯ НАСТРОЙКА"] = new("SETUP REQUIRED", "EINRICHTUNG ERFORDERLICH", "CONFIGURATION REQUISE"),
            ["найден"] = new("found", "gefunden", "trouvé"),
            ["не найден"] = new("not found", "nicht gefunden", "introuvable"),
            ["подключён"] = new("connected", "verbunden", "connecté"),
            ["не подключён"] = new("not connected", "nicht verbunden", "non connecté"),
            ["зарегистрирован"] = new("registered", "registriert", "enregistré"),
            ["не зарегистрирован"] = new("not registered", "nicht registriert", "non enregistré"),
            ["отсутствует peace.txt"] = new("peace.txt is missing", "peace.txt fehlt", "peace.txt est absent"),
            ["Активные аудиовыходы:"] = new("Active audio outputs:", "Aktive Audioausgänge:", "Sorties audio actives :"),
            ["Windows не вернула активных render-endpoint."] = new("Windows did not return any active render endpoints.", "Windows hat keine aktiven Render-Endpunkte zurückgegeben.", "Windows n’a renvoyé aucun point de rendu actif."),
            ["кан."] = new("ch.", "Kan.", "can."),
            ["Следующий шаг: выставь активный выход в 5.1 и подключи его через Device Selector."] = new(
                "Next step: set the active output to 5.1 and connect it through Device Selector.",
                "Nächster Schritt: Stelle den aktiven Ausgang auf 5.1 und verbinde ihn über den Device Selector.",
                "Étape suivante : réglez la sortie active sur 5.1 et connectez-la via Device Selector."),
            ["Ошибка диагностики:"] = new("Diagnostics error:", "Diagnosefehler:", "Erreur de diagnostic :"),
            ["Сохранить текущие изменения перед сменой темы?"] = new("Save current changes before switching theme?", "Aktuelle Änderungen vor dem Designwechsel speichern?", "Enregistrer les modifications avant de changer de thème ?"),
            ["Сохранить текущие изменения перед сменой языка?"] = new("Save current changes before switching language?", "Aktuelle Änderungen vor dem Sprachwechsel speichern?", "Enregistrer les modifications avant de changer de langue ?"),
            ["Сохранить изменения перед закрытием?"] = new("Save changes before closing?", "Änderungen vor dem Schließen speichern?", "Enregistrer les modifications avant de fermer ?"),
            ["Есть несохранённые изменения · Ctrl+S"] = new("Unsaved changes · Ctrl+S", "Nicht gespeicherte Änderungen · Strg+S", "Modifications non enregistrées · Ctrl+S"),
            ["Файл или каталог не найден:"] = new("File or folder not found:", "Datei oder Ordner nicht gefunden:", "Fichier ou dossier introuvable :"),
            ["Журнал: готов"] = new("Log: ready", "Protokoll: bereit", "Journal : prêt"),
            ["Открыть журнал"] = new("Open log", "Protokoll öffnen", "Ouvrir le journal"),
            ["Журнал: критических ошибок нет"] = new("Log: no critical errors", "Protokoll: keine kritischen Fehler", "Journal : aucune erreur critique"),
            ["Последняя ошибка:"] = new("Latest error:", "Letzter Fehler:", "Dernière erreur :"),
            ["Журнал временно недоступен"] = new("Log is temporarily unavailable", "Protokoll ist vorübergehend nicht verfügbar", "Le journal est temporairement indisponible"),
            ["Журнал KAI 5.1"] = new("KAI 5.1 log", "KAI 5.1-Protokoll", "Journal KAI 5.1"),
            ["Журнал работы"] = new("Activity log", "Aktivitätsprotokoll", "Journal d’activité"),
            ["Копировать"] = new("Copy", "Kopieren", "Copier"),
            ["Открыть файл"] = new("Open file", "Datei öffnen", "Ouvrir le fichier"),
            ["Очистить"] = new("Clear", "Leeren", "Effacer"),
            ["Закрыть"] = new("Close", "Schließen", "Fermer"),
            ["Очистить журнал KAI 5.1?"] = new("Clear the KAI 5.1 log?", "KAI 5.1-Protokoll leeren?", "Effacer le journal KAI 5.1 ?"),
            ["Журнал"] = new("Log", "Protokoll", "Journal"),
            ["Файл журнала создан по запросу пользователя."] = new("The log file was created at the user's request.", "Die Protokolldatei wurde auf Benutzeranfrage erstellt.", "Le fichier journal a été créé à la demande de l’utilisateur."),
            ["Необработанная ошибка интерфейса."] = new("Unhandled interface error.", "Unbehandelter Oberflächenfehler.", "Erreur d’interface non gérée."),
            ["Критическая ошибка процесса."] = new("Critical process error.", "Kritischer Prozessfehler.", "Erreur critique du processus."),
            ["KAI 5.1 запущен."] = new("KAI 5.1 started.", "KAI 5.1 gestartet.", "KAI 5.1 démarré."),
            ["Включить KAI 5.1"] = new("Enable KAI 5.1", "KAI 5.1 einschalten", "Activer KAI 5.1"),
            ["Работать только на выбранных сайтах"] = new("Work only on selected sites", "Nur auf ausgewählten Websites verwenden", "Fonctionner uniquement sur les sites sélectionnés"),
            ["Учитывать расстояние до колонок"] = new("Use speaker distances", "Lautsprecherabstände berücksichtigen", "Tenir compte de la distance des enceintes"),
            ["Направлять низкие частоты в сабвуфер"] = new("Send low frequencies to the subwoofer", "Tiefe Frequenzen an den Subwoofer senden", "Envoyer les basses fréquences au caisson"),
            ["Включить эквалайзер"] = new("Enable equalizer", "Equalizer einschalten", "Activer l’égaliseur"),
            ["Проверка системы"] = new("System check", "Systemprüfung", "Vérification du système"),
            ["Настройки"] = new("Settings", "Einstellungen", "Paramètres"),
            ["Звук обрабатывается только на этом компьютере.\nРасширение видит лишь название трека и состояние воспроизведения."] = new(
                "Sound is processed only on this computer.\nThe extension sees only the track title and playback state.",
                "Der Ton wird nur auf diesem Computer verarbeitet.\nDie Erweiterung sieht nur Titel und Wiedergabestatus.",
                "Le son est traité uniquement sur cet ordinateur.\nL’extension ne voit que le titre et l’état de lecture."),
            ["Объёмный звук браузера на всех колонках"] = new("Browser surround sound on every speaker", "Browser-Raumklang auf allen Lautsprechern", "Son surround du navigateur sur toutes les enceintes"),
            ["Выбери характер звучания, отрегулируй громкость колонок и настрой эквалайзер под музыку."] = new(
                "Choose a sound character, balance the speakers and tune the equalizer for your music.",
                "Wähle den Klangcharakter, gleiche die Lautsprecher ab und passe den Equalizer an.",
                "Choisissez le caractère sonore, équilibrez les enceintes et réglez l’égaliseur."),
            ["Профиль задаёт распределение звука между фронтами, центром, сабвуфером и тылами."] = new(
                "A profile sets the balance between front, center, subwoofer and surround speakers.",
                "Ein Profil legt die Balance zwischen Front, Center, Subwoofer und Surround fest.",
                "Un profil règle l’équilibre entre les enceintes avant, centrale, le caisson et les surrounds."),
            ["Рок / Rock"] = new("Rock", "Rock", "Rock"),
            ["Хип-хоп / Hip-Hop"] = new("Hip-Hop", "Hip-Hop", "Hip-Hop"),
            ["РнБ / R&B"] = new("R&B", "R&B", "R&B"),
            ["Сохранённые настройки эквалайзера"] = new("Saved equalizer presets", "Gespeicherte Equalizer-Presets", "Préréglages d’égaliseur enregistrés"),
            ["Сохранить свой"] = new("Save custom", "Eigenes Preset speichern", "Enregistrer le réglage"),
            ["Свой пресет сохранён"] = new("Custom preset saved", "Eigenes Preset gespeichert", "Préréglage enregistré"),
            ["Удалить сохранённый пресет?"] = new("Delete the saved preset?", "Gespeichertes Preset löschen?", "Supprimer le préréglage enregistré ?"),
            ["Эквалайзер"] = new("Equalizer", "Equalizer", "Égaliseur"),
            ["Сохранить пресет"] = new("Save preset", "Preset speichern", "Enregistrer le préréglage"),
            ["Название пресета"] = new("Preset name", "Preset-Name", "Nom du préréglage"),
            ["Сохранить"] = new("Save", "Speichern", "Enregistrer"),
            ["Отмена"] = new("Cancel", "Abbrechen", "Annuler"),
            ["Основные параметры KAI, внешний вид и размер окна собраны в одном месте."] = new(
                "Core KAI options, appearance and window size are kept in one place.",
                "Grundlegende KAI-Optionen, Aussehen und Fenstergröße an einem Ort.",
                "Les options principales de KAI, l’apparence et la taille de fenêtre sont réunies ici."),
            ["Основные настройки звука"] = new("Basic sound settings", "Grundlegende Klangeinstellungen", "Réglages audio de base"),
            ["Фоновая работа"] = new("Background operation", "Hintergrundbetrieb", "Fonctionnement en arrière-plan"),
            ["Крестик сворачивает KAI 5.1 в область уведомлений."] = new("The close button minimizes KAI 5.1 to the notification area.", "Die Schließen-Schaltfläche minimiert KAI 5.1 in den Infobereich.", "Le bouton de fermeture réduit KAI 5.1 dans la zone de notification."),
            ["Запускать KAI 5.1 вместе с Windows"] = new("Start KAI 5.1 with Windows", "KAI 5.1 mit Windows starten", "Démarrer KAI 5.1 avec Windows"),
            ["Открыть KAI 5.1"] = new("Open KAI 5.1", "KAI 5.1 öffnen", "Ouvrir KAI 5.1"),
            ["Завершить KAI 5.1"] = new("Exit KAI 5.1", "KAI 5.1 beenden", "Quitter KAI 5.1"),
            ["KAI 5.1 продолжает работать в области уведомлений."] = new("KAI 5.1 is still running in the notification area.", "KAI 5.1 wird im Infobereich weiter ausgeführt.", "KAI 5.1 continue de fonctionner dans la zone de notification."),
            ["Рекомендуемые значения уже выбраны. Меняй их только если нужен другой сценарий работы."] = new(
                "Recommended values are already selected. Change them only for a different workflow.",
                "Empfohlene Werte sind bereits gewählt. Ändere sie nur für einen anderen Einsatz.",
                "Les valeurs recommandées sont déjà choisies. Modifiez-les uniquement si nécessaire."),
            ["Внешний вид"] = new("Appearance", "Darstellung", "Apparence"),
            ["KAI учитывает масштаб Windows и может подстроить окно под любой монитор."] = new(
                "KAI follows Windows scaling and can fit the window to any monitor.",
                "KAI berücksichtigt die Windows-Skalierung und passt das Fenster an jeden Monitor an.",
                "KAI respecte la mise à l’échelle Windows et adapte la fenêtre à tout écran."),
            ["Размер окна"] = new("Window size", "Fenstergröße", "Taille de la fenêtre"),
            ["Автоматически под монитор"] = new("Fit monitor automatically", "Automatisch an Bildschirm anpassen", "Adapter automatiquement à l’écran"),
            ["Компактное окно"] = new("Compact window", "Kompaktes Fenster", "Fenêtre compacte"),
            ["Просторное окно"] = new("Spacious window", "Großes Fenster", "Fenêtre spacieuse"),
            ["На весь экран"] = new("Full screen", "Vollbild", "Plein écran"),
            ["Включить светлую тему"] = new("Use light theme", "Helles Design verwenden", "Utiliser le thème clair"),
            ["Включить мягкую тёмную тему"] = new("Use soft dark theme", "Sanftes dunkles Design verwenden", "Utiliser le thème sombre doux"),
            ["Приватность"] = new("Privacy", "Datenschutz", "Confidentialité"),
            ["Звук остаётся на компьютере. KAI не отправляет треки, настройки, журналы или сведения об устройстве в интернет."] = new(
                "Sound stays on the computer. KAI does not send tracks, settings, logs or device details online.",
                "Der Ton bleibt auf dem Computer. KAI sendet keine Titel, Einstellungen, Protokolle oder Gerätedaten ins Internet.",
                "Le son reste sur l’ordinateur. KAI n’envoie ni pistes, réglages, journaux ni informations d’appareil en ligne."),
            ["Расширение передаёт программе только адрес сайта, название трека и состояние воспроизведения."] = new(
                "The extension sends the app only the site address, track title and playback state.",
                "Die Erweiterung sendet der App nur Website, Titel und Wiedergabestatus.",
                "L’extension transmet seulement l’adresse du site, le titre et l’état de lecture."),
            ["KAI автоматически защищает звук от перегрузки при усилении отдельных колонок."] = new(
                "KAI automatically protects the sound from clipping when individual speakers are boosted.",
                "KAI schützt den Klang bei der Anhebung einzelner Lautsprecher automatisch vor Übersteuerung.",
                "KAI protège automatiquement le son de la saturation lorsque certaines enceintes sont amplifiées."),
            ["Защита от перегрузки"] = new("Clipping protection", "Übersteuerungsschutz", "Protection anti-saturation"),
            ["Передние колонки"] = new("Front speakers", "Frontlautsprecher", "Enceintes avant"),
            ["Пространство тылов"] = new("Surround width", "Surround-Breite", "Largeur des surrounds"),
            ["Сила атмосферы"] = new("Ambience strength", "Atmosphärenstärke", "Intensité de l’ambiance"),
            ["Усиление выхода тылов"] = new("Rear output gain", "Ausgangspegel hinten", "Gain de sortie arrière"),
            ["Задержка тылов"] = new("Surround delay", "Surround-Verzögerung", "Délai des surrounds"),
            ["Меняет характер звучания сразу на всех колонках. Готовые профили применяются одним нажатием."] = new(
                "Changes the tone on every speaker. Ready-made profiles apply with one click.",
                "Ändert den Klang auf allen Lautsprechern. Fertige Profile werden mit einem Klick angewendet.",
                "Modifie la tonalité sur toutes les enceintes. Les profils prêts à l’emploi s’appliquent en un clic."),
            ["Укажи расстояние до каждой колонки и выровняй их громкость в месте прослушивания."] = new(
                "Enter the distance to each speaker and balance their volume at the listening position.",
                "Gib den Abstand zu jedem Lautsprecher ein und gleiche die Lautstärke am Hörplatz aus.",
                "Indiquez la distance de chaque enceinte et équilibrez leur volume au point d’écoute."),
            ["Что такое фильтр комнаты?"] = new("What is a room filter?", "Was ist ein Raumfilter?", "Qu’est-ce qu’un filtre de pièce ?"),
            ["Фильтр комнаты исправляет особенности помещения по измерениям микрофона. Если таких измерений нет, оставь «Нет фильтра» — для обычного стерео → 5.1 он не нужен."] = new(
                "A room filter corrects room acoustics using microphone measurements. If you do not have measurements, leave No filter; it is not needed for normal stereo-to-5.1 conversion.",
                "Ein Raumfilter korrigiert die Raumakustik anhand von Mikrofonmessungen. Ohne Messungen bleibt Kein Filter; für normales Stereo-zu-5.1 ist er nicht nötig.",
                "Un filtre de pièce corrige l’acoustique à partir de mesures au microphone. Sans mesures, laissez Aucun filtre : il n’est pas nécessaire pour une conversion stéréo vers 5.1."),
            ["Вид сверху: линии показывают расстояние до места прослушивания, подписи — громкость каждой колонки."] = new(
                "Top view: lines show the distance to the listening position and labels show each speaker level.",
                "Draufsicht: Linien zeigen den Abstand zum Hörplatz, Beschriftungen den Pegel jedes Lautsprechers.",
                "Vue de dessus : les lignes indiquent la distance au point d’écoute et les libellés le niveau de chaque enceinte."),
            ["Колонка"] = new("Speaker", "Lautsprecher", "Enceinte"),
            ["Громкость, дБ"] = new("Level, dB", "Pegel, dB", "Niveau, dB"),
            ["Фильтр комнаты"] = new("Room filter", "Raumfilter", "Filtre de pièce"),
            ["Добавить фильтр"] = new("Add filter", "Filter hinzufügen", "Ajouter un filtre"),
            ["Фильтр подключён"] = new("Filter connected", "Filter verbunden", "Filtre connecté"),
            ["Низкие частоты"] = new("Low frequencies", "Tiefe Frequenzen", "Basses fréquences"),
            ["Если включено, KAI направляет низкие частоты в сабвуфер. Для исходного многоканального звука дорожка сабвуфера сохраняется без изменений."] = new(
                "When enabled, KAI sends low frequencies to the subwoofer. The subwoofer track of original multichannel audio stays unchanged.",
                "Wenn aktiviert, leitet KAI tiefe Frequenzen an den Subwoofer. Die Subwoofer-Spur von ursprünglichem Mehrkanalton bleibt unverändert.",
                "Lorsque cette option est activée, KAI envoie les basses fréquences au caisson. La piste du caisson d’un son multicanal d’origine reste inchangée."),
            ["Расположение тылов"] = new("Surround speaker position", "Position der Surround-Lautsprecher", "Position des enceintes surround"),
            ["Передние колонки: от"] = new("Front speakers: from", "Frontlautsprecher: ab", "Enceintes avant : dès"),
            ["Центр: от"] = new("Center: from", "Center: ab", "Centrale : dès"),
            ["Тылы: от"] = new("Surrounds: from", "Surround: ab", "Surrounds : dès"),
            ["Сабвуфер: до"] = new("Subwoofer: up to", "Subwoofer: bis", "Caisson : jusqu’à"),
            ["Выбери файл коррекции для колонки "] = new("Choose a correction file for ", "Korrekturdatei auswählen für ", "Choisir un fichier de correction pour "),
            ["Файлы коррекции (*.txt)|*.txt|Все файлы (*.*)|*.*"] = new(
                "Correction files (*.txt)|*.txt|All files (*.*)|*.*",
                "Korrekturdateien (*.txt)|*.txt|Alle Dateien (*.*)|*.*",
                "Fichiers de correction (*.txt)|*.txt|Tous les fichiers (*.*)|*.*"),
            ["Не удалось применить настройки"] = new("Could not apply settings", "Einstellungen konnten nicht angewendet werden", "Impossible d’appliquer les réglages"),
            ["Вернуть все исходные настройки KAI 5.1? Профили, уровни, калибровка, эквалайзер, фильтры комнаты и правила будут сброшены. KAI останется включённым, импортированные TXT-файлы останутся на диске."] = new(
                "Restore all KAI 5.1 defaults? Profiles, levels, calibration, equalizer, room filters and rules will be reset. KAI will remain enabled and imported TXT files will stay on disk.",
                "Alle KAI-5.1-Standardeinstellungen wiederherstellen? Profile, Pegel, Kalibrierung, Equalizer, Raumfilter und Regeln werden zurückgesetzt. KAI bleibt aktiviert und importierte TXT-Dateien bleiben auf dem Datenträger.",
                "Rétablir tous les réglages par défaut de KAI 5.1 ? Les profils, niveaux, la calibration, l’égaliseur, les filtres de pièce et les règles seront réinitialisés. KAI restera activé et les fichiers TXT importés resteront sur le disque."),
            ["НУЖНА ПРОВЕРКА"] = new("CHECK REQUIRED", "PRÜFUNG NÖTIG", "VÉRIFICATION REQUISE"),
            ["5.1 АКТИВЕН"] = new("5.1 ACTIVE", "5.1 AKTIV", "5.1 ACTIF"),
            ["ГОТОВ"] = new("READY", "BEREIT", "PRÊT"),
            ["ВЫКЛЮЧЕНО"] = new("TURNED OFF", "AUSGESCHALTET", "DÉSACTIVÉ"),
            ["Не удалось применить настройки. Открой «Проверка системы» или журнал, чтобы исправить проблему."] = new(
                "Settings could not be applied. Open System check or the log to fix the problem.",
                "Einstellungen konnten nicht angewendet werden. Öffne Systemprüfung oder das Protokoll.",
                "Les réglages n’ont pas pu être appliqués. Ouvrez Vérification du système ou le journal."),
            ["Проверяет, готовы ли Windows, колонки и расширение к объёмному звуку."] = new(
                "Checks whether Windows, the speakers and the extension are ready for surround sound.",
                "Prüft, ob Windows, Lautsprecher und Erweiterung für Raumklang bereit sind.",
                "Vérifie que Windows, les enceintes et l’extension sont prêts pour le son surround."),
            ["Подключить аудиоустройство"] = new("Connect audio device", "Audiogerät verbinden", "Connecter le périphérique audio"),
            ["Папка обработки"] = new("Processing folder", "Verarbeitungsordner", "Dossier de traitement"),
            ["ВСЁ ГОТОВО"] = new("EVERYTHING IS READY", "ALLES BEREIT", "TOUT EST PRÊT"),
            ["НУЖНА НАСТРОЙКА"] = new("SETUP REQUIRED", "EINRICHTUNG NÖTIG", "CONFIGURATION REQUISE"),
            ["Колонки Windows:"] = new("Windows speakers:", "Windows-Lautsprecher:", "Enceintes Windows :"),
            ["Вывод на 5.1:"] = new("5.1 output:", "5.1-Ausgabe:", "Sortie 5.1 :"),
            ["Связь с расширением:"] = new("Extension link:", "Erweiterungsverbindung:", "Connexion à l’extension :"),
            ["готов"] = new("ready", "bereit", "prêt"),
            ["готова"] = new("ready", "bereit", "prête"),
            ["нужно подключить"] = new("needs connection", "muss verbunden werden", "connexion requise"),
            ["нужно восстановить установку"] = new("repair the installation", "Installation reparieren", "réparer l’installation"),
            ["Нажми «Подключить аудиоустройство», выбери активные колонки и проверь режим 5.1 в Windows."] = new(
                "Click Connect audio device, select the active speakers and check 5.1 mode in Windows.",
                "Klicke auf Audiogerät verbinden, wähle die aktiven Lautsprecher und prüfe 5.1 in Windows.",
                "Cliquez sur Connecter le périphérique audio, choisissez les enceintes actives et vérifiez le mode 5.1."),
            ["Не удалось завершить проверку. Открой журнал и повтори попытку."] = new(
                "The check could not finish. Open the log and try again.",
                "Die Prüfung konnte nicht abgeschlossen werden. Öffne das Protokoll und versuche es erneut.",
                "La vérification n’a pas pu aboutir. Ouvrez le journal et réessayez."),
            ["Нужна проверка:"] = new("Check required:", "Prüfung nötig:", "Vérification requise :"),
            ["Нейтральный"] = new("Neutral", "Neutral", "Neutre"),
            ["Объёмный"] = new("Immersive", "Räumlich", "Immersif"),
            ["Клуб"] = new("Club", "Club", "Club"),
            ["Стерео"] = new("Stereo", "Stereo", "Stéréo"),
            ["Исходный 5.1"] = new("Original 5.1", "Originales 5.1", "5.1 d’origine"),
            ["KAI 5.1 закрыт."] = new("KAI 5.1 closed.", "KAI 5.1 beendet.", "KAI 5.1 fermé.")
        };

    public static string T(string source)
    {
        if (LanguagePreference.Current == "ru" || !Translations.TryGetValue(source, out var value))
        {
            return source;
        }

        return LanguagePreference.Current switch
        {
            "de" => value.German,
            "fr" => value.French,
            _ => value.English
        };
    }

    public static void Apply(Control root)
    {
        root.Text = T(root.Text);
        if (!string.IsNullOrWhiteSpace(root.AccessibleName)) root.AccessibleName = T(root.AccessibleName);
        if (!string.IsNullOrWhiteSpace(root.AccessibleDescription)) root.AccessibleDescription = T(root.AccessibleDescription);
        if (root is DataGridView grid)
        {
            foreach (DataGridViewColumn column in grid.Columns) column.HeaderText = T(column.HeaderText);
        }
        foreach (Control child in root.Controls) Apply(child);
    }
}
