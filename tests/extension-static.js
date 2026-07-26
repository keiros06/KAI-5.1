"use strict";

const crypto = require("crypto");
const fs = require("fs");
const path = require("path");

const root = path.resolve(__dirname, "..");
const extension = path.join(root, "extension");
const manifest = JSON.parse(fs.readFileSync(path.join(extension, "manifest.json"), "utf8"));
const popupHtml = fs.readFileSync(path.join(extension, "popup.html"), "utf8");
const popupJs = fs.readFileSync(path.join(extension, "popup.js"), "utf8");
const worker = fs.readFileSync(path.join(extension, "sw.js"), "utf8");

assert(manifest.manifest_version === 3, "manifest is not MV3");
assert(manifest.name === "KAI 5.1", "unexpected product name");
assert(manifest.version === "1.3.6", "release manifest version is stale");
for (const jargon of ["Native Host", "APO configuration", "Конфигурация APO", "ОШИБКА DSP", "DSP · 5.1", "LOCAL PROCESSING"]) {
  assert(!popupHtml.includes(jargon) && !popupJs.includes(jargon), "technical jargon remains visible: " + jargon);
}
assert(manifest.action.default_popup === "popup.html", "popup is not registered");
for (const id of ["centerLevelDb", "surroundLevelDb", "lfeLevelDb"]) {
  assert(new RegExp(`id="${id}"[^>]+max="0"`, "u").test(popupHtml), `${id} still permits unsafe positive gain`);
}
assert(/id="rearOutputGainDb"[^>]+min="0"[^>]+max="3"/u.test(popupHtml),
  "rear output gain does not use the safe 0..3 dB range");
assert(popupHtml.includes('data-i18n="balanceSafeHint"'), "safe balance explanation is missing");

const digest = crypto.createHash("sha256")
  .update(Buffer.from(manifest.key, "base64"))
  .digest()
  .subarray(0, 16)
  .toString("hex");
const extensionId = digest.replace(/[0-9a-f]/gu, (digit) => "abcdefghijklmnop"[parseInt(digit, 16)]);
assert(extensionId === "belbcenoceaidpeiphgjnlmdkehjccfb", "stable extension ID changed");

for (const relative of [
  manifest.background.service_worker,
  manifest.action.default_popup,
  ...Object.values(manifest.icons),
  ...Object.values(manifest.action.default_icon)
]) {
  assert(fs.existsSync(path.join(extension, relative)), "manifest asset missing: " + relative);
}

for (const id of [
  "app", "themeButton", "statusBadge", "connectionDot", "domainLine", "trackLine",
  "artistLine", "profileLine", "enabledCheck", "autoSwitchCheck", "headroomDb",
  "centerLevelDb", "surroundLevelDb", "rearOutputGainDb", "rearOutputGainDbValue", "lfeLevelDb", "saveQuickButton",
  "openAppButton", "feedback"
]) {
  assert(popupHtml.includes('id="' + id + '"'), "popup element missing: " + id);
  assert(popupJs.includes('getElementById("' + id + '")'), "popup binding missing: " + id);
}

assert(worker.includes('const HOST_NAME = "com.andrew.surround_studio"'), "native host name changed");
assert(worker.includes("chrome.tabs.onActivated"), "active tab tracking missing");
assert(worker.includes("publishSelectedPlayback"), "playback resync missing");
assert(worker.includes("MAX_AUTOMATIC_RECONNECT_ATTEMPTS"), "native reconnect attempts are not bounded");
assert(worker.includes("automaticReconnectAttempts >= MAX_AUTOMATIC_RECONNECT_ATTEMPTS"), "native reconnect loop is not capped");
assert(worker.includes("entry.playback.playing || entry.audible"), "Chrome audible fallback is missing");
assert(popupJs.includes('state.effectivePreset || settings.presetName') &&
       popupJs.includes('t("stereoDescription")'),
  "stereo passthrough status is missing");
assert(popupJs.includes("let quickBalanceDirty = false") &&
       popupJs.includes("if (!quickBalanceDirty)") &&
       popupJs.includes("quickBalanceDirty = true"),
  "quick-balance draft is overwritten by background refresh");
assert(popupJs.includes("settings.rearOutputGainDb = Number(elements.rearOutputGainDb.value)"),
  "rear output gain is not saved by quick balance");
assert(worker.includes("POPUP_COMMANDS.has(message.command)"), "popup native-command allowlist is missing");
assert(worker.includes("!isSupportedUrl(sender.tab.url || \"\")"), "playback sender URL is not validated");

const pageBridge = fs.readFileSync(path.join(extension, "page-bridge.js"), "utf8");
assert(pageBridge.includes("const PAUSE_GRACE_MS = 5000"), "track transition grace is too short");

for (const file of fs.readdirSync(extension).filter((name) => name.endsWith(".js"))) {
  const text = fs.readFileSync(path.join(extension, file), "utf8");
  assert(!/\beval\s*\(/u.test(text), "eval is forbidden: " + file);
  assert(!/new\s+Function\s*\(/u.test(text), "Function constructor is forbidden: " + file);
  assert(!/https?:\/\//u.test(text), "unexpected remote URL in executable code: " + file);
}

process.stdout.write("extension-static: ok (" + extensionId + ")\n");

function assert(condition, message) {
  if (!condition) throw new Error(message);
}
