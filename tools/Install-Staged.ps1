# Reinstall the tested artifact for this checkout. Run with the game closed.
param([string]$GameDir)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
if (!$GameDir) {
    [xml]$local = Get-Content -LiteralPath "$root/Game.local.props" -Raw
    $GameDir = $local.Project.PropertyGroup.GameDir
}
if (!$GameDir -or !(Test-Path -LiteralPath "$GameDir/HornyVilla.exe" -PathType Leaf)) {throw 'Specify -GameDir with the installed game folder.'}
if (Get-Process -Name HornyVilla -ErrorAction SilentlyContinue) {throw 'Close Horny Villa before switching builds.'}
$revision = git -C $root rev-parse HEAD
if ($LASTEXITCODE) {throw 'Expected a staging checkout.'}
$stage = "$root/bin/staged/$revision"
$name = 'HornyVillaPatches.dll'
$source = "$stage/$name"
$target = "$GameDir/BepInEx/plugins/HornyVillaPatches/$name"
$expected = (Get-Content -LiteralPath "$source.sha256" -Raw).Trim()
if ((Get-FileHash -LiteralPath $source).Hash -ne $expected) {throw 'Staged artifact hash mismatch.'}
$original = (Get-FileHash -LiteralPath $target).Hash
if ($original -ne $expected) {
    $backup = "$stage/before-$original.dll"
    if (!(Test-Path -LiteralPath $backup)) {Copy-Item -LiteralPath $target -Destination $backup}
    if ((Get-FileHash -LiteralPath $backup).Hash -ne $original) {throw 'Backup verification failed.'}
    Copy-Item -LiteralPath $source -Destination $target -Force
}
if ((Get-FileHash -LiteralPath $target).Hash -ne $expected) {throw 'Installation verification failed.'}
"Installed $revision SHA-256 $expected"
