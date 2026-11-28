# Moku

A calm little island for Windows. Moku sits at the top of the screen and keeps the everyday things in one place: what's playing, notifications, timers, reminders, files you're moving around, and a voice assistant. It can also replace the Windows taskbar with its own bar or Dock.

Dark theme, macOS-inspired, built for Windows 10 and 11 (x64).

## What it does

**The island**
- Music with album colours, a scrubber and a visualizer.
- Notifications in one tidy list; reminders with a time wheel; a focus timer.
- Tabs for files (a shelf you can drop things on and drag them out of), clipboard history, widgets, calls and controls.
- Screenshots show up as a thumbnail you can drag straight into a chat, a folder or a browser.
- A small dot beside the island while an app uses the camera, microphone or screen sharing.
- Steps aside in games: a slim FPS strip, and an automatic resource saver that lowers Moku's own load.

**Taskbar and Dock** (optional)
- Four styles: Grouped, Dock at the edge, Minimal bar and Floating Dock.
- Drag to reorder, pin and unpin; hidden tray icons live in a flyout.
- Tray, quick settings and the clock can sit on the bar or in a small capsule at the top right.

**Voice assistant** (optional)
- Wake word "Moku" or a hotkey. Speech is recognised on the PC (Vosk, a streaming zipformer and GigaAM via sherpa-onnx); no audio leaves the machine for commands.
- Offline commands: volume, brightness, media, timers, reminders, lock, screen off, small talk.
- For open questions it can use a local model (Ollama or any OpenAI-compatible server such as LM Studio) or a cloud provider you choose: OpenAI, Anthropic, Google Gemini, YandexGPT, GigaChat or OpenRouter. Optional web search through Tavily, Brave or your own SearXNG.
- Voices: Windows voices, local neural voices (Piper, Supertonic, Silero), cloud voices (Yandex, OpenAI, ElevenLabs) and your own RVC voices through Applio, plus a few playful voice effects.

**Accessibility**: text up to 200%, keyboard navigation in Settings and onboarding, Reduce Motion, contrast checked against WCAG 2.2 AA.

**Languages**: 21 interface languages; Russian and English are complete.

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

## Layout

| Path | What's there |
|---|---|
| `src/Moku` | The app: island, taskbar, Settings, assistant, platform code |
| `src/Moku.Core` | Platform-free logic: layout, rules, widgets, media, motion |
| `tests/Moku.Tests` | Unit and rendering tests |
| `installer` | The setup app and its build script |
| `assets` | Fonts, sounds, icons and brand artwork |
| `docs` | Design tokens and the resource-saver notes |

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

Moku — спокойный «остров» вверху экрана Windows: музыка, уведомления, таймеры, напоминания, файлы, буфер обмена, виджеты и голосовой ассистент. По желанию заменяет панель задач своей панелью или Доком. Распознавание речи работает на компьютере; для сложных вопросов ассистент подключается к локальной модели (Ollama, LM Studio) или к облачной нейросети на ваш выбор. Сборка — командами выше, лицензия — MIT.
