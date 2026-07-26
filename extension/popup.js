"use strict";

const DEFAULT_LANGUAGE = "en";
const SUPPORTED_LANGUAGES = new Set(["ru", "en", "de", "fr"]);
const LOCALE_TAGS = { ru: "ru-RU", en: "en-US", de: "de-DE", fr: "fr-FR" };

const TRANSLATIONS = {
  ru: {
    languageLabel: "Язык", eyebrow: "ОБЪЁМНЫЙ ЗВУК · 5.1", themeDark: "Включить тёмную тему", themeLight: "Включить светлую тему",
    connecting: "ПОДКЛЮЧЕНИЕ", connectingProgram: "Подключение к программе…", noActiveTrack: "Нет активного трека", openSupported: "Открой поддерживаемый стриминг",
    profile: "Профиль: {name}", noConnection: "Нет связи", connected: "Связь с программой установлена", powerLabel: "Преобразовывать стерео в 5.1",
    powerDescription: "Работает через выбранные колонки Windows", soundProfile: "ПРОФИЛЬ ЗВУЧАНИЯ", quickBalance: "Быстрый баланс", fineTuning: "точная настройка",
    headroom: "Дополнительное снижение", balanceSafeHint: "0 дБ — максимальный безопасный уровень. Общую громкость меняй в Windows.", center: "Центр", surrounds: "Тылы", rearOutputGain: "Усиление выхода тылов", subwoofer: "Сабвуфер", autoSwitch: "Работать только на выбранных сайтах",
    applyBalance: "Применить баланс", openFullSettings: "Открыть полную настройку KAI", presetJetaudio: "KAI Spatial", presetReference: "Эталон",
    presetImmersive: "Объёмный", presetClub: "Клуб", presetStereo: "Стерео", presetNative51: "Исходный 5.1", presetBypass: "обход", presetError: "ошибка",
    dspChanged: "Настройка 5.1 изменена.", profileApplied: "Профиль {name} применён.", connectHostFirst: "Сначала запусти программу KAI 5.1.", balanceApplied: "Баланс применён.",
    desktopNotFound: "Программа KAI 5.1 не найдена.", hostNotConnected: "Нет связи с программой.", commandFailed: "Команда не выполнена.",
    playing: "воспроизведение", paused: "пауза", metadataHint: "Метаданные появятся после запуска музыки", noLink: "НЕТ СВЯЗИ",
    installOrRun: "Установи или запусти KAI 5.1", checkDesktop: "Запусти KAI 5.1 или восстанови установку", profileUnavailable: "Профиль недоступен",
    dspError: "НУЖНА ПРОВЕРКА", apoNotApplied: "Не удалось применить настройки", dspOff: "ВЫКЛЮЧЕНО", processingOff: "Обработка отключена",
    dspActive: "5.1 АКТИВЕН", stereoMode: "СТЕРЕО", stereoDescription: "Работают только передние колонки без обработки KAI", stereoTo51: "Стерео преобразуется в 5.1", waiting: "ОЖИДАНИЕ", waitingStreaming: "Ожидание поддерживаемого стриминга",
    bypass: "ГОТОВ", sourceBypassed: "Текущий источник воспроизводится без преобразования в 5.1"
  },
  en: {
    languageLabel: "Language", eyebrow: "SURROUND SOUND · 5.1", themeDark: "Use dark theme", themeLight: "Use light theme",
    connecting: "CONNECTING", connectingProgram: "Connecting to the desktop app…", noActiveTrack: "No active track", openSupported: "Open a supported streaming service",
    profile: "Profile: {name}", noConnection: "Not connected", connected: "Connected to the desktop app", powerLabel: "Convert stereo to 5.1",
    powerDescription: "No tab capture or second audio stream", soundProfile: "SOUND PROFILE", quickBalance: "Quick balance", fineTuning: "fine tuning",
    headroom: "Additional attenuation", balanceSafeHint: "0 dB is the maximum safe level. Use Windows for overall volume.", center: "Center", surrounds: "Surrounds", rearOutputGain: "Rear output gain", subwoofer: "Subwoofer", autoSwitch: "Work only on selected sites",
    applyBalance: "Apply balance", openFullSettings: "Open full KAI settings", presetJetaudio: "KAI Spatial", presetReference: "Reference",
    presetImmersive: "Immersive", presetClub: "Club", presetStereo: "Stereo", presetNative51: "Native 5.1", presetBypass: "bypass", presetError: "error",
    dspChanged: "5.1 setting changed.", profileApplied: "Profile {name} applied.", connectHostFirst: "Start the KAI 5.1 app first.", balanceApplied: "Balance applied.",
    desktopNotFound: "KAI 5.1 desktop app was not found.", hostNotConnected: "The desktop app is not connected.", commandFailed: "The command failed.",
    playing: "playing", paused: "paused", metadataHint: "Track metadata will appear after playback starts", noLink: "NO CONNECTION",
    installOrRun: "Install or start KAI 5.1", checkDesktop: "Start KAI 5.1 or repair the installation", profileUnavailable: "Profile unavailable",
    dspError: "CHECK REQUIRED", apoNotApplied: "The settings could not be applied", dspOff: "TURNED OFF", processingOff: "Processing is disabled",
    dspActive: "5.1 ACTIVE", stereoMode: "STEREO", stereoDescription: "Front speakers only with KAI processing bypassed", stereoTo51: "Stereo is being converted to 5.1", waiting: "WAITING", waitingStreaming: "Waiting for a supported streaming service",
    bypass: "READY", sourceBypassed: "The current source is playing without 5.1 conversion"
  },
  de: {
    languageLabel: "Sprache", eyebrow: "RAUMKLANG · 5.1", themeDark: "Dunkles Design verwenden", themeLight: "Helles Design verwenden",
    connecting: "VERBINDUNG", connectingProgram: "Verbindung mit der Desktop-App…", noActiveTrack: "Kein aktiver Titel", openSupported: "Öffne einen unterstützten Streamingdienst",
    profile: "Profil: {name}", noConnection: "Nicht verbunden", connected: "Mit der Desktop-App verbunden", powerLabel: "Stereo in 5.1 umwandeln",
    powerDescription: "Funktioniert über die ausgewählten Windows-Lautsprecher", soundProfile: "KLANGPROFIL", quickBalance: "Schnellabgleich", fineTuning: "Feinabstimmung",
    headroom: "Zusätzliche Absenkung", balanceSafeHint: "0 dB ist der maximale sichere Pegel. Ändere die Gesamtlautstärke in Windows.", center: "Center", surrounds: "Surround", rearOutputGain: "Ausgangspegel hinten", subwoofer: "Subwoofer", autoSwitch: "Nur auf ausgewählten Websites verwenden",
    applyBalance: "Abgleich anwenden", openFullSettings: "Vollständige KAI-Einstellungen öffnen", presetJetaudio: "KAI Spatial", presetReference: "Referenz",
    presetImmersive: "Räumlich", presetClub: "Club", presetStereo: "Stereo", presetNative51: "Natives 5.1", presetBypass: "Bypass", presetError: "Fehler",
    dspChanged: "5.1-Einstellung geändert.", profileApplied: "Profil {name} angewendet.", connectHostFirst: "Zuerst die KAI-5.1-App starten.", balanceApplied: "Abgleich angewendet.",
    desktopNotFound: "Die KAI 5.1 Desktop-App wurde nicht gefunden.", hostNotConnected: "Keine Verbindung zur Desktop-App.", commandFailed: "Der Befehl ist fehlgeschlagen.",
    playing: "Wiedergabe", paused: "Pause", metadataHint: "Titeldaten erscheinen nach dem Start der Wiedergabe", noLink: "KEINE VERBINDUNG",
    installOrRun: "KAI 5.1 installieren oder starten", checkDesktop: "KAI 5.1 starten oder Installation reparieren", profileUnavailable: "Profil nicht verfügbar",
    dspError: "PRÜFUNG NÖTIG", apoNotApplied: "Einstellungen konnten nicht angewendet werden", dspOff: "AUSGESCHALTET", processingOff: "Verarbeitung ist deaktiviert",
    dspActive: "5.1 AKTIV", stereoMode: "STEREO", stereoDescription: "Nur Frontlautsprecher ohne KAI-Verarbeitung", stereoTo51: "Stereo wird in 5.1 umgewandelt", waiting: "WARTEN", waitingStreaming: "Warten auf einen unterstützten Streamingdienst",
    bypass: "READY", sourceBypassed: "Die aktuelle Quelle wird ohne 5.1-Konvertierung wiedergegeben"
  },
  fr: {
    languageLabel: "Langue", eyebrow: "SON SURROUND · 5.1", themeDark: "Utiliser le thème sombre", themeLight: "Utiliser le thème clair",
    connecting: "CONNEXION", connectingProgram: "Connexion à l’application de bureau…", noActiveTrack: "Aucun titre actif", openSupported: "Ouvrez un service de streaming compatible",
    profile: "Profil : {name}", noConnection: "Non connecté", connected: "Connecté à l’application de bureau", powerLabel: "Convertir la stéréo en 5.1",
    powerDescription: "Fonctionne via les enceintes Windows sélectionnées", soundProfile: "PROFIL SONORE", quickBalance: "Balance rapide", fineTuning: "réglage précis",
    headroom: "Atténuation supplémentaire", balanceSafeHint: "0 dB est le niveau maximal sûr. Réglez le volume général dans Windows.", center: "Centre", surrounds: "Surround", rearOutputGain: "Gain de sortie arrière", subwoofer: "Caisson de basses", autoSwitch: "Fonctionner uniquement sur les sites sélectionnés",
    applyBalance: "Appliquer la balance", openFullSettings: "Ouvrir les réglages complets de KAI", presetJetaudio: "KAI Spatial", presetReference: "Référence",
    presetImmersive: "Immersif", presetClub: "Club", presetStereo: "Stéréo", presetNative51: "5.1 natif", presetBypass: "contournement", presetError: "erreur",
    dspChanged: "Réglage 5.1 modifié.", profileApplied: "Profil {name} appliqué.", connectHostFirst: "Lancez d’abord KAI 5.1.", balanceApplied: "Balance appliquée.",
    desktopNotFound: "L’application KAI 5.1 est introuvable.", hostNotConnected: "L’application de bureau n’est pas connectée.", commandFailed: "La commande a échoué.",
    playing: "lecture", paused: "pause", metadataHint: "Les métadonnées apparaîtront au démarrage de la lecture", noLink: "HORS CONNEXION",
    installOrRun: "Installez ou démarrez KAI 5.1", checkDesktop: "Lancez KAI 5.1 ou réparez l’installation", profileUnavailable: "Profil indisponible",
    dspError: "VÉRIFICATION REQUISE", apoNotApplied: "Les réglages n’ont pas pu être appliqués", dspOff: "DÉSACTIVÉ", processingOff: "Le traitement est désactivé",
    dspActive: "5.1 ACTIF", stereoMode: "STÉRÉO", stereoDescription: "Enceintes avant uniquement, sans traitement KAI", stereoTo51: "La stéréo est convertie en 5.1", waiting: "EN ATTENTE", waitingStreaming: "En attente d’un service de streaming compatible",
    bypass: "PRÊT", sourceBypassed: "La source actuelle est lue sans conversion en 5.1"
  }
};

const PROFILE_KEYS = {
  jetaudio: "presetJetaudio", reference: "presetReference", immersive: "presetImmersive", club: "presetClub",
  stereo: "presetStereo", native51: "presetNative51", bypass: "presetBypass", error: "presetError"
};

const elements = {
  app: document.getElementById("app"), languageSelect: document.getElementById("languageSelect"), themeButton: document.getElementById("themeButton"),
  statusBadge: document.getElementById("statusBadge"), connectionDot: document.getElementById("connectionDot"), domainLine: document.getElementById("domainLine"),
  trackLine: document.getElementById("trackLine"), artistLine: document.getElementById("artistLine"), profileLine: document.getElementById("profileLine"),
  enabledCheck: document.getElementById("enabledCheck"), autoSwitchCheck: document.getElementById("autoSwitchCheck"), headroomDb: document.getElementById("headroomDb"),
  centerLevelDb: document.getElementById("centerLevelDb"), surroundLevelDb: document.getElementById("surroundLevelDb"), rearOutputGainDb: document.getElementById("rearOutputGainDb"), lfeLevelDb: document.getElementById("lfeLevelDb"),
  headroomDbValue: document.getElementById("headroomDbValue"), centerLevelDbValue: document.getElementById("centerLevelDbValue"),
  surroundLevelDbValue: document.getElementById("surroundLevelDbValue"), rearOutputGainDbValue: document.getElementById("rearOutputGainDbValue"), lfeLevelDbValue: document.getElementById("lfeLevelDbValue"),
  saveQuickButton: document.getElementById("saveQuickButton"), openAppButton: document.getElementById("openAppButton"), feedback: document.getElementById("feedback")
};

const nativeControls = Array.from(document.querySelectorAll("[data-native-control]"));
const presetButtons = Array.from(document.querySelectorAll("[data-preset]"));
let currentLanguage = DEFAULT_LANGUAGE;
let currentTheme = "light";
let currentState = null;
let operationInFlight = false;
let quickBalanceDirty = false;
let refreshTimer = null;
let feedbackTimer = null;
let disconnectedMessage = "";

elements.languageSelect.addEventListener("change", async () => {
  applyLanguage(normalizeLanguage(elements.languageSelect.value));
  await chrome.storage.local.set({ uiLanguage: currentLanguage });
});

elements.themeButton.addEventListener("click", async () => {
  const nextTheme = currentTheme === "dark" ? "light" : "dark";
  applyTheme(nextTheme);
  await chrome.storage.local.set({ uiTheme: nextTheme });
});

elements.enabledCheck.addEventListener("change", () => {
  void performCommand("setEnabled", { enabled: elements.enabledCheck.checked }, t("dspChanged"));
});

for (const button of presetButtons) {
  button.addEventListener("click", () => {
    quickBalanceDirty = false;
    void performCommand("applyPreset", { presetName: button.dataset.preset }, t("profileApplied", { name: profileName(button.dataset.preset) }));
  });
}

for (const key of ["headroomDb", "centerLevelDb", "surroundLevelDb", "rearOutputGainDb", "lfeLevelDb"]) {
  elements[key].addEventListener("input", () => {
    quickBalanceDirty = true;
    updateOutput(key);
  });
}
elements.autoSwitchCheck.addEventListener("change", () => {
  quickBalanceDirty = true;
});

elements.saveQuickButton.addEventListener("click", () => {
  if (!currentState) {
    showFeedback(t("connectHostFirst"), true);
    return;
  }
  const settings = clone(currentState.settings);
  settings.autoSwitch = elements.autoSwitchCheck.checked;
  settings.headroomDb = Number(elements.headroomDb.value);
  settings.centerLevelDb = Number(elements.centerLevelDb.value);
  settings.surroundLevelDb = Number(elements.surroundLevelDb.value);
  settings.rearOutputGainDb = Number(elements.rearOutputGainDb.value);
  settings.lfeLevelDb = Number(elements.lfeLevelDb.value);
  quickBalanceDirty = false;
  void performCommand("saveSettings", { settings }, t("balanceApplied"));
});

elements.openAppButton.addEventListener("click", async () => {
  setBusy(true);
  const response = await requestNative("openApp", {});
  setBusy(false);
  if (response && response.ok && response.started) {
    window.close();
  } else {
    showFeedback(response && response.error ? response.error : t("desktopNotFound"), true);
  }
});

async function initialize() {
  let stored = {};
  try {
    stored = await chrome.storage.local.get(["uiTheme", "uiLanguage"]);
  } catch (_error) {
    stored = {};
  }
  const browserLanguage = typeof chrome.i18n?.getUILanguage === "function" ? chrome.i18n.getUILanguage() : navigator.language;
  applyLanguage(normalizeLanguage(stored.uiLanguage || browserLanguage));
  applyTheme(stored.uiTheme === "dark" ? "dark" : "light");
  await refreshState(false);
  refreshTimer = window.setInterval(() => {
    if (!operationInFlight) void refreshState(true);
  }, 2000);
}

function normalizeLanguage(value) {
  const base = String(value || DEFAULT_LANGUAGE).toLowerCase().split(/[-_]/u)[0];
  return SUPPORTED_LANGUAGES.has(base) ? base : DEFAULT_LANGUAGE;
}

function t(key, replacements) {
  let value = TRANSLATIONS[currentLanguage][key] ?? TRANSLATIONS[DEFAULT_LANGUAGE][key] ?? key;
  for (const [name, replacement] of Object.entries(replacements || {})) {
    value = value.replaceAll("{" + name + "}", String(replacement));
  }
  return value;
}

function applyLanguage(language) {
  currentLanguage = normalizeLanguage(language);
  document.documentElement.lang = currentLanguage;
  elements.languageSelect.value = currentLanguage;
  elements.languageSelect.setAttribute("aria-label", t("languageLabel"));
  for (const node of document.querySelectorAll("[data-i18n]")) {
    node.textContent = t(node.dataset.i18n);
  }
  applyTheme(currentTheme);
  if (currentState) renderState(currentState);
  else renderDisconnected(disconnectedMessage || t("hostNotConnected"), true);
}

async function refreshState(silent) {
  const response = await requestNative("getState", {});
  if (!response || !response.ok || !response.state) {
    renderDisconnected(response && response.error ? response.error : t("hostNotConnected"), silent);
    return;
  }
  renderState(response.state);
}

async function performCommand(command, payload, successMessage) {
  if (operationInFlight) return;
  setBusy(true);
  const response = await requestNative(command, payload);
  if (!response || !response.ok) {
    if (currentState) renderState(currentState);
    showFeedback(response && response.error ? response.error : t("commandFailed"), true);
  } else if (response.state) {
    renderState(response.state);
    showFeedback(response.state.lastError || successMessage, Boolean(response.state.lastError));
  }
  setBusy(false);
}

function renderState(state) {
  currentState = state;
  disconnectedMessage = "";
  const playback = state.playback || {};
  const settings = state.settings || {};
  const status = describeStatus(state);
  elements.statusBadge.textContent = status.label;
  elements.statusBadge.className = "status-badge " + status.kind;
  elements.connectionDot.className = "connection-dot connected";
  elements.connectionDot.setAttribute("aria-label", t("connected"));
  elements.domainLine.textContent = playback.domain ? playback.domain + " · " + t(playback.playing ? "playing" : "paused") : status.description;
  elements.trackLine.textContent = playback.title || t("noActiveTrack");
  elements.artistLine.textContent = playback.artist || t("metadataHint");
  elements.profileLine.textContent = t("profile", { name: profileName(state.effectivePreset || settings.presetName) });
  elements.enabledCheck.checked = Boolean(settings.enabled);
  if (!quickBalanceDirty) {
    elements.autoSwitchCheck.checked = Boolean(settings.autoSwitch);
    for (const key of ["headroomDb", "centerLevelDb", "surroundLevelDb", "rearOutputGainDb", "lfeLevelDb"]) {
      elements[key].value = String(settings[key] ?? 0);
      updateOutput(key);
    }
  }
  for (const button of presetButtons) {
    const selected = button.dataset.preset === settings.presetName;
    button.classList.toggle("selected", selected);
    button.setAttribute("aria-pressed", String(selected));
  }
  if (state.lastError) showFeedback(state.lastError, true);
  setControlsAvailable(true);
  elements.app.setAttribute("aria-busy", String(operationInFlight));
}

function renderDisconnected(message, silent) {
  currentState = null;
  disconnectedMessage = message || t("hostNotConnected");
  elements.statusBadge.textContent = t("noLink");
  elements.statusBadge.className = "status-badge error";
  elements.connectionDot.className = "connection-dot";
  elements.connectionDot.setAttribute("aria-label", t("noConnection"));
  elements.domainLine.textContent = t("installOrRun");
  elements.trackLine.textContent = t("hostNotConnected");
  elements.artistLine.textContent = t("checkDesktop");
  elements.profileLine.textContent = t("profileUnavailable");
  setControlsAvailable(false);
  elements.app.setAttribute("aria-busy", "false");
  if (!silent) showFeedback(disconnectedMessage, true);
}

function describeStatus(state) {
  const settings = state.settings || {};
  const playback = state.playback || {};
  if (state.lastError) return { label: t("dspError"), kind: "error", description: t("apoNotApplied") };
  if (!settings.enabled) return { label: t("dspOff"), kind: "off", description: t("processingOff") };
  if ((state.effectivePreset || settings.presetName) === "stereo") {
    return { label: t("stereoMode"), kind: "waiting", description: t("stereoDescription") };
  }
  if (state.effectiveActive) return { label: t("dspActive"), kind: "active", description: t("stereoTo51") };
  if (settings.autoSwitch && !playback.playing) return { label: t("waiting"), kind: "waiting", description: t("waitingStreaming") };
  return { label: t("bypass"), kind: "waiting", description: t("sourceBypassed") };
}

function setBusy(value) {
  operationInFlight = Boolean(value);
  elements.app.setAttribute("aria-busy", String(operationInFlight));
  setControlsAvailable(Boolean(currentState) && !operationInFlight);
}

function setControlsAvailable(value) {
  for (const control of nativeControls) control.disabled = !value;
}

function updateOutput(key) {
  const value = Number(elements[key].value);
  const formatted = new Intl.NumberFormat(LOCALE_TAGS[currentLanguage], { minimumFractionDigits: 1, maximumFractionDigits: 1 }).format(value).replace("-", "−");
  elements[key + "Value"].textContent = formatted + " dB";
}

function applyTheme(theme) {
  currentTheme = theme === "dark" ? "dark" : "light";
  document.documentElement.dataset.theme = currentTheme;
  const dark = currentTheme === "dark";
  elements.themeButton.textContent = dark ? "☀" : "☾";
  elements.themeButton.setAttribute("aria-label", t(dark ? "themeLight" : "themeDark"));
}

function profileName(value) {
  const key = PROFILE_KEYS[value];
  return key ? t(key) : value || t("presetBypass");
}

function clone(value) {
  return typeof structuredClone === "function" ? structuredClone(value) : JSON.parse(JSON.stringify(value));
}

async function requestNative(command, payload) {
  try {
    return await chrome.runtime.sendMessage({ type: "NATIVE_REQUEST", command, payload });
  } catch (error) {
    return { ok: false, error: error.message };
  }
}

function showFeedback(message, isError) {
  window.clearTimeout(feedbackTimer);
  elements.feedback.textContent = message || "";
  elements.feedback.className = "feedback " + (isError ? "error" : "success");
  if (!isError && message) {
    feedbackTimer = window.setTimeout(() => {
      elements.feedback.textContent = "";
      elements.feedback.className = "feedback";
    }, 3200);
  }
}

void initialize();
