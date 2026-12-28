# Offline framing checks. No Unity scene or game save required.
param([Parameter(Mandatory)][string]$GameRoot)
$ErrorActionPreference = 'Stop'
$managed = Join-Path $GameRoot 'HornyVilla_Data\Managed'
foreach ($name in 'UnityEngine.CoreModule','UnityEngine.UIModule','UnityEngine.UI','spine-csharp','spine-unity') {
    [void][Reflection.Assembly]::LoadFrom("$managed\$name.dll")
}
$mod = [Reflection.Assembly]::LoadFrom("$PSScriptRoot\..\bin\Release\netstandard2.1\HornyVillaPatches.dll")
$type = $mod.GetType('HornyVillaPatches.VillaPreview', $true)
$include = $type.GetMethod('IncludePose', [Reflection.BindingFlags]'Static,NonPublic')
$fit = $type.GetMethod('HalfHeight', [Reflection.BindingFlags]'Static,NonPublic')

function New-PoseBounds([float]$x, [float]$y, [float]$w, [float]$h) {
    $box = [Activator]::CreateInstance([UnityEngine.Bounds])
    $box.center = [UnityEngine.Vector3]::new($x,$y,0)
    $box.size = [UnityEngine.Vector3]::new($w,$h,0)
    return $box
}

# A displaced first pose, a second figure off to one side, a later kick and an empty frame.
$poses = @(
    New-PoseBounds 8 -5 2 4
    New-PoseBounds 13 -7 3 2
    New-PoseBounds 9 -3 4 6
    New-PoseBounds 0 0 0 0
)
$frame = [Activator]::CreateInstance([UnityEngine.Bounds])
foreach ($pose in $poses) { $frame = $include.Invoke($null,@($frame,$pose)) }
if ($frame.min.x -ne 7 -or $frame.max.x -ne 14.5 -or $frame.min.y -ne -8 -or $frame.max.y -ne 0) {
    throw 'Frame omitted a pose or included the unrelated origin'
}
foreach ($bounds in @($frame, (New-PoseBounds -4 8 .12 .35), (New-PoseBounds 0 0 15 2))) {
    foreach ($aspect in @((958/676), (479/676), (1920/1080), (960/1080), (9/16), (32/9))) {
        $half = $fit.Invoke($null,@($bounds.size.x,$bounds.size.y,[float]$aspect))
        $coverage = [Math]::Max($bounds.extents.x / ($half * $aspect), $bounds.extents.y / $half)
        if ([Math]::Abs($coverage - .90) -gt .0001) { throw "Wrong fit for aspect $aspect" }
    }
}
'Passed pose union and 18 framing cases for windowed, fullscreen and split previews'
