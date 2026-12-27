# Single disposable Windows runner. No release or production ref updates.
$ErrorActionPreference = 'Stop'
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted') { throw 'Hosted disposable runner required' }
$root = Split-Path $PSScriptRoot -Parent
Set-Location $root
$out = Join-Path $root 'certification'
New-Item -ItemType Directory -Force $out | Out-Null
$actual = (git rev-parse HEAD).Trim()
if ($LASTEXITCODE -ne 0 -or $actual -ne $env:GITHUB_SHA) { throw 'Unexpected checkout' }
if (([xml](Get-Content Kombos.csproj -Raw)).Project.PropertyGroup.Version -notcontains '5.0.0') { throw 'Expected source version 5.0.0' }

# Audit actual project files, including bundled plugin sources. Missing audit data fails.
$projects = @(Get-ChildItem -Recurse -File -Filter *.csproj | Where-Object { $_.FullName -notmatch '[\\/](obj|bin|publish|certification)[\\/]' })
if ($projects.Count -lt 2) { throw 'Project inventory incomplete' }
foreach ($project in $projects) {
    $restore = @(& dotnet restore $project.FullName -p:NuGetAudit=true 2>&1)
    if ($LASTEXITCODE -ne 0 -or ($restore -join [Environment]::NewLine) -match 'NU1900|NU1905') { throw "Restore/audit unavailable: $($project.Name)" }
    $audit = @(& dotnet list $project.FullName package --vulnerable --include-transitive --format json 2>&1)
    if ($LASTEXITCODE -ne 0) { throw "Dependency audit failed: $($project.Name)" }
    $report = ($audit -join [Environment]::NewLine) | ConvertFrom-Json
    if (!$report.projects) { throw "No dependency audit data: $($project.Name)" }
    $audit | Set-Content (Join-Path $out ($project.BaseName + '-nuget.json'))
    foreach ($entry in $report.projects) {
        foreach ($framework in $entry.frameworks) {
            foreach ($package in @($framework.topLevelPackages) + @($framework.transitivePackages)) {
                if ($null -ne $package -and @($package.vulnerabilities | Where-Object { $_.severity -in @('High','Critical') }).Count -gt 0) {
                    throw "High/Critical vulnerable package: $($package.id)"
                }
            }
        }
    }
}

# Existing scanner version, verified against official versioned checksums.
$scanDir = Join-Path $env:RUNNER_TEMP 'kombos-gitleaks'
New-Item -ItemType Directory -Force $scanDir | Out-Null
$zipName = 'gitleaks_8.21.2_windows_x64.zip'
$sumName = 'gitleaks_8.21.2_checksums.txt'
$base = 'https://github.com/gitleaks/gitleaks/releases/download/v8.21.2/'
$zip = Join-Path $scanDir $zipName
$sum = Join-Path $scanDir $sumName
Invoke-WebRequest ($base + $zipName) -OutFile $zip -TimeoutSec 120
Invoke-WebRequest ($base + $sumName) -OutFile $sum -TimeoutSec 120
$matching = @(Get-Content $sum | Where-Object { $_ -match ('^[a-fA-F0-9]{64}\s+\*?' + [regex]::Escape($zipName) + '$') })
if ($matching.Count -ne 1 -or (Get-FileHash $zip -Algorithm SHA256).Hash -ne ($matching[0] -split '\s+')[0]) { throw 'Gitleaks archive digest mismatch' }
Expand-Archive $zip (Join-Path $scanDir 'bin') -Force
& (Join-Path $scanDir 'bin/gitleaks.exe') detect --source $root --no-banner --redact --exit-code 1 --report-format json --report-path (Join-Path $out 'gitleaks.json')
if ($LASTEXITCODE -ne 0) { throw 'Gitleaks detected findings or did not complete' }

# Build one exact setup, and retain hashes of real payload bytes.
& (Join-Path $PSScriptRoot 'ci-install-inno.ps1')
& (Join-Path $PSScriptRoot 'release.ps1')
$setup = (Resolve-Path 'installer/output/KombosSetup-5.0.0.exe').Path
$sha = (Get-FileHash $setup -Algorithm SHA256).Hash.ToLowerInvariant()
$sidecar = (Get-Content "$setup.sha256" -Raw).Trim()
if ($sidecar -ne "$sha  KombosSetup-5.0.0.exe") { throw 'Setup checksum sidecar mismatch' }
$exeHash = (Get-FileHash 'publish/Kombos.exe' -Algorithm SHA256).Hash
$videoHash = (Get-FileHash 'publish/Assets/intro/intro.mp4' -Algorithm SHA256).Hash
$posterHash = (Get-FileHash 'publish/Assets/intro/poster-clean.png' -Algorithm SHA256).Hash
$wpfHash = (Get-FileHash 'publish/Opsis.UI.Wpf.dll' -Algorithm SHA256).Hash
$receipt = [ordered]@{source=$actual;run=$env:GITHUB_RUN_ID;version='5.0.0';installerSha256=$sha;exeSha256=$exeHash;wpfSha256=$wpfHash;introVideoSha256=$videoHash;introPosterSha256=$posterHash;status='INCOMPLETE';physicalAcceptance='NOT_TESTED'}
$receipt | ConvertTo-Json | Set-Content (Join-Path $out 'release-receipt.json')

# Defender must actually scan the setup; do not mark unavailable scanner as success.
Start-Service WinDefend -ErrorAction Stop
Update-MpSignature -ErrorAction Stop
if (!(Get-MpComputerStatus).AntivirusEnabled) { throw 'Microsoft Defender unavailable' }
$mp = Join-Path $env:ProgramFiles 'Windows Defender/MpCmdRun.exe'
if (!(Test-Path $mp -PathType Leaf)) {
    $mp = (Get-ChildItem "$env:ProgramData/Microsoft/Windows Defender/Platform" -Recurse -File -Filter MpCmdRun.exe | Sort-Object FullName -Descending | Select-Object -First 1).FullName
}
if (!$mp -or !(Test-Path $mp -PathType Leaf)) { throw 'Defender command unavailable' }
$scan = @(& $mp -Scan -ScanType 3 -File $setup -DisableRemediation 2>&1)
$scanExit = $LASTEXITCODE
$scan | Set-Content (Join-Path $out 'defender.txt')
if ($scanExit -ne 0 -or ($scan -join [Environment]::NewLine) -match 'found\s+[1-9]\d*\s+threats|0x8[0-9a-f]{7}') { throw 'Defender detection or scan failure' }
if (@(Get-MpThreatDetection | Where-Object { ($_.Resources -join ' ') -match [regex]::Escape($setup) }).Count -gt 0) { throw 'Defender threat detection references the setup' }

# Sequential actual install, repair, migration, update, uninstall and recovery.
$scenarios = @(
    @{name='fresh-repair-playback';scenario='fresh';flags=@('-VerifyRepair','-VerifyIntroPlayback')},
    @{name='from-per-user';scenario='from-per-user';flags=@()},
    @{name='from-latest';scenario='from-latest';flags=@()},
    @{name='fresh-late-startup';scenario='fresh';flags=@('-LateStartup')}
)
foreach ($case in $scenarios) {
    if ((Get-FileHash $setup -Algorithm SHA256).Hash -ne $sha) { throw 'Setup changed before acceptance' }
    $caseOut = Join-Path $out $case.name
    $caseArgs = @('-NoProfile','-NonInteractive','-ExecutionPolicy','Bypass','-File',(Join-Path $PSScriptRoot 'e2e-installer.ps1'),'-Scenario',$case.scenario,'-NewSetup',$setup,'-Out',$caseOut,'-ExpectedExeSha256',$exeHash,'-ExpectedIntroVideoSha256',$videoHash,'-ExpectedIntroPosterSha256',$posterHash) + $case.flags
    # Use the same PowerShell 7 host as the CI job, avoiding legacy module-path inheritance.
    & (Join-Path $PSHOME 'pwsh.exe') @caseArgs
    if ($LASTEXITCODE -ne 0) { throw "Installer scenario failed: $($case.name)" }
    # Preceding test proved uninstall; discard only synthetic settings on this hosted runner.
    $fixtureProfile = Join-Path $env:APPDATA 'Kombos'
    if (Test-Path $fixtureProfile) { Remove-Item -LiteralPath $fixtureProfile -Recurse -Force }
}
if ((Get-FileHash $setup -Algorithm SHA256).Hash -ne $sha) { throw 'Setup changed after acceptance' }
$receipt.status='AUTOMATED_PASS'
$receipt | ConvertTo-Json | Set-Content (Join-Path $out 'release-receipt.json')
'Automated pre-release checks PASS. Physical acceptance and publication remain separate.'
