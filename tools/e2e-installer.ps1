# End-to-end test of KombosSetup-<version>.exe on a CLEAN, DISPOSABLE Windows machine (a GitHub-hosted runner). It installs, upgrades, starts and uninstalls
# for real, so it REFUSES to run anywhere else (it would change the registry and Program Files of the machine it runs on).
#
#   -Scenario fresh          new setup on a clean machine
#   -Scenario from-per-user  verifies elevated setup refuses a running legacy per-user release, then tests the documented separate uninstall/reinstall with preserved data and explicit startup selection
#   -Scenario from-latest    the newest published release, then the new setup (an update)
#
# Results: <Out>\report.md (also the job summary), the Inno logs, a screenshot. Exit code 1 on any failed check.
param(
    [Parameter(Mandatory)][ValidateSet('fresh', 'from-per-user', 'from-latest')][string]$Scenario,
    [Parameter(Mandatory)][string]$NewSetup,
    [string]$Repository = 'gs-applabs/Kombos',
    [string]$PerUserTag = 'v4.9.1',
    [string]$Out = (Join-Path ([IO.Path]::GetTempPath()) 'kombos-e2e'),
    [string]$ExpectedExeSha256 = '',
    [string]$ExpectedIntroVideoSha256 = '',
    [string]$ExpectedIntroPosterSha256 = '',
    [switch]$AllowSameVersionRepair,
    [switch]$LateStartup,
    [switch]$VerifyRepair,
    [switch]$VerifyIntroPlayback,
    [switch]$IAmADisposableMachine
)
$ErrorActionPreference = 'Stop'
if ($env:GITHUB_ACTIONS -ne 'true' -and -not $IAmADisposableMachine) {
    throw 'This script installs and uninstalls the program for real. Run it only on a GitHub-hosted runner or a disposable VM (-IAmADisposableMachine). Never on a PC that is in use.'
}
if ($ExpectedExeSha256 -and $ExpectedExeSha256 -notmatch '^[a-fA-F0-9]{64}$') { throw 'Invalid expected executable hash' }
if ([bool]$ExpectedIntroVideoSha256 -ne [bool]$ExpectedIntroPosterSha256) { throw 'Both intro asset digests are required together' }
foreach ($digest in @($ExpectedIntroVideoSha256,$ExpectedIntroPosterSha256)) {
    if ($digest -and $digest -notmatch '^[a-fA-F0-9]{64}$') { throw 'Invalid expected intro asset digest' }
}
if ($ExpectedIntroVideoSha256 -and -not $ExpectedExeSha256) { throw 'Intro verification requires exact executable digest' }
if ($VerifyIntroPlayback -and (!$ExpectedIntroVideoSha256 -or $Scenario -ne 'fresh')) { throw 'Intro playback requires exact installed media and fresh disposable setup' }
if ($LateStartup -and $Scenario -ne 'fresh') { throw 'Late startup requires a fresh install' }
if ($VerifyRepair -and ($Scenario -ne 'fresh' -or -not $ExpectedExeSha256)) { throw 'Repair fixture requires a fresh exact candidate on a disposable machine' }
if ($AllowSameVersionRepair -and -not $ExpectedExeSha256) { throw 'Repair requires exact candidate executable SHA-256' }
New-Item -ItemType Directory -Force $Out | Out-Null
$AppId = '{B3D8F2A1-6C4E-4A9F-9D2B-1E7F5C8A3B60}_is1'
$UninstallKey = "Software\Microsoft\Windows\CurrentVersion\Uninstall\$AppId"
$RunKey = 'Software\Microsoft\Windows\CurrentVersion\Run'
$MachineDir = Join-Path $env:ProgramFiles 'Kombos'
$UserDir = Join-Path $env:LOCALAPPDATA 'Programs\Kombos'
$SettingsDir = Join-Path $env:APPDATA 'Kombos'
# the Start menu group is called by the Greek name (Kombos, written with Greek letters); built from code points so that no script encoding can break it
$GreekName = -join ([char[]](0x039A, 0x03CC, 0x03BC, 0x03B2, 0x03BF, 0x03C2))
$report = New-Object System.Collections.Generic.List[string]
$failures = 0

function Check([bool]$ok, [string]$what) {
    $mark = if ($ok) { 'PASS' } else { 'FAIL' }
    if (-not $ok) { $script:failures++ }
    $script:report.Add("- **$mark** $what")
    Write-Host "$mark  $what"
}
function Note([string]$text) { $script:report.Add("- _NOT VERIFIED_ $text"); Write-Host "NOT VERIFIED  $text" }
function Run-Setup([string]$exe, [string[]]$arguments, [string]$logName) {
    $log = Join-Path $Out $logName
    $p = Start-Process -FilePath $exe -ArgumentList ($arguments + "/LOG=`"$log`"") -PassThru
    # a setup or uninstaller that hangs must fail the step, never hang the job
    if (-not $p.WaitForExit(300000)) {
        try { $p.Kill() } catch { }
        Write-Host "::error::$logName did not finish in 5 minutes"
        return -1
    }
    return $p.ExitCode
}
function Reg-Value([string]$hive, [string]$path, [string]$name) {
    try { (Get-ItemProperty -Path "${hive}:\$path" -Name $name -ErrorAction Stop).$name } catch { $null }
}
function Reg-Key([string]$hive, [string]$path) { Test-Path "${hive}:\$path" }
function Programs-Copies { @($MachineDir, $UserDir) | Where-Object { Test-Path $_ } | ForEach-Object { Get-ChildItem $_ -Filter 'Kombos.exe' -Recurse -ErrorAction SilentlyContinue } }
function Screenshot([string]$name) {
    try {
        Add-Type -AssemblyName System.Windows.Forms, System.Drawing
        $b = [Windows.Forms.SystemInformation]::VirtualScreen
        $bmp = New-Object Drawing.Bitmap $b.Width, $b.Height
        [Drawing.Graphics]::FromImage($bmp).CopyFromScreen($b.Left, $b.Top, 0, 0, $bmp.Size)
        $bmp.Save((Join-Path $Out $name)); $bmp.Dispose()
    } catch { Write-Host "screenshot not possible: $($_.Exception.Message)" }
}
function Expected-Version {
    $v = (Get-Item $NewSetup).VersionInfo.ProductVersion
    if ($v) { return $v.Split('+')[0].Trim() }
    return $null
}

$report.Add("# Installer end-to-end: $Scenario on $([Environment]::OSVersion.VersionString), $([Environment]::ProcessorCount) logical processors")
$report.Add('')

# ---- 1. the old version ----------------------------------------------------------------------------------------------------------------
$oldIsPerUser = $false
if ($Scenario -ne 'fresh') {
    $tag = if ($Scenario -eq 'from-per-user') { $PerUserTag } else { (& gh release view --repo $Repository --json tagName --jq .tagName) }
    $oldDir = Join-Path $Out 'old'
    New-Item -ItemType Directory -Force $oldDir | Out-Null
    & gh release download $tag --repo $Repository --pattern 'KombosSetup-*.exe*' --dir $oldDir --clobber 2>&1 | Out-Host
    $oldSetups = @(Get-ChildItem $oldDir -Filter 'KombosSetup-*.exe' -ErrorAction SilentlyContinue)
    if ($oldSetups.Count -ne 1) { throw "Missing or ambiguous baseline setup: $tag" }
    $oldSetup = $oldSetups[0]
    $sumFile = "$($oldSetup.FullName).sha256"
    # v4.9.1 predates checksum sidecars. Pin the exact published GitHub asset digest
    # (asset 680771071); never infer trust from the downloaded file itself.
    $legacyDigest = ''
    if ($Repository -eq 'gs-applabs/Kombos' -and $tag -eq 'v4.9.1' -and $oldSetup.Name -eq 'KombosSetup-4.9.1.exe') {
        $legacyDigest = 'cda9b3aad8b37c44805d4821dc9c3ae892ab7653c876e7b56bb2f0613a009f7f'
    }
    if (Test-Path -LiteralPath $sumFile) {
        $expected = ((Get-Content $sumFile -Raw).Trim() -split '\s+')[0]
        if ($legacyDigest -and $expected -ne $legacyDigest) { throw 'Legacy baseline sidecar differs from pinned release digest' }
    } elseif ($legacyDigest) {
        $expected = $legacyDigest
    } else { throw "Missing baseline SHA-256: $tag" }
    if ($expected -notmatch '^[a-fA-F0-9]{64}$' -or (Get-FileHash $oldSetup.FullName -Algorithm SHA256).Hash -ne $expected) { throw "Baseline SHA-256 mismatch: $tag" }
    Check $true "the downloaded $tag setup matches its published SHA-256"
    # the user's own settings must survive every upgrade
    New-Item -ItemType Directory -Force $SettingsDir | Out-Null
    Set-Content (Join-Path $SettingsDir 'settings.json') '{"Language":"DE","ThemeMode":"Dark","OnboardingSeen":true}' -Encoding utf8

    $arguments = @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART')
    if ($Scenario -eq 'from-per-user') { $arguments += '/TASKS="startupicon"' }
    $code = Run-Setup $oldSetup.FullName $arguments 'old-setup.log'
    Check ($code -eq 0) "the old setup ($tag) installed (exit code $code)"
    $oldIsPerUser = Test-Path (Join-Path $UserDir 'Kombos.exe')
    Check ((Programs-Copies).Count -ge 1) "the old version is installed ($(if ($oldIsPerUser) { 'per user' } else { 'machine-wide' }))"
    if ($Scenario -eq 'from-per-user') {
        Check $oldIsPerUser "$tag installs per user (%LocalAppData%\Programs)"
        $startupLnk = Join-Path $env:APPDATA "Microsoft\Windows\Start Menu\Programs\Startup\$GreekName.lnk"
        Check ((Test-Path $startupLnk) -or ($null -ne (Reg-Value 'HKCU' $RunKey 'Kombos'))) 'the old per-user copy has its start-up entry'
        # Keep the verified old fixture running to prove the new elevated setup refuses unsafe automatic migration.
        $env:KOMBOS_DATA_DIR = Join-Path $Out 'old-data'
        $old = Start-Process -FilePath (Join-Path $UserDir 'Kombos.exe') -PassThru
        Remove-Item Env:\KOMBOS_DATA_DIR -ErrorAction SilentlyContinue
        Start-Sleep -Seconds 8
        Check (-not $old.HasExited) 'the old program is running before the upgrade'
    }
}

# the newest published release is machine-wide: start it (isolated data) and keep it RUNNING while the new setup replaces it
$oldVersion = $null
$oldExeHash = $null
$oldSettingsHash = $null
if ($Scenario -eq 'from-latest') {
    $oldExe = Join-Path $MachineDir 'Kombos.exe'
    if (Test-Path $oldExe) {
        $oldVersion = (Get-Item $oldExe).VersionInfo.ProductVersion
        $oldExeHash = (Get-FileHash -LiteralPath $oldExe -Algorithm SHA256).Hash
        $oldSettingsHash = (Get-FileHash -LiteralPath (Join-Path $SettingsDir 'settings.json') -Algorithm SHA256).Hash
        $env:KOMBOS_DATA_DIR = Join-Path $Out 'old-data'
        $oldRunning = Start-Process -FilePath $oldExe -PassThru
        Remove-Item Env:\KOMBOS_DATA_DIR -ErrorAction SilentlyContinue
        Start-Sleep -Seconds 8
        Check (-not $oldRunning.HasExited) "the old machine-wide program ($oldVersion) is running before the update"
    }
}

# ---- 2. the new setup ------------------------------------------------------------------------------------------------------------------
$newArgs = @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART')
if ($Scenario -eq 'fresh') { if ($LateStartup) { $newArgs += '/TASKS=""' } else { $newArgs += '/TASKS="startupicon"' } }
if ($Scenario -eq 'from-per-user') {
    if ($failures -ne 0) { throw 'Legacy fixture is not valid' }
    $legacyExe = Join-Path $UserDir 'Kombos.exe'
    $legacyUninstaller = Join-Path $UserDir 'unins000.exe'
    $settingsFile = Join-Path $SettingsDir 'settings.json'
    $privateFile = Join-Path $SettingsDir 'migration-private-fixture.txt'
    Set-Content -LiteralPath $privateFile 'Synthetic private conversations; preserve exact bytes.' -Encoding utf8
    $legacyExeHash = (Get-FileHash -LiteralPath $legacyExe -Algorithm SHA256).Hash
    $legacyUninstallerHash = (Get-FileHash -LiteralPath $legacyUninstaller -Algorithm SHA256).Hash
    $settingsHash = (Get-FileHash -LiteralPath $settingsFile -Algorithm SHA256).Hash
    $privateHash = (Get-FileHash -LiteralPath $privateFile -Algorithm SHA256).Hash
    $legacyStartup = Reg-Value 'HKCU' $RunKey 'Kombos'
    $legacyShortcut = Test-Path $startupLnk
    $blocked = Run-Setup $NewSetup $newArgs 'legacy-refusal.log'
    Check ($blocked -eq 7) "elevated setup safely refused legacy migration (exit $blocked)"
    Check ((Get-Content (Join-Path $Out 'legacy-refusal.log') -Raw) -match 'KOMBOS_LEGACY_PER_USER_MANUAL_MIGRATION_REQUIRED') 'explicit legacy migration refusal recorded'
    Check ((Reg-Key 'HKCU' $UninstallKey) -and -not (Reg-Key 'HKLM' $UninstallKey) -and -not (Test-Path $MachineDir)) 'refusal left only original installation'
    Check ((Get-FileHash -LiteralPath $legacyExe -Algorithm SHA256).Hash -eq $legacyExeHash) 'refusal preserved original program bytes'
    Check ((Get-FileHash -LiteralPath $legacyUninstaller -Algorithm SHA256).Hash -eq $legacyUninstallerHash) 'refusal preserved original uninstaller bytes'
    $old.Refresh()
    Check (-not $old.HasExited) 'refusal did not terminate running legacy program'
    Check ((Reg-Value 'HKCU' $RunKey 'Kombos') -eq $legacyStartup -and (Test-Path $startupLnk) -eq $legacyShortcut) 'refusal retained startup choice'
    Check ((Get-FileHash -LiteralPath $settingsFile -Algorithm SHA256).Hash -eq $settingsHash) 'refusal retained settings bytes'
    Check ((Get-FileHash -LiteralPath $privateFile -Algorithm SHA256).Hash -eq $privateHash) 'refusal retained private fixture bytes'
    if ($failures -ne 0) { throw 'Legacy refusal failed; do not modify fixture further' }

    # Simulate the documented separate user action ONLY in the disposable test.
    # No production setup invokes a registry-selected or user-writable executable as admin.
    # The fixture executable/uninstaller came from the exact published, hash-verified baseline.
    if (!$old.HasExited) {
        $old.Refresh()
        if ($old.Path -ne $legacyExe) { throw 'Unexpected legacy process image' }
        Stop-Process -Id $old.Id -Force
        if (!$old.WaitForExit(15000)) { throw 'Legacy fixture failed to exit' }
    }
    if ((Get-FileHash -LiteralPath $legacyUninstaller -Algorithm SHA256).Hash -ne $legacyUninstallerHash) { throw 'Legacy fixture uninstaller changed' }
    $removed = Run-Setup $legacyUninstaller @('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART') 'legacy-user-uninstall.log'
    Check ($removed -eq 0) "separate legacy fixture uninstall completed (exit $removed)"
    for ($i=0; $i -lt 30 -and (Test-Path $UserDir); $i++) { Start-Sleep -Seconds 1 }
    Check (-not (Reg-Key 'HKCU' $UninstallKey) -and -not (Test-Path $UserDir)) 'legacy fixture and registration removed'
    Check ((Get-FileHash -LiteralPath $settingsFile -Algorithm SHA256).Hash -eq $settingsHash) 'separate uninstall preserved settings bytes'
    Check ((Get-FileHash -LiteralPath $privateFile -Algorithm SHA256).Hash -eq $privateHash) 'separate uninstall preserved private fixture bytes'
    if ($failures -ne 0) { throw 'Legacy uninstall failed; do not start new setup' }
    $newArgs += '/TASKS="startupicon"'
    Note 'Legacy migration is separate user uninstall/reinstall, not automatic elevated migration; actual standard-user UAC interaction not certified on this runner.'
}
$code = Run-Setup $NewSetup $newArgs 'new-setup.log'
Check ($code -eq 0) "the new setup finished (exit code $code)"
if ($code -ne 0) {
    $report | Set-Content (Join-Path $Out 'report.md')
    throw 'Setup did not complete; stop before checks of absent installation files'
}
Start-Sleep -Seconds 2

$version = Expected-Version
# the update convention the in-app updater relies on: KombosSetup-<x.y.z>.exe with the SAME version as the program inside
Check ((Split-Path $NewSetup -Leaf) -match '^KombosSetup-\d+\.\d+\.\d+\.exe$') 'the setup file is named KombosSetup-<x.y.z>.exe (the name the in-app update looks for)'
if ($version) { Check ((Split-Path $NewSetup -Leaf) -eq "KombosSetup-$version.exe") "the setup file name carries the program version ($version)" }
if ($oldVersion) {
    $newVersion = [version]($version.Split('-')[0])
    $previousVersion = [version]($oldVersion.Split('-')[0].Split('+')[0])
    if ($newVersion -eq $previousVersion -and $AllowSameVersionRepair) {
        Check $true "same-version repair ($oldVersion -> $version); NOT a newer-version upgrade; exact executable hash required below"
    } else {
        Check ($newVersion -gt $previousVersion) "the update really installed a NEWER version ($oldVersion -> $version)"
    }
    $leftOld = @(Get-Process Kombos -ErrorAction SilentlyContinue | Where-Object { $_.Id -eq $oldRunning.Id })
    Check ($leftOld.Count -eq 0) 'the old running program was closed by the setup (not left holding the old files)'
}
Check (Test-Path (Join-Path $MachineDir 'Kombos.exe')) 'the program is in Program Files'
if ($ExpectedIntroVideoSha256) {
    $introFiles = @(
        @{path='Assets/intro/intro.mp4';sha=$ExpectedIntroVideoSha256},
        @{path='Assets/intro/poster-clean.png';sha=$ExpectedIntroPosterSha256}
    )
    foreach ($asset in $introFiles) {
        $installed = Join-Path $MachineDir $asset.path
        $matchesDigest = (Test-Path -LiteralPath $installed -PathType Leaf) -and ((Get-FileHash -LiteralPath $installed -Algorithm SHA256).Hash -eq $asset.sha)
        Check $matchesDigest "installed intro asset matches exact candidate: $($asset.path)"
    }
}
if ($VerifyIntroPlayback -and $failures -eq 0) {
    # Two distinct real outcomes: motion-enabled playback, then reduced-motion poster.
    # This changes the accessibility setting only on a disposable hosted runner and restores it.
    $hosted = $env:GITHUB_ACTIONS -eq 'true' -and $env:RUNNER_ENVIRONMENT -eq 'github-hosted'
    function Test-InstalledIntro([string]$name,[int]$expectedExit) {
        $introStart = Get-Date
        $stderr = Join-Path $Out "$name.stderr.txt"
        $intro = Start-Process -FilePath (Join-Path $MachineDir 'Kombos.exe') -WorkingDirectory $MachineDir -ArgumentList '--installer-intro','english' -RedirectStandardError $stderr -PassThru
        if (!$intro.WaitForExit(35000)) {
            try { $intro.Kill() } catch { }
            Check $false "$name timed out"
        } else {
            if (Test-Path $stderr) { Get-Content $stderr | ForEach-Object { Write-Host $_ } }
            Check ($intro.ExitCode -eq $expectedExit) "$name exit $($intro.ExitCode), expected $expectedExit"
            if ($intro.ExitCode -ne $expectedExit) {
                try {
                    Get-WinEvent -FilterHashtable @{LogName='Application';StartTime=$introStart;Id=1000,1026} -ErrorAction Stop |
                        Where-Object { $_.Message -match 'Kombos' } | Select-Object -First 6 TimeCreated,Id,ProviderName,Message |
                        ConvertTo-Json -Depth 3 | Set-Content (Join-Path $Out "$name-crash.json")
                } catch { Write-Host "Intro event evidence unavailable: $($_.Exception.GetType().Name)" }
            }
        }
    }
    if ($hosted) {
        Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class KombosMotionFixture {
    [DllImport("user32.dll", EntryPoint="SystemParametersInfoW", SetLastError=true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool Read(uint action,uint param,out int value,uint flags);
    [DllImport("user32.dll", EntryPoint="SystemParametersInfoW", SetLastError=true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool Write(uint action,uint param,IntPtr value,uint flags);
    public static bool Get() {
        if(!Read(0x1042,0,out int v,0)) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        return v!=0;
    }
    public static void Set(bool enabled) {
        if(!Write(0x1043,0,new IntPtr(enabled?1:0),2)) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        if(Get()!=enabled) throw new InvalidOperationException("Motion setting readback mismatch.");
    }
}
'@
        $original = [KombosMotionFixture]::Get()
        Write-Host "Original disposable runner client-area animation: $original"
        try {
            [KombosMotionFixture]::Set($true)
            Test-InstalledIntro 'native-intro-playback' 0
            [KombosMotionFixture]::Set($false)
            Test-InstalledIntro 'native-intro-reduced-motion' 3
        } finally { [KombosMotionFixture]::Set($original) }
    } else {
        Test-InstalledIntro 'native-intro-playback' 0
        Note 'Reduced-motion test requires hosted disposable runner; existing user setting was not modified.'
    }
}
if ($ExpectedExeSha256) { Check ((Get-FileHash (Join-Path $MachineDir 'Kombos.exe') -Algorithm SHA256).Hash -eq $ExpectedExeSha256) 'installed executable matches exact candidate bytes' }
$wpfPin = Get-Content (Join-Path $PSScriptRoot '../libs/Opsis.UI.Wpf.manifest.json') -Raw | ConvertFrom-Json
$installedWpf = Join-Path $MachineDir 'Opsis.UI.Wpf.dll'
Check ($wpfPin.sha256 -match '^[a-fA-F0-9]{64}$') 'canonical WPF manifest contains valid digest'
Check (Test-Path -LiteralPath $installedWpf -PathType Leaf) 'installed WPF assembly exists'
Check ((Get-FileHash -LiteralPath $installedWpf -Algorithm SHA256).Hash -eq $wpfPin.sha256) 'installed WPF assembly matches canonical pin'
$wpfIdentity = [System.Reflection.AssemblyName]::GetAssemblyName($installedWpf)
Check ($wpfIdentity.Name -eq $wpfPin.assemblyName -and $wpfIdentity.Version.ToString() -eq $wpfPin.assemblyVersion) 'installed WPF assembly name and version match pin'
if ($version) { Check (((Get-Item (Join-Path $MachineDir 'Kombos.exe')).VersionInfo.ProductVersion) -like "$version*") "the installed program is version $version" }
Check (Reg-Key 'HKLM' $UninstallKey) 'the machine-wide uninstall entry exists (HKLM)'
Check (-not (Reg-Key 'HKCU' $UninstallKey)) 'no per-user uninstall entry is left (HKCU)'
Check (-not (Test-Path $UserDir)) 'the old per-user folder is gone'
Check (@(Programs-Copies).Count -eq 1) "exactly one copy of Kombos.exe is installed (found $(@(Programs-Copies).Count))"
Check ($null -eq (Reg-Value 'HKLM' $RunKey 'Kombos')) 'no machine-wide start-up value (HKLM Run)'
$stray = @(Get-Process Kombos -ErrorAction SilentlyContinue | Where-Object { $_.Path -and $_.Path -like "$UserDir*" })
Check ($stray.Count -eq 0) 'no program of the old per-user folder is still running'
$menu = Join-Path $env:ProgramData "Microsoft\Windows\Start Menu\Programs\$GreekName"
Check ((Test-Path $menu) -and @(Get-ChildItem $menu -Filter '*.lnk' -ErrorAction SilentlyContinue).Count -ge 1) 'the all-users Start menu shortcut exists'
Check (-not (Test-Path (Join-Path $env:APPDATA "Microsoft\Windows\Start Menu\Programs\$GreekName"))) 'no per-user Start menu folder is left'
Check (-not (Test-Path (Join-Path $env:APPDATA "Microsoft\Windows\Start Menu\Programs\Startup\$GreekName.lnk"))) 'no old Startup shortcut is left'
if ($Scenario -ne 'fresh') {
    $config = Get-Content (Join-Path $SettingsDir 'settings.json') -Raw -ErrorAction SilentlyContinue
    Check ($config -like '*"Language":"DE"*') 'the settings (language) survived the upgrade'
    if ($Scenario -eq 'from-per-user') {
        Check ((Get-FileHash -LiteralPath $settingsFile -Algorithm SHA256).Hash -eq $settingsHash) 'legacy migration retained exact settings bytes'
        Check ((Get-FileHash -LiteralPath $privateFile -Algorithm SHA256).Hash -eq $privateHash) 'legacy migration retained exact private fixture bytes'
    }
}
$runValue = Reg-Value 'HKCU' $RunKey 'Kombos'
if ($LateStartup) {
    Check ($null -eq $runValue) 'no startup value when install task is unselected'
} elseif ($Scenario -eq 'fresh' -or $Scenario -eq 'from-per-user') {
    Check ($runValue -and $runValue -like '*Program Files*') "the wish 'start with Windows' ends as a Run value pointing into Program Files ($runValue)"
}

# ---- same-version repair (optional disposable fresh fixture) ----
if ($VerifyRepair) {
    if ($failures -ne 0) { throw 'Do not damage an already failing fixture' }
    $repairExe = Join-Path $MachineDir 'Kombos.exe'
    $repairWpf = Join-Path $MachineDir 'Opsis.UI.Wpf.dll'
    $settings = Join-Path $SettingsDir 'settings.json'
    $fixture = Join-Path $SettingsDir 'repair-private-fixture.txt'
    New-Item -ItemType Directory -Force $SettingsDir | Out-Null
    if (!(Test-Path $settings)) { Set-Content -LiteralPath $settings '{"Language":"DE","ThemeMode":"Dark","OnboardingSeen":true}' -Encoding utf8 }
    Set-Content -LiteralPath $fixture 'synthetic private data; must remain byte-identical' -Encoding utf8
    $settingsBefore = (Get-FileHash -LiteralPath $settings -Algorithm SHA256).Hash
    $fixtureBefore = (Get-FileHash -LiteralPath $fixture -Algorithm SHA256).Hash
    $startupBefore = Reg-Value 'HKCU' $RunKey 'Kombos'
    [IO.File]::AppendAllText($repairExe,'R41 disposable corruption fixture')
    Remove-Item -LiteralPath $repairWpf -Force
    if ($ExpectedIntroPosterSha256) { Remove-Item -LiteralPath (Join-Path $MachineDir 'Assets/intro/poster-clean.png') -Force }
    Check ((Get-FileHash -LiteralPath $repairExe -Algorithm SHA256).Hash -ne $ExpectedExeSha256) 'repair fixture executable deliberately damaged'
    $repairCode = Run-Setup $NewSetup @('/REPAIR','/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART') 'repair.log'
    Check ($repairCode -eq 0) "same-version repair exit code $repairCode"
    Check ((Get-FileHash -LiteralPath $repairExe -Algorithm SHA256).Hash -eq $ExpectedExeSha256) 'repair restored exact executable bytes'
    Check ((Get-FileHash -LiteralPath $repairWpf -Algorithm SHA256).Hash -eq $wpfPin.sha256) 'repair restored missing canonical shared UI DLL'
    if ($ExpectedIntroPosterSha256) {
        Check ((Get-FileHash -LiteralPath (Join-Path $MachineDir 'Assets/intro/poster-clean.png') -Algorithm SHA256).Hash -eq $ExpectedIntroPosterSha256) 'repair restored missing exact R7 poster'
        Check ((Get-FileHash -LiteralPath (Join-Path $MachineDir 'Assets/intro/intro.mp4') -Algorithm SHA256).Hash -eq $ExpectedIntroVideoSha256) 'repair preserved exact R7 video'
    }
    Check ((Get-FileHash -LiteralPath $settings -Algorithm SHA256).Hash -eq $settingsBefore) 'repair preserved settings byte-for-byte'
    Check ((Get-FileHash -LiteralPath $fixture -Algorithm SHA256).Hash -eq $fixtureBefore) 'repair preserved synthetic private data byte-for-byte'
    Check ((Reg-Value 'HKCU' $RunKey 'Kombos') -eq $startupBefore) 'repair preserved exact startup preference'
    Check (@(Programs-Copies).Count -eq 1 -and (Reg-Key 'HKLM' $UninstallKey)) 'repair retained one installation and registration'
    $repairCode = Run-Setup $NewSetup @('/REPAIR','/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART') 'repair-repeat.log'
    Check ($repairCode -eq 0) 'repeated same-version repair succeeded'
    Check ((Get-FileHash -LiteralPath $repairExe -Algorithm SHA256).Hash -eq $ExpectedExeSha256) 'repeated repair retained exact executable'
    Check ((Get-FileHash -LiteralPath $repairWpf -Algorithm SHA256).Hash -eq $wpfPin.sha256) 'repeated repair retained canonical shared UI'
    Check ((Get-FileHash -LiteralPath $settings -Algorithm SHA256).Hash -eq $settingsBefore) 'repeated repair retained settings bytes'
    Check ((Get-FileHash -LiteralPath $fixture -Algorithm SHA256).Hash -eq $fixtureBefore) 'repeated repair retained private fixture bytes'
    Check ((Reg-Value 'HKCU' $RunKey 'Kombos') -eq $startupBefore) 'repeated repair retained startup choice'
    # Test the explicit version gate using a synthetic registry mismatch on this disposable machine.
    $registration="HKLM:\$UninstallKey"
    $originalVersion=(Get-ItemProperty -LiteralPath $registration -Name DisplayVersion).DisplayVersion
    try {
        Set-ItemProperty -LiteralPath $registration -Name DisplayVersion -Value '0.0.0-repair-negative-fixture'
        $deniedCode=Run-Setup $NewSetup @('/REPAIR','/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART') 'repair-version-mismatch.log'
        Check ($deniedCode -gt 0) 'explicit repair refused a mismatched registered version'
        Check ((Get-ItemProperty -LiteralPath $registration -Name DisplayVersion).DisplayVersion -eq '0.0.0-repair-negative-fixture') 'rejected repair did not rewrite registration'
        Check ((Get-FileHash -LiteralPath $repairExe -Algorithm SHA256).Hash -eq $ExpectedExeSha256) 'rejected repair did not alter executable'
        Check ((Get-FileHash -LiteralPath $settings -Algorithm SHA256).Hash -eq $settingsBefore) 'rejected repair retained settings bytes'
        Check ((Get-FileHash -LiteralPath $fixture -Algorithm SHA256).Hash -eq $fixtureBefore) 'rejected repair retained private fixture bytes'
    } finally { Set-ItemProperty -LiteralPath $registration -Name DisplayVersion -Value $originalVersion }
    Note 'same-version repair only; not a new-version upgrade or interrupted installer rollback'
}

# ---- 3. start it ------------------------------------------------------------------------------------------------------------------------
$exe = Join-Path $MachineDir 'Kombos.exe'
$env:KOMBOS_DATA_DIR = Join-Path $Out 'smoke-data'        # isolated data: the smoke start never writes into the settings checked above
$smoke = Start-Process -FilePath $exe -PassThru
Remove-Item Env:\KOMBOS_DATA_DIR -ErrorAction SilentlyContinue
# a slow runner needs longer than a fixed pause: poll for the window (at most 90 s), then keep the program running a little longer
for ($i = 0; $i -lt 90 -and -not $smoke.HasExited; $i++) { $smoke.Refresh(); if ($smoke.MainWindowHandle -ne 0) { break }; Start-Sleep -Seconds 1 }
Start-Sleep -Seconds 5
Check (-not $smoke.HasExited) 'the program starts and keeps running'
$smoke.Refresh()
Check ($smoke.MainWindowHandle -ne 0) 'the main window is shown'
Check ($smoke.Responding) 'the window is responding'
Screenshot 'running.png'
Stop-Process -Id $smoke.Id -Force -ErrorAction SilentlyContinue
Start-Sleep -Seconds 2

# ---- 4. uninstall -----------------------------------------------------------------------------------------------------------------------
if ($LateStartup) {
    # Simulate the app enabling Start with Windows after installation, not an installer-selected task.
    # Clean Windows images may not have a Run key yet; mirror the app creating it.
    New-Item -Path "HKCU:\$RunKey" -Force | Out-Null
    New-ItemProperty -Path "HKCU:\$RunKey" -Name 'Kombos' -Value ('"' + $exe + '"') -PropertyType String -Force | Out-Null
    Check ((Reg-Value 'HKCU' $RunKey 'Kombos') -eq ('"' + $exe + '"')) 'late startup entry exists before uninstall'
}
$uninstaller = Join-Path $MachineDir 'unins000.exe'
Check (Test-Path $uninstaller) 'the uninstaller is there'
$code = Run-Setup $uninstaller @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART') 'uninstall.log'
Check ($code -eq 0) "uninstaller exit code $code"
# the uninstaller hands over to a helper and returns early: wait until the whole folder (unins000.* included) is gone, at most 90 s
for ($i = 0; $i -lt 90 -and (Test-Path $MachineDir); $i++) { Start-Sleep -Seconds 1 }
Start-Sleep -Seconds 3                                                                                      # the helper's last registry clean-up
Check (-not (Test-Path (Join-Path $MachineDir 'Kombos.exe'))) 'the program file is gone'
$left = if (Test-Path $MachineDir) { @(Get-ChildItem $MachineDir -Recurse -File -ErrorAction SilentlyContinue | ForEach-Object { $_.FullName.Substring($MachineDir.Length) }) } else { @() }
Check ($left.Count -eq 0) "no files are left in the Program Files folder$(if ($left.Count) { ' (left: ' + (($left | Select-Object -First 8) -join ', ') + ')' })"
Check (-not (Reg-Key 'HKLM' $UninstallKey)) 'the uninstall entry is gone (HKLM)'
Check (-not (Test-Path $menu)) 'the Start menu folder is gone'
Check ($null -eq (Reg-Value 'HKLM' $RunKey 'Kombos') -and $null -eq (Reg-Value 'HKCU' $RunKey 'Kombos')) 'no start-up value is left (HKLM / HKCU Run)'
Check (@(Programs-Copies).Count -eq 0) 'no Kombos.exe is left anywhere in the program folders'
if ($Scenario -ne 'fresh') { Check (Test-Path $SettingsDir) 'the settings in %AppData% are kept by a silent uninstall (by design)' }
if ($Scenario -eq 'from-per-user') {
    Check ((Get-FileHash -LiteralPath $settingsFile -Algorithm SHA256).Hash -eq $settingsHash) 'final uninstall retained exact legacy settings'
    Check ((Get-FileHash -LiteralPath $privateFile -Algorithm SHA256).Hash -eq $privateHash) 'final uninstall retained exact legacy private fixture'
}
if ($VerifyRepair) {
    $absentCode=Run-Setup $NewSetup @('/REPAIR','/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART') 'repair-absent.log'
    Check ($absentCode -gt 0 -and -not (Reg-Key 'HKLM' $UninstallKey) -and @(Programs-Copies).Count -eq 0) 'repair without installation refused; did not create an installation'
    Check ((Get-FileHash -LiteralPath $settings -Algorithm SHA256).Hash -eq $settingsBefore) 'uninstall and rejected repair retained settings bytes'
    Check ((Get-FileHash -LiteralPath $fixture -Algorithm SHA256).Hash -eq $fixtureBefore) 'uninstall and rejected repair retained private fixture bytes'
}

# ---- 5. explicit recovery rollback (not an interrupted Inno transaction) ---------------------------------------------------------------
# Only after all prior candidate checks passed: reinstall the already verified
# published baseline after removing the candidate, compare actual executable and
# profile bytes and smoke-start it using a separate disposable data directory.
if ($Scenario -eq 'from-latest' -and $failures -eq 0) {
    if (!$oldExeHash -or !$oldSettingsHash) { throw 'Missing baseline recovery identity' }
    if ((Get-FileHash -LiteralPath $oldSetup.FullName -Algorithm SHA256).Hash -ne $expected) { throw 'Recovery setup changed since verification' }
    $code = Run-Setup $oldSetup.FullName @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART') 'recovery-baseline.log'
    Check ($code -eq 0) "baseline recovery setup finished (exit code $code)"
    $restored = Join-Path $MachineDir 'Kombos.exe'
    Check (Test-Path -LiteralPath $restored -PathType Leaf) 'recovery restored the machine-wide executable'
    Check ((Get-FileHash -LiteralPath $restored -Algorithm SHA256).Hash -eq $oldExeHash) 'recovery restored exact baseline executable bytes'
    Check ((Get-Item $restored).VersionInfo.ProductVersion -eq $oldVersion) 'recovery restored exact baseline version'
    Check ((Get-FileHash -LiteralPath (Join-Path $SettingsDir 'settings.json') -Algorithm SHA256).Hash -eq $oldSettingsHash) 'recovery preserved exact settings bytes'
    Check (Reg-Key 'HKLM' $UninstallKey) 'recovery restored machine-wide uninstall registration'
    Check (@(Programs-Copies).Count -eq 1) 'recovery left exactly one executable'
    $env:KOMBOS_DATA_DIR = Join-Path $Out 'recovery-smoke-data'
    try { $recovered = Start-Process -FilePath $restored -PassThru }
    finally { Remove-Item Env:\KOMBOS_DATA_DIR -ErrorAction SilentlyContinue }
    try {
        for ($i = 0; $i -lt 90 -and -not $recovered.HasExited; $i++) {
            $recovered.Refresh(); if ($recovered.MainWindowHandle -ne 0) { break }; Start-Sleep -Seconds 1
        }
        Start-Sleep -Seconds 5
        $recovered.Refresh()
        Check (-not $recovered.HasExited -and $recovered.MainWindowHandle -ne 0 -and $recovered.Responding) 'recovered baseline starts and responds'
    } finally { Stop-Process -Id $recovered.Id -Force -ErrorAction SilentlyContinue }
    $code = Run-Setup (Join-Path $MachineDir 'unins000.exe') @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART') 'recovery-uninstall.log'
    Check ($code -eq 0) "recovered baseline uninstaller exit code $code"
    for ($i = 0; $i -lt 90 -and (Test-Path $MachineDir); $i++) { Start-Sleep -Seconds 1 }
    Start-Sleep -Seconds 3
    Check (@(Programs-Copies).Count -eq 0 -and -not (Reg-Key 'HKLM' $UninstallKey)) 'recovery fixture cleanup completed'
    Check ((Get-FileHash -LiteralPath (Join-Path $SettingsDir 'settings.json') -Algorithm SHA256).Hash -eq $oldSettingsHash) 'recovery cleanup preserved exact settings bytes'
    Note 'explicit uninstall/reinstall recovery only; interrupted installer transaction and user backup restore not certified'
}

# ---- limits -----------------------------------------------------------------------------------------------------------------------------
Note 'the UAC prompt (the runner is an administrator without prompts), SmartScreen, several monitors and per-monitor DPI cannot be tested on a runner'
$report.Add('')
$report.Add("**Result: $(if ($failures -eq 0) { 'all checks passed' } else { "$failures check(s) FAILED" })**")
$report | Set-Content (Join-Path $Out 'report.md')
if ($env:GITHUB_STEP_SUMMARY) { $report | Add-Content $env:GITHUB_STEP_SUMMARY }
if ($failures -gt 0) { exit 1 }
exit 0
