# Third-party notices

## Sounds

The reminder and focus timer sounds in `assets/Sounds/` come from one pack:

- **Pack:** Interface Sounds (1.0)
- **Author:** Kenney (Kenney Vleugels), https://www.kenney.nl
- **Source:** https://kenney.nl/assets/interface-sounds
- **Licence:** Creative Commons Zero (CC0 1.0 Universal), https://creativecommons.org/publicdomain/zero/1.0/
  The pack's own `License.txt` says: "This content is free to use in personal, educational and commercial
  projects." Credit is not required; it is given here anyway.

Moku's files are trimmed, faded, levelled to about -18 LUFS and converted from OGG Vorbis to 16-bit PCM WAV
(44.1 kHz). Each one maps to a file in the pack:

| Moku file       | Pack file              |
|-----------------|------------------------|
| Chime.wav       | confirmation_004.ogg   |
| Glass.wav       | glass_001.ogg          |
| Rise.wav        | confirmation_001.ogg   |
| Sparkle.wav     | confirmation_002.ogg   |
| Cascade.wav     | question_002.ogg       |
| DingDong.wav    | question_004.ogg       |
| Bubble.wav      | drop_004.ogg           |
| Pluck.wav       | pluck_002.ogg          |
| Pebble.wav      | glass_003.ogg          |
| SoftKnock.wav   | bong_001.ogg           |

The "Windows: …" choices play sounds from `C:\Windows\Media` that are already on the PC. Moku does not ship them.

## Libraries

Licences as stated in each package's NuGet metadata.

| Component | Licence | Source |
|---|---|---|
| SkiaSharp, SkiaSharp.HarfBuzz, HarfBuzzSharp, SkiaSharp.Direct3D.Vortice | MIT | https://github.com/mono/SkiaSharp |
| Vortice.Windows (DXGI, Direct3D 11/12, Direct2D, DirectComposition) | MIT | https://github.com/amerkoleci/Vortice.Windows |
| ManagedShell | Apache-2.0 | https://github.com/cairoshell/ManagedShell |
| NAudio (Core, Wasapi) | MIT | https://github.com/naudio/NAudio |
| QRCoder | MIT | https://github.com/codebude/QRCoder |
| Velopack | MIT | https://github.com/velopack/velopack |
| System.Management | MIT | https://github.com/dotnet/runtime |
| Microsoft.Web.WebView2 | Microsoft WebView2 SDK licence | https://aka.ms/webview |
| Vosk | Apache-2.0 | https://alphacephei.com/vosk/ |
| sherpa-onnx | Apache-2.0 | https://github.com/k2-fsa/sherpa-onnx |
| piper-phonemize | GPL-3.0-or-later | https://github.com/csukuangfj/piper-phonemize |

piper-phonemize is used only for the optional Piper voices. Its GPL licence applies to binary builds that
include it: redistributing such a build means offering it under the GPL as well. The source code of Moku itself
remains MIT.

## Fonts

| Font | Licence | Author |
|---|---|---|
| Inter, Inter Display | SIL Open Font License 1.1 (`assets/Fonts/OFL-Inter.txt`) | Rasmus Andersson |
| Geist, Geist Mono, Geist Pixel | SIL Open Font License 1.1 (`assets/Fonts/OFL.txt`) | Vercel |
| Quicksand | SIL Open Font License 1.1 (`assets/Fonts/OFL-Quicksand.txt`) | Andrew Paglinawan |

## Icons

Many interface glyphs follow the Lucide icon set (https://lucide.dev), ISC License, Copyright (c) Lucide
Contributors.

## Speech models and voices

Moku does not ship speech models or neural voices. They are downloaded on demand from their official sources
and keep their own licences; Settings shows each voice's licence next to it. Notable ones:

- GigaAM (speech recognition, Sber): MIT.
- Vosk models (Alpha Cephei) and sherpa-onnx zipformer models: Apache-2.0.
- Piper voices: licence per voice (see each voice's model card).
- Silero voices: the v5 Russian model is CC BY-NC 4.0 (non-commercial use only); v5_cis_base is MIT.
- Custom RVC voices are the user's own files; Moku only loads them.
