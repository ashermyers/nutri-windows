<#
.SYNOPSIS
  Drives the nutri window through UI Automation, for testing changes without a mouse.

.DESCRIPTION
  Finds elements by accessible Name first, then AutomationId. Only targets nutri.exe
  started from THIS repository (never the user's installed copy).

  Actions:
    names                 List control type | name | automation id of everything on screen
    click  <name>         Invoke a button / menu item            (InvokePattern)
    set    <name> <text>  Set a text box / search box value      (ValuePattern)
    select <name>         Select a nav item / list item / combo option (SelectionItemPattern)
    toggle <name>         Toggle a ToggleButton / ToggleSwitch   (TogglePattern)
    expand <name>         Open a ComboBox / Expander             (ExpandCollapsePattern)
    scroll <name> <pct>   Scroll a ScrollViewer vertically to 0-100 percent

.EXAMPLE
  ./tools/ui.ps1 select Trends
  ./tools/ui.ps1 click "Log food"
  ./tools/ui.ps1 set "Search foods, brands or barcodes" "greek yogurt"
#>
param(
    [Parameter(Mandatory)][ValidateSet('names', 'click', 'set', 'select', 'toggle', 'expand', 'scroll')][string]$Action,
    [string]$Name,
    [string]$Value
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$ae = [System.Windows.Automation.AutomationElement]
$scope = [System.Windows.Automation.TreeScope]

$repo = Split-Path $PSScriptRoot -Parent
$proc = Get-Process nutri -ErrorAction SilentlyContinue |
    Where-Object { $_.Path -and $_.Path.StartsWith($repo, 'OrdinalIgnoreCase') } | Select-Object -First 1
if (-not $proc) { throw "No nutri.exe from $repo is running." }

$root = $ae::RootElement.FindFirst($scope::Children,
    (New-Object System.Windows.Automation.PropertyCondition($ae::ProcessIdProperty, $proc.Id)))
if (-not $root) { throw 'nutri has no top-level window yet.' }

function Find-Element([string]$n) {
    foreach ($prop in $ae::NameProperty, $ae::AutomationIdProperty) {
        $el = $root.FindFirst($scope::Descendants, (New-Object System.Windows.Automation.PropertyCondition($prop, $n)))
        if ($el) { return $el }
    }
    throw "Element not found: '$n'. Run './tools/ui.ps1 names' to see what's on screen."
}

function Get-Pattern($el, $pattern) { $el.GetCurrentPattern($pattern::Pattern) }

switch ($Action) {
    'names' {
        $root.FindAll($scope::Descendants, [System.Windows.Automation.Condition]::TrueCondition) |
            ForEach-Object { '{0} | {1} | {2}' -f $_.Current.ControlType.ProgrammaticName.Replace('ControlType.', ''), $_.Current.Name, $_.Current.AutomationId }
    }
    'click'  { (Get-Pattern (Find-Element $Name) ([System.Windows.Automation.InvokePattern])).Invoke(); "clicked $Name" }
    'set'    { (Get-Pattern (Find-Element $Name) ([System.Windows.Automation.ValuePattern])).SetValue($Value); "set $Name" }
    'select' { (Get-Pattern (Find-Element $Name) ([System.Windows.Automation.SelectionItemPattern])).Select(); "selected $Name" }
    'toggle' { (Get-Pattern (Find-Element $Name) ([System.Windows.Automation.TogglePattern])).Toggle(); "toggled $Name" }
    'expand' { (Get-Pattern (Find-Element $Name) ([System.Windows.Automation.ExpandCollapsePattern])).Expand(); "expanded $Name" }
    'scroll' { (Get-Pattern (Find-Element $Name) ([System.Windows.Automation.ScrollPattern])).SetScrollPercent(-1, [double]$Value); "scrolled $Name to $Value%" }
}
