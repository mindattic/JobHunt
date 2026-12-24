#Requires -Version 5.1
<#
.SYNOPSIS
    This repo's run menu: 1) Run  2) Redeploy  3) Exit  (the MindAttic standard, MAT-T279).

.DESCRIPTION
    Copied from MindAttic.Agency\shared\templates\run.ps1 (Write-RunPs1 in deploy-lib.ps1). run.bat beside it
    (Write-RunBat) opens the same menu on a double-click. Everything else lives in deploy-lib.ps1's Invoke-AppRun:
      Redeploy     build the WPF app (JobHunt.App.exe) and the Electron app (JobHunt.Electron.exe with its UiHost in
                   resources\backend) in Release and deploy both to <Release folder>\JobHunt (what /release does)
      Run          (-RunRelease) the deployed WPF JobHunt.App.exe, the default until the Electron app's parity check (JH-T142)
      -RunDebug    not on the menu: npm run dev in src\JobHunt.Electron (the Electron app from source); extra
                   arguments pass through. Debug is never deployed.
    Picks combine: 21 is Redeploy, then Run.

    Finding deploy-lib.ps1, first match wins:
      1. $env:MINDATTIC_DEPLOY_LIB, the full path of a deploy-lib.ps1 (a dev copy, or a workspace elsewhere)
      2. walking up from this folder, at each ancestor <dir>:
           <dir>\MindAttic.Agency\shared\deploy-lib.ps1           (the canonical copy, current with main)
           <dir>\mindattic-agent-standard\shared\deploy-lib.ps1   (the workspace-root mirror; lags until
                                                                    sync-workspace-copy.ps1 runs)
      3. the same two under D:\Projects\MindAttic (repos in another workspace root, e.g. D:\Projects\GunGreenEyes)

    .agent\publish.json makes this an electron plan with the WPF app beside it; the override block below names the
    WPF app as the one Run and the shortcut open.

.EXAMPLE
    .\run.ps1                    the menu
    .\run.ps1 -Redeploy -RunDebug --level 3     (a pass-through spelled like a common parameter, e.g. --verbose,
                                                 is taken by PowerShell itself; put it in DebugArgs instead)
    .\run.ps1 -RunRelease                       Run: the installed copy, no build
    .\run.ps1 -Redeploy -RunRelease             Deploy & Run
    .\run.ps1 -Redeploy -DryRun  print what would be built and launched, do nothing
#>
param(
    [switch]$Redeploy,
    [switch]$RunDebug,
    [switch]$RunRelease,
    [switch]$DryRun,
    [Parameter(ValueFromRemainingArguments = $true)][string[]]$AppArgs = @()
)
$ErrorActionPreference = 'Stop'

# The override block: every key is optional; delete what you don't need. See deploy-lib.ps1's header for each key.
$Override = @{
    Exe       = 'JobHunt.App.exe'
    # MindAttic Vault settings (LAMP step 7, JH-T23): import today's preferences once and refresh
    # settings.manifest.json, so Vault shows this build's settings before JobHunt next starts.
    PostBuild = {
        param($Config, $Out)
        if ($Config -ne 'Release') { return }
        $p = Start-Process -FilePath (Join-Path $Out 'JobHunt.App.exe') -ArgumentList '--write-settings-manifest' -WorkingDirectory $Out -Wait -PassThru
        if ($p.ExitCode -ne 0) { Write-Host "  (--write-settings-manifest exited $($p.ExitCode); JobHunt writes it on its next start)" -ForegroundColor DarkYellow }
    }
}

function Find-DeployLib {
    if ($env:MINDATTIC_DEPLOY_LIB -and (Test-Path -LiteralPath $env:MINDATTIC_DEPLOY_LIB)) { return $env:MINDATTIC_DEPLOY_LIB }
    $roots = @()
    $d = $PSScriptRoot
    while ($d) { $roots += $d; $d = Split-Path -Parent $d }
    $roots += 'D:\Projects\MindAttic'
    foreach ($r in $roots) {
        foreach ($rel in 'MindAttic.Agency\shared\deploy-lib.ps1', 'mindattic-agent-standard\shared\deploy-lib.ps1') {
            $p = Join-Path $r $rel
            if (Test-Path -LiteralPath $p) { return $p }
        }
    }
    throw 'deploy-lib.ps1 not found: clone MindAttic.Agency beside this repo, or set MINDATTIC_DEPLOY_LIB to its path.'
}

. (Find-DeployLib)
Invoke-AppRun -Repo $PSScriptRoot -Redeploy:$Redeploy -RunDebug:$RunDebug -RunRelease:$RunRelease -DryRun:$DryRun `
    -AppArgs $AppArgs -Override $Override
