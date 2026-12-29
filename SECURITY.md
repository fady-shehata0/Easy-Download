# Security Policy

## Supported versions

| Version | Supported |
|---|---|
| 2.1.x | ✅ |
| 2.0.x | ⚠️ Security fixes only via upgrade to 2.1.x |
| Older / legacy builds | ❌ |

## Reporting a vulnerability

Please **do not** open a public issue for security problems.

Contact the developer privately:

- Telegram: [@fady_shehata](https://t.me/fady_shehata)
- Facebook: [fady.shehata.eg](https://fb.com/fady.shehata.eg)

Include a description, reproduction steps, affected version, and potential impact. You should receive a response within a few days.

## Scope and design notes

- Easy Download downloads content only from URLs you provide. It does not bypass DRM or access controls.
- Updates are checked from GitHub Releases (`api.github.com/repos/fady-shehata0/Easy-Download`). Downloaded installers are saved to the user's Downloads folder, verified against `SHA256SUMS.txt`, and run only after a separate confirmation shown after verification. Active downloads are handled and state is saved before the application closes.
- Settings and history are stored locally as plain JSON under `%AppData%\EasyDownload`.
- The app does not collect telemetry or send usage data anywhere.
- Helper tools (`yt-dlp.exe`, `ffmpeg.exe`) are bundled; the build script verifies the pinned `yt-dlp` SHA-256 during packaging. Review their respective projects for upstream security advisories.
