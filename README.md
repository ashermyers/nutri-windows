# nutri for Windows

A native Windows 11 client for [nutri](https://nutri.run): log food, see your day at a glance,
and track trends and goals, with Mica, Fluent controls, keyboard shortcuts, and light, dark and
high-contrast themes.

Built with WinUI 3 (Windows App SDK) on .NET 10. Installed and kept up to date by
[Velopack](https://velopack.io) from this repository's GitHub Releases.

## Install

Download `nutri-windows-win-Setup.exe` from the
[latest release](https://github.com/ashermyers/nutri-windows/releases/latest) and run it.
It installs per-user to `%LOCALAPPDATA%\nutri-windows` (no admin prompt) and adds Start menu and
desktop shortcuts. Uninstall from **Settings → Apps → Installed apps**.

The app checks for updates shortly after launch and every few hours, downloads them in the
background, and offers **Restart now**. An update that isn't applied right away installs the
next time nutri starts. You can also check from **Settings → About → Updates**.

## Signing in

The app talks to `https://nutri.run`. Signing in exchanges your email and password for a
revocable device token (`POST /api/desktop/session`), stored in Windows Credential Manager.
It appears on the web under **Settings → Personal access tokens**, and signing out revokes it.

The app uses these server routes, plus the regular nutri REST API with the bearer token:

| Route | Purpose |
| --- | --- |
| `POST /api/desktop/session` | Email + password → device token |
| `DELETE /api/desktop/session` | Revoke the current device token |
| `GET /api/desktop/me` | User, settings and "today" in the user's time zone |
| `GET /api/desktop/overview?date=` | Day totals, last 7 days and frequent foods for the dashboard |

## Develop

Requirements: Windows 11, the .NET 10 SDK, and Visual Studio 2022+ with the WinUI workload
(or just the SDK for command-line builds).

```powershell
dotnet build nutri.csproj -p:Platform=x64
```

To run against a local nutri server, set `NUTRI_SERVER` (only `https://` or a loopback
`http://` address is accepted). The **nutri (local server)** launch profile does this:

```powershell
$env:NUTRI_SERVER = "http://localhost:3000"
```

Local preferences live in `%LOCALAPPDATA%\nutri\settings.json`; crashes are logged to
`%LOCALAPPDATA%\nutri\crash.log`.

## Release

1. Bump `<Version>` in `nutri.csproj`.
2. Run `./release.ps1 -Publish` (requires `gh auth login`).

The script publishes a self-contained build, packs it with `vpk` (installing the tool if
needed), builds a delta from the previous release, and uploads everything to a GitHub release
tagged `v<version>`. Installed copies pick it up automatically.

## Layout

| Path | What |
| --- | --- |
| `Program.cs` | Entry point; runs Velopack's install/update hooks before WinUI starts |
| `Services/NutriApi.cs` | Typed HTTP client (source-generated JSON) |
| `Services/Session.cs` | Server, saved token and local preferences |
| `Services/Updater.cs` | Update checks, background download, restart-to-update |
| `Views/` | Sign-in, shell, Today, Trends, Goals, Settings, and the log/edit dialogs |
| `Controls/` | Calorie ring, bar chart and small layout panels |
