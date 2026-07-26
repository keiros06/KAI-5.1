(() => {
  "use strict";

  const MESSAGE_SOURCE = "surround-studio-page";
  const CONTENT_SOURCE = "surround-studio-content";
  const POLL_INTERVAL_MS = 1200;
  const HEARTBEAT_INTERVAL_MS = 5000;
  const PAUSE_GRACE_MS = 5000;
  let lastSignature = "";
  let lastPublishedAt = 0;
  let lastPlayingAt = 0;

  function readPlayback() {
    const mediaSession = navigator.mediaSession;
    const metadata = mediaSession && mediaSession.metadata ? mediaSession.metadata : null;
    const elements = Array.from(document.querySelectorAll("audio, video"));
    const elementPlaying = elements.some(
      (element) => !element.paused && !element.ended && !element.muted && element.volume > 0
    );
    const sessionState = mediaSession && mediaSession.playbackState
      ? mediaSession.playbackState
      : "none";
    const rawPlaying = elementPlaying || sessionState === "playing";

    if (rawPlaying) {
      lastPlayingAt = Date.now();
    }

    const playing = rawPlaying || Date.now() - lastPlayingAt < PAUSE_GRACE_MS;
    const fallbackTitle = cleanDocumentTitle(document.title);
    return {
      domain: location.hostname.toLowerCase(),
      title: cleanText(metadata && metadata.title ? metadata.title : fallbackTitle),
      artist: cleanText(metadata && metadata.artist ? metadata.artist : ""),
      album: cleanText(metadata && metadata.album ? metadata.album : ""),
      playing
    };
  }

  function cleanDocumentTitle(value) {
    return String(value || "")
      .replace(/\s[-|·]\s(?:Яндекс Музыка|YouTube Music|YouTube|Spotify|SoundCloud|VK Музыка).*$/iu, "")
      .trim();
  }

  function cleanText(value) {
    return String(value || "").replace(/\s+/gu, " ").trim().slice(0, 300);
  }

  function publish(force = false) {
    const playback = readPlayback();
    const signature = JSON.stringify(playback);
    const now = Date.now();
    if (!force && signature === lastSignature && now - lastPublishedAt < HEARTBEAT_INTERVAL_MS) {
      return;
    }

    lastSignature = signature;
    lastPublishedAt = now;
    window.postMessage({ source: MESSAGE_SOURCE, playback }, "*");
  }

  window.setInterval(publish, POLL_INTERVAL_MS);
  window.addEventListener("message", (event) => {
    if (event.source === window && event.data && event.data.source === CONTENT_SOURCE && event.data.type === "ready") {
      publish(true);
    }
  });
  window.addEventListener("pageshow", () => publish(true));
  window.addEventListener("pagehide", () => {
    const playback = readPlayback();
    playback.playing = false;
    window.postMessage({ source: MESSAGE_SOURCE, playback }, "*");
  });
  document.addEventListener("visibilitychange", () => publish(true));
  publish(true);
})();
