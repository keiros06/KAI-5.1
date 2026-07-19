(() => {
  "use strict";

  const PAGE_SOURCE = "surround-studio-page";
  const CONTENT_SOURCE = "surround-studio-content";
  const HEARTBEAT_INTERVAL_MS = 5000;
  let lastSignature = "";
  let lastSentAt = 0;

  window.addEventListener("message", (event) => {
    if (event.source !== window || !event.data || event.data.source !== PAGE_SOURCE) {
      return;
    }

    const playback = sanitizePlayback(event.data.playback);
    const signature = JSON.stringify(playback);
    const now = Date.now();
    if (signature === lastSignature && now - lastSentAt < HEARTBEAT_INTERVAL_MS) {
      return;
    }

    lastSignature = signature;
    lastSentAt = now;
    chrome.runtime.sendMessage({ type: "PLAYBACK_UPDATE", playback }).catch(() => undefined);
  });

  function sanitizePlayback(value) {
    const playback = value || {};
    return {
      domain: String(playback.domain || location.hostname).toLowerCase().slice(0, 200),
      url: "",
      title: String(playback.title || "").slice(0, 300),
      artist: String(playback.artist || "").slice(0, 300),
      album: String(playback.album || "").slice(0, 300),
      playing: Boolean(playback.playing)
    };
  }

  window.postMessage({ source: CONTENT_SOURCE, type: "ready" }, "*");
})();
