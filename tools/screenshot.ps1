<#
.SYNOPSIS
  Saves a PNG of the nutri window that was started from THIS repo's build output.

.DESCRIPTION
  Uses PrintWindow, so the window doesn't need to be in front or on screen.
  Only matches nutri.exe processes whose path is inside this repository (bin\ or publish\),
  so it never captures the user's installed copy (%LOCALAPPDATA%\nutri-windows).

.EXAMPLE
  ./tools/screenshot.ps1 -Out $env:TEMP\today.png
#>
param([Parameter(Mandatory)][string]$Out)

$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
$pids = @(Get-Process nutri -ErrorAction SilentlyContinue | Where-Object { $_.Path -and $_.Path.StartsWith($repo, 'OrdinalIgnoreCase') }).Id
if (-not $pids) { throw "No nutri.exe from $repo is running. Start bin\...\nutri.exe first." }

Add-Type -AssemblyName System.Drawing
if (-not ('NutriShot' -as [type])) {
    Add-Type @'
using System; using System.Runtime.InteropServices;
public static class NutriShot {
  public delegate bool EnumProc(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc p, IntPtr l);
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr hdc, uint f);
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  public struct RECT { public int L, T, R, B; }
}
'@
}
[void][NutriShot]::SetProcessDPIAware()

$script:hwnd = [IntPtr]::Zero
[NutriShot]::EnumWindows({
    param($h, $l)
    $p = 0; [void][NutriShot]::GetWindowThreadProcessId($h, [ref]$p)
    if ($pids -contains $p -and [NutriShot]::IsWindowVisible($h)) {
        $r = New-Object NutriShot+RECT; [void][NutriShot]::GetWindowRect($h, [ref]$r)
        if (($r.R - $r.L) -gt 300) { $script:hwnd = $h }
    }
    $true
}, [IntPtr]::Zero) | Out-Null
if ($script:hwnd -eq [IntPtr]::Zero) { throw 'nutri is running but has no visible main window.' }

$r = New-Object NutriShot+RECT; [void][NutriShot]::GetWindowRect($script:hwnd, [ref]$r)
$bmp = New-Object System.Drawing.Bitmap ($r.R - $r.L), ($r.B - $r.T)
$g = [System.Drawing.Graphics]::FromImage($bmp); $hdc = $g.GetHdc()
[void][NutriShot]::PrintWindow($script:hwnd, $hdc, 2)   # PW_RENDERFULLCONTENT: includes XAML/DirectComposition content
$g.ReleaseHdc($hdc); $g.Dispose()
$bmp.Save($Out, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
"saved $Out ($($r.R - $r.L)x$($r.B - $r.T))"
