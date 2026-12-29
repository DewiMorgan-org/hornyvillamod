# Run in a fresh PowerShell process after a Release build. No game instance or save is used.
param([Parameter(Mandatory)][string]$GameRoot)
$ErrorActionPreference = 'Stop'
$managed = Join-Path $GameRoot 'HornyVilla_Data\Managed'
foreach ($name in 'UnityEngine.CoreModule','UnityEngine.UI','UnityEngine.UIModule','UnityEngine.InputLegacyModule',
        'UnityEngine.TextRenderingModule','UniRx','Zenject','Zenject-usage','UnityEngine.AnimationModule','spine-csharp','spine-unity','Assembly-CSharp') {
    [void][Reflection.Assembly]::LoadFrom("$managed\$name.dll")
}
foreach ($name in 'Mono.Cecil','MonoMod.Utils','MonoMod.RuntimeDetour','0Harmony','BepInEx') {
    [void][Reflection.Assembly]::LoadFrom("$GameRoot\BepInEx\core\$name.dll")
}
$mod = [Reflection.Assembly]::LoadFrom("$PSScriptRoot\..\bin\Release\netstandard2.1\HornyVillaPatches.dll")
$flags = [Reflection.BindingFlags]'Static,NonPublic'
# Model the ordered, filtered rows without instantiating a Unity component.
$instanceFlags = [Reflection.BindingFlags]'Instance,NonPublic,Public'
$panelType = $mod.GetType('HornyVillaPatches.VillaPanel', $true)
$previewType = $mod.GetType('HornyVillaPatches.PanelData+Preview', $true)
$rowType = $mod.GetType('HornyVillaPatches.PanelData+Row', $true)
$viewer = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject($panelType)
$rowsField = $panelType.GetField('filtered', $instanceFlags)
$rows = [Activator]::CreateInstance($rowsField.FieldType)
$rowsField.SetValue($viewer, $rows)
function Add-MediaRow([string]$name, [bool]$picture, [bool]$villa) {
    $media = $previewType.GetConstructors($instanceFlags)[0].Invoke(@($name, [string[]]@('View')))
    if ($picture) {
        $images = $previewType.GetField('Images', $instanceFlags)
        $images.SetValue($media, [Array]::CreateInstance($images.FieldType.GetElementType(), 1))
    }
    if ($villa) { $previewType.GetField('Models', $instanceFlags).SetValue($media, [int[]]@(10)) }
    $row = $rowType.GetConstructors($instanceFlags)[0].Invoke(@($name, '', '', '', $null))
    $rowType.GetField('Media', $instanceFlags).SetValue($row,$media)
    $rows.Add($row)
    return $media
}
$first = Add-MediaRow 'First' $true $true
$photo = Add-MediaRow 'Photo' $true $false
$costume = Add-MediaRow "Fancy`tOutfit" $true $true
$previewType.GetField('Models', $instanceFlags).SetValue($costume, [int[]]@(10, 81))
$labels = $mod.GetType('HornyVillaPatches.DesktopViewer', $true).GetMethod('Labels', $flags)
$text = $labels.Invoke($null, (, $rows)).Replace("`r", "")
if ($text -cne "10`tFirst`n81`tFancy Outfit`n") { throw 'Wrong desktop model labels' }
$rows.RemoveAt($rows.Count - 1)
'Passed base and skin label mapping without photo leakage'
$other = Add-MediaRow 'Other' $false $false
$last = Add-MediaRow 'Last' $true $true
$current = $panelType.GetField('currentMedia', $instanceFlags)
$mode = $panelType.GetField('mediaAction', $instanceFlags)
$adjacent = $panelType.GetMethod('Adjacent', $instanceFlags)
$current.SetValue($viewer,$first)
if ($adjacent.Invoke($viewer,@(1)) -ne $photo) { throw 'Image skipped' }
if ($adjacent.Invoke($viewer,@(-1)) -ne $last) { throw 'Backward wrap failed' }
$mode.SetValue($viewer,1)
if ($adjacent.Invoke($viewer,@(1)) -ne $last) { throw 'Villa preview selected a non-model' }
$current.SetValue($viewer,$last)
if ($adjacent.Invoke($viewer,@(1)) -ne $first) { throw 'Forward wrap failed' }
$rows.RemoveAt(0)
if ($null -ne $adjacent.Invoke($viewer,@(1))) { throw 'Single model should have no navigation' }
'Passed gallery order, mode filtering, wraparound and single-entry checks'

# Show needs two non-public members of the installed game. Verify they can
# be bound without constructing a Unity scene or running a camera callback.
$navigation = [GreenT.HornyScapes.Meta.Navigation.NavigationController]
$camera = $navigation.GetProperty('Camera', $instanceFlags)
if ($camera.PropertyType -ne [UnityEngine.Camera] -or !$camera.CanRead) { throw 'Camera getter unavailable' }
$visibility = [GreenT.HornyScapes.Meta.RoomObjects.CharacterObjectVisibleController]
$callback = $visibility.GetMethod('OnCameraMove', $instanceFlags, $null, [type[]]@([UnityEngine.Vector2]), $null)
$uninitialized = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject($visibility)
[void]$callback.CreateDelegate([Action[UnityEngine.Vector2]], $uninitialized)
'Passed installed camera and visibility callback binding checks'
