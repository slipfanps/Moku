# Contributing to Moku

Thanks for wanting to help. Bug reports, translations, design notes and pull requests are all welcome.

## Reporting a bug

Open an issue and include:

- Moku version (Settings → About) and Windows version (10 or 11, build number).
- What you did, what you expected, and what happened instead.
- A screenshot or a short screen recording if it is a visual problem.
- The log file `%APPDATA%\Moku\moku.log`. Check it for anything personal before attaching.

## Building and testing

You need Windows 10/11 x64 and the [.NET 10 SDK](https://dotnet.microsoft.com/).

```powershell
dotnet build src\Moku\Moku.csproj -c Release
dotnet test tests\Moku.Tests\Moku.Tests.csproj -c Release
```

Tests that render or start the app use a separate data folder (`MOKU_DATA_DIR`), so they never touch your own settings.

## Pull requests

- Keep each pull request to one change, and describe what it changes and why.
- Run the tests before you open it.
- Follow the existing code style; `docs/design-tokens.md` has the colours, spacing and motion values the interface uses.
- New interface text goes through the localization files in `src/Moku` (English first; Russian if you can).
- Never commit API keys, tokens, `.env` files, speech models or voice files. Users enter their own keys in Settings.
- Third-party code, fonts, sounds or icons need a licence that allows redistribution; add them to `THIRD_PARTY_NOTICES.md`.

By contributing, you agree that your contribution is released under the [MIT License](LICENSE).
