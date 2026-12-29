# Contributing to Easy Download

Thanks for your interest in improving Easy Download!

## Reporting issues

Please use the GitHub issue templates and include:

- Windows version and display scaling (e.g. Windows 11, 150%).
- App version (visible in Settings / About and the title bar badge) and whether you use the installer or portable build.
- Clear steps to reproduce, expected vs. actual behavior.
- For accessibility issues: screen reader name/version (NVDA, Narrator, JAWS), the exact element/screen, and what was or was not announced.

Do not include personal information, private URLs, or copyrighted content you do not own.

## Development setup

Requirements:

- Windows 10/11 x64
- .NET 8 SDK
- Inno Setup 6 (only for building the installer)
- Optional: a screen reader (NVDA/Narrator) for accessibility testing

```powershell
dotnet build EasyDownload\EasyDownload.csproj -c Release
dotnet run --project EasyDownload\EasyDownload.csproj
```

To build the portable package and installer:

```powershell
powershell -ExecutionPolicy Bypass -File .\build-csharp.ps1
```

## Coding guidelines

- Keep the app dependency-free: no third-party NuGet packages unless discussed in an issue first.
- Every user-facing string must be added to `Services/Localization.cs` in both Arabic and English.
- Accessibility is a core feature:
  - New status/state transitions must be announced through `StatusText.Announce(...)` or another live region.
  - New lists must expose a full `AutomationProperties.Name` per row and support Up/Down arrow navigation.
  - In RTL/Arabic mode, verify layout, focus order and announcements.
- The `<Version>` in `EasyDownload/EasyDownload.csproj` is the only source of truth. `build-csharp.ps1` passes it to `installer.iss`; do not duplicate or hard-code it there.
- Preserve UTF-8 BOM on `installer.iss` and `LICENSE.txt` (required for Arabic text in Inno Setup).
- Keep UI-thread work off the download pipeline hot path; coalesce frequent progress updates.
- Run `dotnet build -c Release`, the tests, `dotnet format --verify-no-changes`, and `scripts/check-localization.ps1`.

## Accessibility release gate

Do not tag a new release before completing `docs/accessibility-test-matrix.md`. Record the exact screen-reader output, reader and Windows versions, and the session date. Link every failed result to an open accessibility issue, and mention the session in `CHANGELOG.md` and the release notes.

## Pull requests

1. Fork the repository and create a feature branch.
2. Make focused changes with clear commit messages.
3. Test at least:
   - Build (`dotnet build -c Release`) and full packaging (`build-csharp.ps1`).
   - A direct-link download and a media-site download.
   - Pause/resume/cancel and completion announcements.
   - Arrow navigation in the download list, history, and About lists.
   - Settings save, update check behavior (with and without network).
   - Both Arabic and English UI and both light/dark themes.
4. Update `CHANGELOG.md` and screenshots/docs if the UI changes.
5. Complete or explicitly defer each accessibility, localization, and documentation item in the pull request checklist.

By contributing, you agree that your contributions are licensed under the project's license in [LICENSE.txt](LICENSE.txt).
