param([Parameter(Mandatory)][string]$GameRoot)
$ErrorActionPreference = 'Stop'
$dll = Resolve-Path "$PSScriptRoot/../bin/Release/netstandard2.1/HornyVillaPatches.dll"
$assembly = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes($dll))
$type = $assembly.GetType('DesktopUpdates.ReleaseVersion', $true)
$compatible = $type.GetMethod('Compatible', [Reflection.BindingFlags]'Static,NonPublic')
foreach ($version in '1.0.0-preview.4','1.0.0-preview.10','1.0.0','2.0.0') {
    if (!$compatible.Invoke($null, @($version))) { throw "Rejected compatible viewer $version" }
}
foreach ($version in '1.0.0-preview.3','0.9.8','1.0.0-preview.0','1.2','1.0.0/other','') {
    if ($compatible.Invoke($null, @($version))) { throw "Accepted invalid viewer $version" }
}
if ($assembly.GetName().Version.ToString(3) -ne ((Get-Item $dll).VersionInfo.FileVersion.Split('.')[0..2] -join '.')) {
    throw 'The update check needs the installed build version.'
}
'Viewer compatibility and installed version passed.'
