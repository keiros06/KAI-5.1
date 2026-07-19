<div align="center">
  <img src="extension/icons/icon-128.png" width="96" height="96" alt="KAI 5.1 logo">
  <h1>KAI 5.1</h1>
  <p><strong>Объёмный звук браузера на реальной акустике 5.1 — локально, понятно и без захвата аудиопотока.</strong></p>
  <p>
    <img alt="Windows 10/11" src="https://img.shields.io/badge/Windows-10%20%7C%2011-8b5f68">
    <img alt=".NET 10" src="https://img.shields.io/badge/.NET-10-c97081">
    <img alt="Chrome MV3" src="https://img.shields.io/badge/Chrome-MV3-d59aa7">
    <img alt="License Apache-2.0" src="https://img.shields.io/badge/license-Apache--2.0-7b9b83">
    <img alt="No telemetry" src="https://img.shields.io/badge/telemetry-none-7b9b83">
  </p>
</div>

KAI 5.1 преобразует обычное стерео из Chrome в синтезированный 5.1 и выводит его через выбранные колонки Windows. Фронты сохраняют исходный сигнал, центр усиливает устойчивую середину, тылы создают пространство, а сабвуфер получает низкочастотную составляющую.

> KAI создаёт качественный апмикс, но не восстанавливает шесть исходных студийных дорожек. Для настоящего многоканального материала используйте профиль «Исходный 5.1».

## Возможности

- готовые пространственные профили: KAI Spatial, Нейтральный, Объёмный, Клуб, Стерео и Исходный 5.1;
- 10-полосный эквалайзер с Rock, Hip-Hop, R&B, Vocal, Warm, Detail и Bass;
- мгновенное применение EQ по клику и сохранение до 20 собственных пресетов;
- отдельная вкладка основных настроек: язык, тема и размер окна;
- адаптивный интерфейс для обычных, HiDPI и ультрашироких мониторов;
- поканальные уровни, задержки, расстояния, кроссоверы и схема комнаты;
- локальная связь расширения с программой без захвата или отправки аудио;
- понятная проверка системы и подробный журнал только для диагностики;
- единый self-contained Setup: .NET отдельно устанавливать не требуется;
- русский, английский, немецкий и французский интерфейс.

## Что понадобится

- Windows 10/11 x64;
- физический или виртуальный выход, настроенный в Windows как 5.1;
- Google Chrome или совместимый Chromium-браузер;
- [Equalizer APO](https://sourceforge.net/projects/equalizerapo/), заранее подключённый к нужному аудиоустройству.

Equalizer APO не входит в KAI и устанавливается отдельно. Если он уже подключён к нужным колонкам, переустанавливать его не нужно.

## Быстрый старт

1. Скачайте финальный архив `KAI-5.1-1.2.0-Release.zip` из Releases.
2. Распакуйте архив и запустите `KAI-5.1-Setup.exe` от администратора.
3. Выберите каталог, пройдите проверку и завершите установку.
4. Откройте `chrome://extensions`, включите режим разработчика и загрузите папку `extension` из каталога KAI.
5. Запустите KAI, откройте «Проверка системы» и подключите используемые колонки.
6. Включите KAI 5.1 и выберите профиль звучания.

Подробная инструкция: [DEPLOY.md](DEPLOY.md). Типовые проблемы: [TROUBLESHOOTING.md](TROUBLESHOOTING.md).

## Как устроен звук

KAI не воспроизводит шесть копий одной дорожки. Матрица сохраняет L/R, создаёт центр из общей части каналов, тылы — из их различий, а сабвуфер — из отфильтрованного баса. Обработка применяется локально на выбранном выходе Windows.

Техническая схема и границы архитектуры вынесены в [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md). Значения жанровых кривых и методика их выбора — в [docs/EQ-PRESETS.md](docs/EQ-PRESETS.md).

## Приватность

KAI не содержит телеметрии и не отправляет разработчику аудио, названия треков, настройки, сведения об устройстве или журналы. Локально хранятся только настройки, правила, состояние расширения и диагностические файлы. Полное описание: [Privacy Notice](LEGAL/PRIVACY-ru.txt).

Расширение сообщает программе адрес текущего сайта, название трека и состояние воспроизведения. Сам аудиопоток остаётся в Windows.

## Сборка

Нужны Windows x64, Git, Node.js и .NET 10 SDK.

```powershell
# Обычная сборка
.\scripts\build.ps1 -Configuration Release -Version 1.2.0

# Self-contained пакет
.\scripts\package.ps1 -Version 1.2.0

# Setup и финальный пользовательский архив
.\scripts\build-release.ps1 -Version 1.2.0
```

Публиковать следует `release/KAI-5.1-1.2.0-Release.zip`. Файл `*-win-x64.zip` — внутренний payload установщика.

## Проверки

```powershell
node --check .\extension\sw.js
node .\tests\extension-static.js
.\scripts\build.ps1 -Configuration Release -Version 1.2.0
node .\tests\native-smoke.js
dotnet run --project .\tests\SurroundStudio.CoreSmoke\SurroundStudio.CoreSmoke.csproj -c Release
powershell -ExecutionPolicy Bypass -File .\tests\installer-static.ps1
```

CI-конфигурация находится в [.github/workflows/ci.yml](.github/workflows/ci.yml).

## Участие и безопасность

- изменения и локальная сборка: [CONTRIBUTING.md](CONTRIBUTING.md);
- история релизов: [CHANGELOG.md](CHANGELOG.md);
- сообщения об уязвимостях: [SECURITY.md](SECURITY.md);
- правила общения: [CODE_OF_CONDUCT.md](CODE_OF_CONDUCT.md).

Исходники KAI распространяются по [Apache License 2.0](LICENSE). Атрибуция находится в [NOTICE](NOTICE), юридические документы и лицензии компонентов — в [LEGAL](LEGAL).