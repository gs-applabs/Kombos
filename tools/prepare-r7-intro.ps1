# Restore only the immutable, owner-supplied R7 source at build time.
# End users receive the complete offline media inside the installer.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$dir = Join-Path $root 'obj/r7'
$video = Join-Path $dir 'intro.mp4'
$poster = Join-Path $root 'Assets/intro/poster-clean.png'
$videoHash = 'b3d2f94a1b55b5abb8368f569e470a150dc93c571fa971c6d468e315904f24d4'
$posterHash = '36843cd7bd5f52a2965865195b4f3875674cd4912cda80d42c98d10723747bfc'
if (!(Test-Path -LiteralPath $poster -PathType Leaf) -or (Get-FileHash -LiteralPath $poster -Algorithm SHA256).Hash -ne $posterHash) { throw 'Canonical R7 poster missing or corrupt' }
New-Item -ItemType Directory -Force -Path $dir | Out-Null
if ((Test-Path -LiteralPath $video -PathType Leaf) -and (Get-FileHash -LiteralPath $video -Algorithm SHA256).Hash -eq $videoHash) { return }
$tmp = Join-Path $dir ([Guid]::NewGuid().ToString('N') + '.mp4')
try {
    Invoke-WebRequest -UseBasicParsing -Uri 'https://raw.githubusercontent.com/gs-applabs/gs-applabs/4a3500ad16f8b11b76e539f53be231e0b3dc9f68/assets/intro-r7/Kombos.mp4' -OutFile $tmp -TimeoutSec 120
    if ((Get-FileHash -LiteralPath $tmp -Algorithm SHA256).Hash -ne $videoHash) { throw 'Canonical R7 video digest mismatch' }
    Move-Item -LiteralPath $tmp -Destination $video -Force
} finally {
    if (Test-Path -LiteralPath $tmp) { Remove-Item -LiteralPath $tmp -Force }
}
