<#
.SYNOPSIS
  Builds nutri for Windows and packages it with Velopack (installer + update packages).

.DESCRIPTION
  1. Publishes a self-contained Release build (x64).
  2. Downloads the latest published release so Velopack can build a small delta update.
  3. Packs Releases\ (nutri-windows-win-Setup.exe, full/delta .nupkg, releases.win.json).
  4. With -Publish, uploads everything to a GitHub release (tag v<version>), which is
     where installed copies look for updates.

  Bump <Version> in nutri.csproj before each release.

.EXAMPLE
  ./release.ps1            # build + pack locally
  ./release.ps1 -Publish   # build + pack + publish a GitHub release (needs `gh auth login`)
#>
param(
    [switch]$Publish,
    [string]$Notes
)

$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

$repoUrl  = 'https://github.com/ashermyers/nutri-windows'
$packId   = 'nutri-windows'   # install folder: %LOCALAPPDATA%\nutri-windows
$rid      = 'win-x64'
$version  = ([xml](Get-Content nutri.csproj)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
$appDir  = Join-Path $PSScriptRoot "publish\$rid"
$releases = Join-Path $PSScriptRoot 'Releases'

if (-not $version) { throw 'No <Version> found in nutri.csproj.' }
if (-not (Get-Command vpk -ErrorAction SilentlyContinue)) { dotnet tool install -g vpk }
Write-Host "nutri $version ($rid)" -ForegroundColor Cyan

# 1. Build
if (Test-Path $appDir) { Remove-Item $appDir -Recurse -Force }
dotnet publish nutri.csproj -c Release -p:Platform=x64 -r $rid -o $appDir -nologo
if ($LASTEXITCODE) { throw 'dotnet publish failed.' }
foreach ($required in 'nutri.pri', 'Assets\AppIcon.ico', 'Assets\nutri-logo.png') {
    if (-not (Test-Path (Join-Path $appDir $required))) { throw "$required missing from publish output." }
}

# 2. Previous release, for delta updates (fine to skip on the first release).
#    Start clean so a leftover local pack of this version can't block packing.
if (Test-Path $releases) { Remove-Item $releases -Recurse -Force }
if ($Publish) {
    $token = (gh auth token).Trim()
    vpk download github --repoUrl $repoUrl --token $token -o $releases
}

# 3. Pack
$packArgs = @(
    'pack', '--packId', $packId, '--packVersion', $version, '--packDir', $appDir,
    '--mainExe', 'nutri.exe', '--packTitle', 'nutri', '--packAuthors', 'nutri',
    '--icon', 'Assets\AppIcon.ico', '--shortcuts', 'StartMenuRoot,Desktop', '-o', $releases
)
if ($Notes) { $packArgs += @('--releaseNotes', $Notes) }
vpk @packArgs
if ($LASTEXITCODE) { throw 'vpk pack failed.' }

# 4. Publish
if ($Publish) {
    vpk upload github --repoUrl $repoUrl --token $token -o $releases `
        --publish --releaseName "nutri $version" --tag "v$version"
    if ($LASTEXITCODE) { throw 'vpk upload failed.' }
    Write-Host "Published $repoUrl/releases/tag/v$version" -ForegroundColor Green
}
else {
    Write-Host "Packed to $releases (not published)" -ForegroundColor Green
}
