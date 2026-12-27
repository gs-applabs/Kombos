# Builds the Kombos setup the same way on a developer PC and on a CI runner:
#   dotnet publish (framework-dependent, win-x64) -> Inno Setup (installer\Kombos.iss) -> installer\output\KombosSetup-<version>.exe + .sha256
# Needs the .NET 11 SDK and Inno Setup (ISCC.exe) - on a runner see tools\ci-install-inno.ps1.
param(
    [string]$Iscc = ''
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent

if (-not $Iscc) {
    # Inno Setup 7 is required (Kombos.iss has a guard); look for it first
    $candidates = @("$env:LOCALAPPDATA\Programs", $env:ProgramFiles, ${env:ProgramFiles(x86)}) | Where-Object { $_ -and (Test-Path $_) } |
        ForEach-Object { Get-ChildItem $_ -Directory -Filter 'Inno Setup 7*' -ErrorAction SilentlyContinue } | Sort-Object Name -Descending |
        ForEach-Object { Join-Path $_.FullName 'ISCC.exe' } | Where-Object { Test-Path $_ }
    $Iscc = $candidates | Select-Object -First 1
}
if (-not $Iscc) { throw 'ISCC.exe (Inno Setup) was not found' }

$publish = Join-Path $root 'publish'
if (Test-Path $publish) { Remove-Item $publish -Recurse -Force }
& dotnet publish (Join-Path $root 'Kombos.csproj') -c Release -r win-x64 --self-contained false -o $publish -m:1 -p:UseSharedCompilation=false -nodeReuse:false
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed ($LASTEXITCODE)" }
# Verify the actual payload, not just the input assembly used by MSBuild.
$pin = Get-Content (Join-Path $root 'libs/Opsis.UI.Wpf.manifest.json') -Raw | ConvertFrom-Json
$wpf = Join-Path $publish 'Opsis.UI.Wpf.dll'
if ($pin.sha256 -notmatch '^[a-fA-F0-9]{64}$' -or -not (Test-Path -LiteralPath $wpf -PathType Leaf)) { throw 'Missing or invalid WPF payload pin' }
if ((Get-FileHash -LiteralPath $wpf -Algorithm SHA256).Hash -ne $pin.sha256) { throw 'Published WPF payload differs from canonical pin' }
$identity = [System.Reflection.AssemblyName]::GetAssemblyName($wpf)
if ($identity.Name -ne $pin.assemblyName -or $identity.Version.ToString() -ne $pin.assemblyVersion) { throw 'Published WPF assembly identity differs from pin' }
"Verified published WPF payload: $($pin.sha256)"

# Fail closed: both exact media files must travel in the offline setup payload.
foreach ($asset in @(@{path='Assets/intro/intro.mp4';sha='b3d2f94a1b55b5abb8368f569e470a150dc93c571fa971c6d468e315904f24d4'},@{path='Assets/intro/poster-clean.png';sha='36843cd7bd5f52a2965865195b4f3875674cd4912cda80d42c98d10723747bfc'})) {
    $file = Join-Path $publish $asset.path
    if (!(Test-Path -LiteralPath $file -PathType Leaf) -or (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $asset.sha) { throw "Published R7 asset missing or corrupt: $($asset.path)" }
}
$out = Join-Path $root 'installer\output'
if (Test-Path $out) { Remove-Item $out -Recurse -Force }
& $Iscc (Join-Path $root 'installer\Kombos.iss')
if ($LASTEXITCODE -ne 0) { throw "ISCC failed ($LASTEXITCODE)" }

$setup = Get-ChildItem $out -Filter 'KombosSetup-*.exe' | Select-Object -First 1
if (-not $setup) { throw 'the setup was not produced' }
$hash = (Get-FileHash $setup.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  $($setup.Name)" | Set-Content "$($setup.FullName).sha256" -Encoding ascii
"Setup: $($setup.FullName)"
"SHA-256: $hash"
