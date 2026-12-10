# AGENTS.md: working on nutri for Windows

Instructions for AI coding agents (Claude Code, Codex, Copilot, Cursor…) and for humans who
want the short version. Read all of it before changing anything; the **Rules** and **Gotchas**
sections exist because each item has already broken something once.

## What this is

A native Windows 11 client for **nutri** (https://nutri.run), a private nutrition tracker.
WinUI 3 / Windows App SDK 2.7, .NET 10, C#. It is **unpackaged** (no MSIX) and is installed and
auto-updated by **Velopack** from this repo's **GitHub Releases**. Real people run the installed
app; a bad release reaches them automatically within hours.

The server is a separate, **private** repo (`ashermyers/nutri`, a Next.js + MongoDB app). In a
local dev checkout it may sit inside this folder as `nutri-web/` (git-ignored, its own git repo).
Never commit it here and never copy its code into this public repo.

## Rules

1. **Never run `./release.ps1 -Publish`, create tags, or edit/delete GitHub Releases unless the
   user explicitly asks for a release in this conversation.** Publishing ships to every installed
   copy. Plain `./release.ps1` (no `-Publish`) is safe: it only builds and packs locally.
2. **Never delete or replace an existing release.** Installed clients compute deltas against the
   releases feed; to fix a bad release, ship a *higher* version.
3. **Every release needs a new, higher `<Version>` in `nutri.csproj`** (SemVer). Velopack refuses
   a version that is equal to or lower than any published one.
4. **Don't touch the user's installed copy** (`%LOCALAPPDATA%\nutri-windows`), its shortcuts, or
   its Credential Manager entries. Test with a build from `bin\` or `publish\`. The helper scripts
   in `tools/` refuse to drive any `nutri.exe` outside this repo.
5. **No secrets in the repo.** It's public. No tokens (`ntk_…`, `ghp_…`), passwords, `.env`
   files, or real user data (emails, food logs) in code, tests, screenshots or commit messages.
6. **Server API changes are two-repo changes.** The app may only call routes that are already
   deployed on nutri.run. Deploy server changes first, keep them backward compatible (old app
   versions stay installed for a while), then release the app.
7. **Unknown is never zero.** A nutrient the food database doesn't list is `null`, not `0`.
   Totals carry `complete`; show partial totals as `≥ 123` (`Format.Total`) and unknown as `?`.
   Never sum `null` as 0, never fill in missing nutrients, never hide the "incomplete" notices.
8. Commit only when asked, with a clear message. Don't push to `main` or force-push without being
   asked. Leave `nutri-web/` alone unless the task is about the server.

## Layout

| Path | What |
| --- | --- |
| `Program.cs` | Custom `Main`. `VelopackApp.Build().Run()` **must stay the first line** (install/update hooks exit the process there). |
| `App.xaml(.cs)` | Theme brushes (Light/Dark/HighContrast), shared styles, crash logging to `%LOCALAPPDATA%\nutri\crash.log`. |
| `MainWindow.xaml(.cs)` | Title bar (search box, account menu), Mica/Acrylic backdrop, theme switching, update prompt, error bar. Swaps between sign-in and shell. |
| `Views/ShellPage` | NavigationView (Today, Trends, Goals, Settings) and app-wide keyboard shortcuts. |
| `Views/TodayPage` | Dashboard: calorie ring, macros, week strip, meals, "log again". `TodayViewModels.cs` holds its view models. |
| `Views/AddFoodDialog`, `QuickAddDialog`, `EditEntryDialog` | Logging flows. |
| `Views/TrendsPage`, `GoalsPage`, `SettingsPage`, `SignInPage` | The rest of the UI. |
| `Services/NutriApi.cs` | Typed HTTP client. All requests go through `SendAsync<T>`. |
| `Services/Session.cs` | Server URL, device token (Credential Manager), local prefs (`%LOCALAPPDATA%\nutri\settings.json`). |
| `Services/Updater.cs` | Velopack update check → background download → "Restart now". |
| `Services/Format.cs` | Number/date formatting, meal and nutrient tables, client-side portion estimate. |
| `Services/ThemeRes.cs` | Theme-correct brush lookup from code. |
| `Models/Dtos.cs` | API DTOs and the `NutriJson` source-generated JSON context. |
| `Controls/` | `RingGauge`, `BarChart` (Canvas-drawn), `UniformRow`/`WrapRow` panels. |
| `tools/ui.ps1`, `tools/screenshot.ps1` | UI Automation driver and window capture for verifying changes. |
| `release.ps1` | Build, pack (Velopack) and optionally publish a GitHub release. |

## Build and run

```powershell
dotnet build nutri.csproj -p:Platform=x64          # Debug build, should report 0 errors
& .\bin\x64\Debug\net10.0-windows10.0.26100.0\win-x64\nutri.exe
```

- Always pass `-p:Platform=x64` (or `ARM64`). There is no AnyCPU or x86 build.
- If the build fails with `WMC9999` or errors in `*.g.cs` mentioning controls that no longer
  exist, the generated XAML code is stale: delete `obj\` and `bin\` and rebuild. A real C# error
  elsewhere can also surface as `WMC9999`, so read the first `error CS` line too.
- `dotnet run` is not supported (the project is unpackaged with a custom `Main`); run the exe.
- The app is self-contained (the Windows App SDK runtime ships in the output), so no runtime
  installer is needed on the machine.

### Pointing at a local server

The app always talks to `https://nutri.run/` unless the `NUTRI_SERVER` environment variable is
set (only `https://` or loopback `http://` is accepted). The Visual Studio launch profile
**nutri (local server)** sets it to `http://localhost:3000`.

```powershell
$env:NUTRI_SERVER = "http://localhost:3000"; & .\bin\x64\Debug\net10.0-windows10.0.26100.0\win-x64\nutri.exe
```

A saved sign-in only restores for the same server, so switching servers means signing in again.

To run the server locally (from `nutri-web/`): it needs Bun, MongoDB and a filled-in `.env`
(see that repo's README). Turbopack can't load the MongoDB driver under Bun on machines without
Node, so use `bun --bun x next dev --webpack`. For throwaway testing, prefer environment variable
overrides in the shell (`MONGODB_DB=nutri_dev_test`, a random `BETTER_AUTH_SECRET`,
`USDA_API_KEY=DEMO_KEY`) over editing the user's `.env`, and use a test account
(`*@example.test`), never the user's real one.

## Verifying a change

Building isn't verification. For any UI change, run the app and look at it:

```powershell
./tools/ui.ps1 names                                   # what's on screen (names / automation ids)
./tools/ui.ps1 select Trends                           # navigate
./tools/ui.ps1 click "Log food"                        # open the dialog
./tools/ui.ps1 set "Search foods, brands or barcodes" "yogurt"
./tools/screenshot.ps1 -Out $env:TEMP\after.png        # then view the PNG
```

Check, as relevant:
- **Both themes.** Settings → App theme → Light, then Dark. Most theme bugs only show in the
  non-system theme (see Gotchas).
- **Narrow and wide windows.** Pages have `AdaptiveTrigger` states; resize below ~900 px wide.
- **Incomplete data.** A food with missing nutrients must show `≥`/`?`, never `0`.
- **Crash log.** `%LOCALAPPDATA%\nutri\crash.log` should have no new entries. The app also logs
  XAML binding and resource failures there.
- **The Release build** for packaging, startup or asset changes: `./release.ps1` (no `-Publish`),
  then run `publish\win-x64\nutri.exe`. Debug and Release differ in what gets copied.

Signing in needs a server and an account. Use a local server with a test account. Don't ask
for, or type, the user's real nutri.run password.

## Releasing (only when asked)

1. Bump `<Version>` in `nutri.csproj` (patch for fixes, minor for features).
2. Commit and push the change.
3. `./release.ps1 -Publish -Notes path\to\notes.md`. This needs `gh` signed in as the repo owner
   (`gh auth status`) and the `vpk` tool (installed automatically). It:
   - publishes a self-contained x64 build to `publish\win-x64`, failing if `nutri.pri` or the
     assets are missing;
   - downloads the previous release so Velopack can build a small delta package;
   - packs `Releases\` (Setup.exe, Portable.zip, full + delta `.nupkg`, `releases.win.json`);
   - creates the GitHub release `v<version>` and uploads everything.
4. Verify: `gh release view v<version> --repo ashermyers/nutri-windows` lists the assets. An
   installed copy picks it up on next launch (or within 4 hours), shows **Update ready**, and
   installs on restart. GitHub caches the releases API for about 60 s, so an immediate check may
   still see the old version.

Install layout on a user's machine: `%LOCALAPPDATA%\nutri-windows\current\` (app),
`Update.exe`, `packages\`. Velopack logs to `%LOCALAPPDATA%\velopack\velopack_nutri-windows.log`.
User data lives separately in `%LOCALAPPDATA%\nutri\` and survives uninstall and update. Keep it
that way: don't rename the pack id (`nutri-windows`) to `nutri`.

## Server contract

Base URL: `Session.Server` (default `https://nutri.run/`). Auth: `Authorization: Bearer ntk_…`
(a personal access token with `read` + `write` scopes). Every request sends
`X-Timezone: <IANA zone>`. Errors come back as `{"error":{"code","message","details"}}` and become
`NutriApiException(Status, Code, Message)`. Network failures use code `network`, and a 401 signs
the user out.

Desktop-specific routes (in the server repo under `src/app/api/desktop/`):

| Route | Purpose |
| --- | --- |
| `POST /api/desktop/session` `{email,password,deviceName}` | → `{token, tokenId, expiresAt, user}` (180-day token) |
| `DELETE /api/desktop/session` | Revokes the bearer token (sign-out) |
| `GET /api/desktop/me` | `{user, settings, today, scopes}` |
| `GET /api/desktop/overview?date=YYYY-MM-DD` | `{date, today, daily, week, frequentFoods}` for the dashboard |

Everything else uses the general REST API: `/api/foods/search`, `/api/foods/{ref}`,
`/api/entries` (POST with an idempotency key, PATCH, DELETE, `/restore`, `/duplicate`),
`/api/nutrition/trends`, `/api/nutrition/summary`, `/api/goals`, `/api/settings`. When adding a
call, read the route's Zod schema in the server repo. Don't guess field names.

## Code conventions

- **JSON is source-generated.** Every DTO you serialize or deserialize must be listed as
  `[JsonSerializable(typeof(...))]` on `NutriJson` in `Models/Dtos.cs`, and calls pass
  `NutriJson.Default.<Type>`. Reflection-based `JsonSerializer` calls are not allowed. Names are
  camelCase on the wire, and nulls are omitted when writing.
- **Nutrients** are `Dictionary<string, NutrientValue?>` keyed by server keys (`energy`,
  `protein`, `carbohydrate`, `fat`, `fiber`, `sugars`, `addedSugars`, `sodium`, `saturatedFat`…).
  Use the `Get(...)` extensions and `Format.Info(key)` for labels and units.
- **Brushes set from code** must come from `ThemeRes.Brush(this, "Key")`, never
  `Application.Current.Resources["Key"]`, and pages that do this re-render on
  `ActualThemeChanged`. In XAML use `{ThemeResource ...}` for anything theme-dependent.
- **Pages** are `ScrollViewer` → `Grid` → `StackPanel MaxWidth=… Padding=…`. Keep the `Grid`:
  without it the StackPanel is measured at its content width and the page drifts right.
- **Accessibility.** Icon-only or icon+text buttons get `AutomationProperties.Name`. List item
  view models override `ToString()` with a readable name (screen readers and `tools/ui.ps1`
  depend on it). Keep keyboard accelerators working (Ctrl+K search, Ctrl+N log food,
  Ctrl+Shift+N quick add, Ctrl+←/→ change day, Ctrl+T today, F5 refresh, Ctrl+1/2/3 pages).
- **Async UI.** `async void` only for event handlers. Catch `NutriApiException` and show its
  message in an `InfoBar`; don't let exceptions escape (the global handler logs them and shows
  the error bar, but that's a last resort). Marshal back to the UI thread with
  `DispatcherQueue.TryEnqueue`.
- **Writes** that create entries send an idempotency key and regenerate it after a server
  rejection, so retries never double-log.
- **Style.** Fluent / Windows 11 look: built-in text styles (`TitleLargeTextBlockStyle`,
  `BodyStrongTextBlockStyle`…), the card styles in `App.xaml`, Segoe Fluent Icons glyphs,
  `ContentDialog` for modal flows, `InfoBar` for status. No hard-coded colors outside the theme
  dictionaries.
- Nullable reference types are on; keep the build free of new warnings.

## Gotchas

- **`Application.Current.Resources[key]` returns the *system* theme's value**, not the theme
  the user picked in Settings. That caused white-on-white text in Light mode. Use `ThemeRes`.
- **Unpackaged publish drops files.** `dotnet publish` doesn't copy the app's `nutri.pri`
  (compiled XAML, which leads to `XamlParseException` at startup) or `Content` items without
  `CopyToPublishDirectory` (the logo goes missing). `nutri.csproj` handles both, and
  `release.ps1` checks for them. Any new asset needs
  `CopyToOutputDirectory`/`CopyToPublishDirectory="PreserveNewest"` and an entry in that check.
- **`Main` is custom** (`DISABLE_XAML_GENERATED_MAIN`). Don't remove the define or move code
  above `VelopackApp.Build().Run()`.
- **PowerShell variable names are case-insensitive**: `$publish` and `[switch]$Publish` are the
  same variable.
- **`DispatcherQueueTimer`**: changing `Interval` inside `Tick` fires an extra tick. Use a
  one-shot timer plus a repeating one, and keep a field reference so it isn't collected.
- **GitHub caches the releases API for about 60 s** for unauthenticated clients, which is what
  the updater is.
- **Velopack install dir** is `%LOCALAPPDATA%\<packId>`, and uninstall deletes it. That's why
  the pack id is `nutri-windows` and user data stays in `%LOCALAPPDATA%\nutri`.
- **Credential Manager from scripts**: PowerShell 7 can't load the WinRT `PasswordVault` type.
  Use `powershell.exe` (5.1) if you ever must inspect it, and only for test entries.
- **ContentDialog size**: the default max width is 548 px. Dialogs that need more override
  `ContentDialogMaxWidth`/`MaxHeight` in their own `ContentDialog.Resources`, not app-wide.
- The machine may have Developer Mode on, but nothing here needs it; don't add MSIX packaging
  back without a plan for signing and updates.

## Definition of done

- `dotnet build nutri.csproj -p:Platform=x64` → 0 errors, no new warnings.
- The change was seen working in the running app (screenshot checked), in Light and Dark,
  with no new crash-log entries.
- README / this file updated if behavior, commands, routes or conventions changed.
- Nothing published, tagged or pushed unless the user asked.
