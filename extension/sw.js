"use strict";

const HOST_NAME = "com.andrew.surround_studio";
const REQUEST_TIMEOUT_MS = 15000;
const INITIAL_RECONNECT_DELAY_MS = 1500;
const MAX_RECONNECT_DELAY_MS = 30000;
const MAX_AUTOMATIC_RECONNECT_ATTEMPTS = 5;
const POPUP_COMMANDS = new Set([
  "ping", "getState", "getDiagnostics", "setEnabled",
  "applyPreset", "saveSettings", "rebuild", "openApp"
]);
const SUPPORTED_HOSTS = new Set([
  "music.yandex.ru",
  "music.youtube.com",
  "www.youtube.com",
  "open.spotify.com",
  "soundcloud.com",
  "vk.com"
]);

const tabPlayback = new Map();
const pendingRequests = new Map();

let nativePort = null;
let reconnectTimer = null;
let reconnectDelayMs = INITIAL_RECONNECT_DELAY_MS;
let automaticReconnectAttempts = 0;
let requestSequence = 0;

chrome.runtime.onInstalled.addListener(connectNativeHost);
chrome.runtime.onStartup.addListener(connectNativeHost);

chrome.tabs.onRemoved.addListener((tabId) => {
  if (tabPlayback.delete(tabId)) {
    void publishSelectedPlayback();
  }
});

chrome.tabs.onReplaced.addListener((addedTabId, removedTabId) => {
  const previous = tabPlayback.get(removedTabId);
  tabPlayback.delete(removedTabId);
  if (previous) {
    tabPlayback.set(addedTabId, previous);
  }
  void publishSelectedPlayback();
});

chrome.tabs.onActivated.addListener(({ tabId }) => {
  for (const [entryTabId, entry] of tabPlayback) {
    entry.active = entryTabId === tabId;
  }
  void publishSelectedPlayback();
});

chrome.tabs.onUpdated.addListener((tabId, changeInfo, tab) => {
  if (typeof changeInfo.url === "string" && !isSupportedUrl(changeInfo.url)) {
    if (tabPlayback.delete(tabId)) {
      void publishSelectedPlayback();
    }
    return;
  }

  const entry = tabPlayback.get(tabId);
  if (!entry) {
    return;
  }

  if (typeof changeInfo.audible === "boolean") {
    entry.audible = changeInfo.audible;
  }
  entry.active = Boolean(tab.active);
  void publishSelectedPlayback();
});

chrome.runtime.onMessage.addListener((message, sender, sendResponse) => {
  if (!message || typeof message.type !== "string") {
    return undefined;
  }

  if (message.type === "PLAYBACK_UPDATE") {
    const tabId = sender.tab && sender.tab.id;
    if (typeof tabId !== "number" || !isSupportedUrl(sender.tab.url || "")) {
      sendResponse({ ok: false, error: "Не удалось определить вкладку источника." });
      return undefined;
    }

    tabPlayback.set(tabId, {
      playback: sanitizePlayback(message.playback, sender.tab.url),
      active: Boolean(sender.tab.active),
      audible: Boolean(sender.tab.audible),
      updatedAt: Date.now()
    });
    publishSelectedPlayback()
      .then((response) => sendResponse(response))
      .catch((error) => sendResponse({ ok: false, error: error.message }));
    return true;
  }

  if (message.type === "NATIVE_REQUEST") {
    if (sender.tab || !POPUP_COMMANDS.has(message.command)) {
      sendResponse({ ok: false, error: "Команда недоступна из этого контекста." });
      return undefined;
    }
    nativeRequest(message.command, message.payload || {})
      .then((response) => sendResponse(response))
      .catch((error) => sendResponse({ ok: false, error: error.message }));
    return true;
  }

  return undefined;
});

function connectNativeHost() {
  if (nativePort) {
    return nativePort;
  }

  try {
    const port = chrome.runtime.connectNative(HOST_NAME);
    nativePort = port;
    port.onMessage.addListener(handleNativeMessage);
    port.onDisconnect.addListener(handleNativeDisconnect);
    void nativeRequest("ping", {})
      .then(() => publishSelectedPlayback())
      .catch(() => undefined);
  } catch (_error) {
    nativePort = null;
    scheduleReconnect();
  }

  return nativePort;
}

function handleNativeMessage(message) {
  reconnectDelayMs = INITIAL_RECONNECT_DELAY_MS;
  automaticReconnectAttempts = 0;
  const requestId = message && message.requestId;
  const pending = pendingRequests.get(requestId);
  if (!pending) {
    return;
  }

  clearTimeout(pending.timeoutId);
  pendingRequests.delete(requestId);
  if (message.ok) {
    pending.resolve({ ok: true, ...(message.payload || {}) });
  } else {
    pending.reject(new Error(message.error || "Native Host вернул ошибку."));
  }
}

function handleNativeDisconnect() {
  const lastError = chrome.runtime.lastError;
  nativePort = null;
  rejectPending(lastError ? lastError.message : "Связь с Native Host потеряна.");
  if (lastError && /not found|not registered|forbidden|access.*denied/iu.test(lastError.message)) {
    automaticReconnectAttempts = MAX_AUTOMATIC_RECONNECT_ATTEMPTS;
    if (reconnectTimer) {
      clearTimeout(reconnectTimer);
      reconnectTimer = null;
    }
    return;
  }
  scheduleReconnect();
}

function rejectPending(message) {
  for (const pending of pendingRequests.values()) {
    clearTimeout(pending.timeoutId);
    pending.reject(new Error(message));
  }
  pendingRequests.clear();
}

function scheduleReconnect() {
  if (reconnectTimer || automaticReconnectAttempts >= MAX_AUTOMATIC_RECONNECT_ATTEMPTS) {
    return;
  }

  automaticReconnectAttempts += 1;
  reconnectTimer = setTimeout(() => {
    reconnectTimer = null;
    connectNativeHost();
  }, reconnectDelayMs);
  reconnectDelayMs = Math.min(reconnectDelayMs * 2, MAX_RECONNECT_DELAY_MS);
}

function nativeRequest(type, payload) {
  if (typeof type !== "string" || type.length === 0) {
    return Promise.reject(new Error("Не указана команда Native Host."));
  }

  const port = connectNativeHost();
  if (!port) {
    return Promise.reject(new Error("Native Host не установлен или недоступен."));
  }

  const requestId = Date.now().toString(36) + "-" + (requestSequence += 1).toString(36);
  return new Promise((resolve, reject) => {
    const timeoutId = setTimeout(() => {
      pendingRequests.delete(requestId);
      reject(new Error("Native Host не ответил вовремя."));
      try {
        port.disconnect();
      } catch (_error) {
        // Disconnect is best-effort; onDisconnect performs recovery.
      }
      if (nativePort === port) {
        nativePort = null;
        scheduleReconnect();
      }
    }, REQUEST_TIMEOUT_MS);

    pendingRequests.set(requestId, { resolve, reject, timeoutId });
    try {
      port.postMessage({ requestId, type, ...payload });
    } catch (error) {
      clearTimeout(timeoutId);
      pendingRequests.delete(requestId);
      reject(error);
    }
  });
}

async function publishSelectedPlayback() {
  const entries = Array.from(tabPlayback.values());
  const playing = entries
    // Chrome's audible flag is more reliable than mediaSession on players
    // such as Yandex Music, which may hide or replace the underlying <audio>.
    .filter((entry) => entry.playback && (entry.playback.playing || entry.audible))
    .sort((left, right) => score(right) - score(left) || right.updatedAt - left.updatedAt);
  const selected = playing[0] || entries.sort((left, right) => right.updatedAt - left.updatedAt)[0];
  const playback = selected
    ? { ...selected.playback, playing: playing.length > 0 && selected === playing[0] }
    : emptyPlayback();
  return nativeRequest("playback", { playback });
}

function score(entry) {
  return (entry.active ? 2 : 0) + (entry.audible ? 1 : 0);
}

function sanitizePlayback(value, senderUrl) {
  const playback = value || {};
  let senderHost = "";
  try {
    senderHost = new URL(senderUrl || "").hostname.toLowerCase();
  } catch (_error) {
    // The content-provided domain is used when Chrome hides sender.tab.url.
  }

  return {
    domain: (senderHost || String(playback.domain || "")).slice(0, 200),
    url: "",
    title: String(playback.title || "").slice(0, 300),
    artist: String(playback.artist || "").slice(0, 300),
    album: String(playback.album || "").slice(0, 300),
    playing: Boolean(playback.playing)
  };
}

function emptyPlayback() {
  return { domain: "", url: "", title: "", artist: "", album: "", playing: false };
}

function isSupportedUrl(value) {
  try {
    const host = new URL(value).hostname.toLowerCase();
    return Array.from(SUPPORTED_HOSTS).some(
      (allowed) => host === allowed || host.endsWith("." + allowed)
    );
  } catch (_error) {
    return false;
  }
}

connectNativeHost();
