<p align="center">
  <img src="assets/brand/moku-icon.svg" width="96" height="96" alt="Moku icon">
</p>

<h1 align="center">Moku</h1>

<p align="center">
  A calm little island for the top of the Windows screen.<br>
  Music, notifications, timers, files, widgets and a voice assistant in one place, plus an optional taskbar or Dock.
</p>

<p align="center">
  <img alt="Windows 10 and 11, x64" src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4">
  <img alt=".NET 10" src="https://img.shields.io/badge/.NET-10-512BD4">
  <img alt="MIT License" src="https://img.shields.io/badge/license-MIT-2ea44f">
</p>

![A desktop with Moku: the island playing music at the top, the floating Dock at the bottom](docs/screenshots/hero.png)

Moku sits at the top of the screen and stays out of the way until you need it. Hover over it and it opens into a card for what's playing, your notifications, quick controls, the files you're moving around, clipboard history and widgets. It can also replace the Windows taskbar with its own bar or Dock. Dark, macOS-inspired, made for Windows 10 and 11 (x64).

All screenshots below come from Moku's own renderers with made-up demo data; see [Screenshots](#how-the-screenshots-are-made).

## The island

| | |
|---|---|
| ![The music card: cover, title, artist, controls and a wave progress bar](docs/screenshots/island_media.png) | ![Quick controls: brightness and volume sliders, Wi-Fi, Bluetooth, Night light, Focus, Mute, battery and power mode](docs/screenshots/island_controls.png) |
| **Music.** Album colours, a scrubber and a visualizer, for any app that plays media. | **Quick controls.** Brightness, volume, Wi-Fi, Bluetooth, Night light, Focus, power mode. |
| ![Notifications as a tidy list with app icons and times](docs/screenshots/island_notifications.png) | ![Clipboard history as cards: text, a link, a command and a colour](docs/screenshots/island_clipboard.png) |
| **Notifications.** One list, newest first; open one to read it in full. | **Clipboard history.** Text, links, code, colours, images and files, with pinned snippets. |
| ![The file shelf holding a video, a song, a PDF, an archive and a folder](docs/screenshots/island_shelf.png) | ![Widgets: today's date with the next event, weather, a focus timer and battery](docs/screenshots/island_widgets.png) |
| **Shelf.** Drop files on the island to park them; drag them out into any app. | **Widgets.** Up to four at a time: calendar, weather, timer, stats, clock, to-dos, notes and more. |
| ![The per-app volume mixer](docs/screenshots/island_mixer.png) | ![The resting island: a slim pill with the cover and a pixel visualizer](docs/screenshots/island_compact.png) |
| **App mixer.** Volume for each app that's making sound. | **At rest.** A slim pill with the cover and a visualizer; it can also show the time, weather or the next event. |

## Themes

![The quick-controls card in eight surfaces: Black, OLED, Graphite, Glass, Lavender, Peach, Sakura and Pink glass](docs/screenshots/themes.png)

Nine surfaces (Black, OLED, Graphite, Glass, Acrylic on Windows 11, and the soft themes Lavender, Peach, Sakura and Pink glass, which bring their own accent and a little ambient motion) and twelve accent colours, including your Windows accent. You can also change the island's shape (island or notch), size, corners, its edge (top, left or right), the visualizer and the progress bar (wave, pixels, comet, song shape, hearts).

## Taskbar and Dock

Optional: Moku can hide the Windows taskbar and draw its own. Four styles:

**Grouped**: apps on the left; tray, quick settings and clock on the right, with the song and timer in between.

![The Grouped taskbar](docs/screenshots/taskbar_grouped.png)

**Dock at the edge**: just the apps; the tray, quick settings and clock open from "•••".

<img src="docs/screenshots/taskbar_dock.png" width="560" alt="The Dock at the bottom edge">

**Minimal bar**: the apps and a clock.

<img src="docs/screenshots/taskbar_minimal.png" width="570" alt="The Minimal bar">

**Floating Dock**: a translucent Dock that floats above the bottom edge.

<img src="docs/screenshots/taskbar_floating.png" width="590" alt="The Floating Dock over a bright wallpaper">

Drag icons to reorder them, pin and unpin apps; hidden tray icons live in a flyout. The tray, quick settings and clock can sit on the bar or in a small capsule at the top right.

## Settings

| | |
|---|---|
| ![Settings, Appearance: a live preview of the island above its options](docs/screenshots/settings_appearance.png) | ![Settings, Widgets: the widgets on the island and the gallery](docs/screenshots/settings_widgets.png) |
| ![Settings, Taskbar: the Moku taskbar, its style and the tray](docs/screenshots/settings_taskbar.png) | ![Settings, Assistant: activation, microphone, language and answers](docs/screenshots/settings_assistant.png) |

Every change shows up at once in a live preview of the island. Settings has search, full keyboard navigation and text scaling.

## What it does

**The island**
- Music with album colours, a scrubber and a visualizer; the song title can stay in the closed island.
- Notifications in one tidy list; reminders with a time wheel; a focus timer.
- Tabs for files (a shelf you can drop things on and drag them out of), clipboard history, widgets, calls, controls, a web panel, a launcher and a PC deck. Turn off any tab you don't use.
- Screenshots and screen recordings show up as a thumbnail you can drag straight into a chat, a folder or a browser.
- HUDs for volume, brightness, battery, Bluetooth devices and Caps Lock/Num Lock, replacing the Windows volume popup if you like.
- A small dot beside the island while an app uses the camera, microphone or screen sharing.
- Downloads and video exports show their progress live.

**Calls, streaming and games**
- A call timer, a microphone HUD, and a meeting clock that shows how long the meeting in your calendar has left.
- OBS Studio: see and control recording and streaming from the island; a stream chat drawer for Twitch and YouTube.
- Steps aside in games: a slim strip with FPS, CPU, GPU, RAM and network, and an automatic resource saver that lowers Moku's own load.

**AI agents and scripts**
- Claude Code, Codex, Cursor and Antigravity agents appear on the island, and Moku tells you when one finishes or needs you.
- Your own scripts and builds can post a notification or a status tile through a local endpoint (`127.0.0.1` only) or `Moku.exe --notify`.

**Phone**
- Send files and copied text between the PC and a phone on the same network: scan a QR code, nothing to install.

**Taskbar and Dock** (optional)
- Four styles: Grouped, Dock at the edge, Minimal bar and Floating Dock.
- Drag to reorder, pin and unpin; hidden tray icons live in a flyout.

**Voice assistant** (optional)
- Wake word "Moku" or a hotkey. Speech is recognised on the PC (Vosk, a streaming zipformer and GigaAM via sherpa-onnx); no audio leaves the machine for commands.
- Offline commands: volume, brightness, media, timers, reminders, lock, screen off, small talk.
- For open questions it can use a local model (Ollama or any OpenAI-compatible server such as LM Studio) or a cloud provider you choose: OpenAI, Anthropic, Google Gemini, YandexGPT, GigaChat or OpenRouter. Optional web search through Tavily, Brave or your own SearXNG.
- Voices: Windows voices, local neural voices (Piper, Supertonic, Silero), cloud voices (Yandex, OpenAI, ElevenLabs) and your own RVC voices through Applio, plus a few playful voice effects.

**Accessibility**: text up to 200%, keyboard navigation in Settings and onboarding, Reduce Motion, contrast checked against WCAG 2.2 AA.

**Languages**: 21 interface languages; Russian and English are complete.

**Privacy**: no account, no telemetry. Settings and history stay on your PC; cloud services are used only if you turn them on and enter your own key.

## Building

Requirements: Windows 10/11 x64 and the [.NET 10 SDK](https://dotnet.microsoft.com/).

```powershell
dotnet build src\Moku\Moku.csproj -c Release
dotnet test tests\Moku.Tests\Moku.Tests.csproj -c Release
```

The app is `src\Moku\bin\Release\net10.0-windows10.0.19041.0\Moku.exe`.

To build the installer (a self-contained app, packed into `dist\installer\MokuSetup-<version>.exe`):

```powershell
powershell -ExecutionPolicy Bypass -File installer\build.ps1
```

The installer needs no admin rights, installs to `%LOCALAPPDATA%\Programs\Moku`, and downloads speech models and voices from their official sources only if you pick them.

### How the screenshots are made

The images in `docs/screenshots` are rendered by `tests/Moku.Tests/ReadmeScreenshots.cs` with the real island, taskbar and Settings code and made-up demo data. To regenerate them:

```powershell
$env:MOKU_GEN_SCREENSHOTS = '1'
dotnet test tests\Moku.Tests -c Release --filter "FullyQualifiedName~ReadmeScreenshots.RenderIslandAndTaskbar"
dotnet test tests\Moku.Tests -c Release --filter "FullyQualifiedName~ReadmeScreenshots.RenderSettingsPages"
```

The Settings shots open a real window for a few seconds per page and use a temporary data folder.

## Layout

| Path | What's there |
|---|---|
| `src/Moku` | The app: island, taskbar, Settings, assistant, platform code |
| `src/Moku.Core` | Platform-free logic: layout, rules, widgets, media, motion |
| `tests/Moku.Tests` | Unit and rendering tests, and the screenshot generator |
| `installer` | The setup app and its build script |
| `assets` | Fonts, sounds, icons and brand artwork |
| `docs` | Design tokens, resource-saver notes, Gemini setup and screenshots |

## Where Moku keeps things

- Settings, voices and history: `%APPDATA%\Moku`
- Speech models and caches: `%LOCALAPPDATA%\Moku`
- Recordings: `Videos\Moku`; files received from a phone: `Downloads\Moku`

For tests and screenshots, `MOKU_DATA_DIR` points Moku at a separate data folder, so a test run never touches your settings.

## Contributing and security

Bug reports, translations and pull requests are welcome; see [CONTRIBUTING.md](CONTRIBUTING.md). Please report security problems privately, as described in [SECURITY.md](SECURITY.md).

Moku never ships API keys. Cloud assistants and voices use keys you enter yourself in Settings, stored encrypted with Windows DPAPI.

## License

Moku is released under the [MIT License](LICENSE). Third-party components, fonts, sounds and models keep their own licences; see [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md). Note that one optional dependency (piper-phonemize, used by the Piper voices) is GPL-3.0-or-later, which matters if you redistribute builds that include it.

---

### Коротко по-русски

Moku — спокойный «остров» вверху экрана Windows. Наведите на него курсор, и он раскроется в карточку: музыка, уведомления, быстрые настройки, микшер, полка для файлов, история буфера обмена и виджеты. Есть девять тем оформления и двенадцать акцентных цветов, HUD громкости и яркости, таймер звонков, связь с OBS и чат стрима, полоска FPS в играх, уведомления от ИИ-агентов (Claude Code, Codex, Cursor, Antigravity) и обмен файлами с телефоном по QR-коду. По желанию Moku заменяет панель задач одним из четырёх стилей: «Группами», «Док у края», «Минимальная» и «Плавающий док». Голосовой ассистент распознаёт речь прямо на компьютере; для сложных вопросов подключается к локальной модели (Ollama, LM Studio) или к облачной нейросети на ваш выбор. Без аккаунта и телеметрии. Сборка — командами выше, лицензия — MIT.
