<#
.SYNOPSIS
    Manages Antigravity agent plugin configuration for the gitcg-netcord repository.
.DESCRIPTION
    Optimizes agent context window by keeping 6 core .NET plugins (45 skills) active
    and disabling 12 auxiliary/on-demand plugins so total active skills (plugins + workspace
    + global + built-ins) stay within Antigravity's context budget without silent truncation.
.PARAMETER Apply
    Enables the 6 core plugins (dotnet, dotnet11, dotnet-data, dotnet-test, dotnet-blazor,
    dotnet-aspnetcore) and disables the 12 auxiliary plugins (including dotnet-msbuild and dotnet-diag).
.PARAMETER Restore
    Re-enables all 12 auxiliary plugins when switching to another repository workload.
.PARAMETER EnableMsbuild
    Enables dotnet-msbuild (21 skills) on-demand for binlog or MSBuild build diagnostics.
.PARAMETER DisableMsbuild
    Disables dotnet-msbuild to reclaim context slots.
.PARAMETER EnableDiag
    Enables dotnet-diag (7 skills) on-demand for profiling, dumps, or trace collection.
.PARAMETER DisableDiag
    Disables dotnet-diag to reclaim context slots.
.PARAMETER Status
    Displays plugin status plus workspace and user-global skill counts.
.EXAMPLE
    pwsh scripts/optimize-agent-skills.ps1 -Status
.EXAMPLE
    pwsh scripts/optimize-agent-skills.ps1 -Apply
.EXAMPLE
    pwsh scripts/optimize-agent-skills.ps1 -EnableMsbuild
.EXAMPLE
    pwsh scripts/optimize-agent-skills.ps1 -EnableDiag
.EXAMPLE
    pwsh scripts/optimize-agent-skills.ps1 -Restore
#>

[CmdletBinding(DefaultParameterSetName = 'Status')]
param(
    [Parameter(ParameterSetName = 'Apply', Mandatory = $true)]
    [switch]$Apply,

    [Parameter(ParameterSetName = 'Restore', Mandatory = $true)]
    [switch]$Restore,

    [Parameter(ParameterSetName = 'EnableMsbuild', Mandatory = $true)]
    [switch]$EnableMsbuild,

    [Parameter(ParameterSetName = 'DisableMsbuild', Mandatory = $true)]
    [switch]$DisableMsbuild,

    [Parameter(ParameterSetName = 'EnableDiag', Mandatory = $true)]
    [switch]$EnableDiag,

    [Parameter(ParameterSetName = 'DisableDiag', Mandatory = $true)]
    [switch]$DisableDiag,

    [Parameter(ParameterSetName = 'Status')]
    [switch]$Status
)

$ErrorActionPreference = 'Stop'

# Active Core Profile (6 plugins / 45 skills)
$CorePlugins = @(
    'dotnet',
    'dotnet11',
    'dotnet-data',
    'dotnet-test',
    'dotnet-blazor',
    'dotnet-aspnetcore'
)

# Disabled Auxiliary & On-Demand Plugins (12 plugins)
$AuxiliaryPlugins = @(
    'azure',
    'dotnet-maui',
    'dotnet-winforms',
    'dotnet-template-engine',
    'dotnet-nuget',
    'dotnet-test-migration',
    'dotnet-upgrade',
    'dotnet-advanced',
    'dotnet-ai',
    'dotnet-experimental',
    'dotnet-msbuild',
    'dotnet-diag'
)

function Find-AgyCli {
    $cli = Get-Command 'agy' -ErrorAction SilentlyContinue
    if ($cli) {
        return $cli.Source
    }

    $candidates = @(
        (Join-Path $HOME 'AppData\Local\agy\bin\agy.exe'),
        (Join-Path $HOME '.gemini\bin\agy.exe'),
        (Join-Path $env:LOCALAPPDATA 'Programs\antigravity\bin\agy.exe'),
        (Join-Path $env:ProgramFiles 'Antigravity\bin\agy.exe')
    )

    foreach ($candidate in $candidates) {
        if (Test-Path $candidate) {
            return $candidate
        }
    }

    throw "Antigravity CLI (agy.exe) could not be found. Please ensure it is in PATH or under $HOME\.gemini\bin\agy.exe."
}

function Set-PluginState {
    param(
        [string]$CliPath,
        [string]$PluginName,
        [ValidateSet('enable', 'disable')]
        [string]$Action
    )

    $verb = if ($Action -eq 'enable') { 'Enabling' } else { 'Disabling' }
    Write-Host "${verb} plugin: $PluginName..." -NoNewline
    try {
        $null = & $CliPath plugin $Action $PluginName 2>&1
        Write-Host ' [DONE]' -ForegroundColor Green
    }
    catch {
        Write-Host " [FAILED: $_]" -ForegroundColor Red
    }
}

$AgyPath = Find-AgyCli

if ($EnableMsbuild) {
    Set-PluginState -CliPath $AgyPath -PluginName 'dotnet-msbuild' -Action 'enable'
}
elseif ($DisableMsbuild) {
    Set-PluginState -CliPath $AgyPath -PluginName 'dotnet-msbuild' -Action 'disable'
}
elseif ($EnableDiag) {
    Set-PluginState -CliPath $AgyPath -PluginName 'dotnet-diag' -Action 'enable'
}
elseif ($DisableDiag) {
    Set-PluginState -CliPath $AgyPath -PluginName 'dotnet-diag' -Action 'disable'
}
elseif ($Apply) {
    Write-Host '==> Applying Agent Skill Optimization (Zero-Truncation Profile)...' -ForegroundColor Cyan
    Write-Host "Enabling core profile (6 plugins): $($CorePlugins -join ', ')" -ForegroundColor Green
    foreach ($plugin in $CorePlugins) {
        Set-PluginState -CliPath $AgyPath -PluginName $plugin -Action 'enable'
    }

    Write-Host "`nDisabling auxiliary/on-demand plugins (12 plugins): $($AuxiliaryPlugins -join ', ')" -ForegroundColor Yellow
    foreach ($plugin in $AuxiliaryPlugins) {
        Set-PluginState -CliPath $AgyPath -PluginName $plugin -Action 'disable'
    }
    Write-Host ''
}
elseif ($Restore) {
    Write-Host '==> Restoring all auxiliary plugins...' -ForegroundColor Cyan
    foreach ($plugin in ($CorePlugins + $AuxiliaryPlugins)) {
        Set-PluginState -CliPath $AgyPath -PluginName $plugin -Action 'enable'
    }
    Write-Host ''
}

# Status Dashboard
Write-Host '==> Antigravity Plugin & Skill Status for gitcg-netcord <==' -ForegroundColor Cyan
Write-Host "CLI: $AgyPath`n" -ForegroundColor DarkGray

$rawJson = & $AgyPath plugin list --json
if (-not $rawJson) {
    Write-Warning 'Could not retrieve JSON plugin list from agy CLI.'
    exit 0
}

$plugins = $rawJson | ConvertFrom-Json
$enabledPlugins = $plugins | Where-Object { $_.enabled -ne $false }
$totalPluginSkills = ($enabledPlugins | ForEach-Object { $_.skills.Count } | Measure-Object -Sum).Sum

$repoRoot = Split-Path -Parent $PSScriptRoot
$workspaceSkillDir = Join-Path $repoRoot '.agents\skills'
$workspaceSkillNames = if (Test-Path $workspaceSkillDir) {
    Get-ChildItem $workspaceSkillDir -Directory | Where-Object { Test-Path (Join-Path $_.FullName 'SKILL.md') } | Select-Object -ExpandProperty Name
} else { @() }

$globalSkillDir = Join-Path $HOME '.agents\skills'
$globalSkillNames = if (Test-Path $globalSkillDir) {
    Get-ChildItem $globalSkillDir -Directory | Where-Object {
        (Test-Path (Join-Path $_.FullName 'SKILL.md')) -and ($workspaceSkillNames -notcontains $_.Name)
    } | Select-Object -ExpandProperty Name
} else { @() }

$estimatedBuiltins = 6
$totalNonPluginSkills = $workspaceSkillNames.Count + $globalSkillNames.Count + $estimatedBuiltins
$estimatedTotalSkills = $totalPluginSkills + $totalNonPluginSkills

Write-Host ('{0,-25} {1,-12} {2,-10}' -f 'PLUGIN NAME', 'STATUS', 'SKILLS') -ForegroundColor White
Write-Host ('{0,-25} {1,-12} {2,-10}' -f '-----------', '------', '------') -ForegroundColor DarkGray

foreach ($p in $plugins | Sort-Object name) {
    $statusText = if ($p.enabled -ne $false) { 'ENABLED' } else { 'DISABLED' }
    $color = if ($p.enabled -ne $false) { 'Green' } else { 'DarkGray' }
    $skillCount = if ($p.skills) { $p.skills.Count } else { 0 }

    Write-Host ('{0,-25} ' -f $p.name) -NoNewline
    Write-Host ('{0,-12} ' -f $statusText) -ForegroundColor $color -NoNewline
    Write-Host ('{0,-10}' -f $skillCount)
}

Write-Host "`n--------------------------------------------------" -ForegroundColor DarkGray
Write-Host "Active Global Plugins   : $($enabledPlugins.Count) / $($plugins.Count) ($totalPluginSkills skills)" -ForegroundColor White
Write-Host "Workspace (.agents)     : $($workspaceSkillNames.Count) skills" -ForegroundColor White
Write-Host "User-Global (~/.agents) : $($globalSkillNames.Count) non-shadowed skills" -ForegroundColor White
Write-Host "Antigravity Built-ins   : ~$estimatedBuiltins skills" -ForegroundColor White
Write-Host "Estimated Total Loaded  : ~$estimatedTotalSkills skills" -ForegroundColor White

if ($estimatedTotalSkills -gt 68) {
    Write-Host 'Status: CONTEXT OVERFLOW RISK! (Total active skills likely exceed Antigravity prompt budget)' -ForegroundColor Red
    Write-Host "Recommendation: Run 'pwsh scripts/optimize-agent-skills.ps1 -Apply' to apply the clean profile." -ForegroundColor Yellow
} else {
    Write-Host 'Status: HEALTHY! Active skills fit within the Antigravity skill budget without truncation.' -ForegroundColor Green
}
