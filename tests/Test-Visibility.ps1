# Run in a fresh PowerShell process after a Release build. No game instance or save is used.
param([Parameter(Mandatory)][string]$GameRoot)
$ErrorActionPreference = 'Stop'
$managed = Join-Path $GameRoot 'HornyVilla_Data\Managed'
foreach ($name in 'UnityEngine.CoreModule','UnityEngine.UI','UnityEngine.UIModule','UnityEngine.InputLegacyModule',
        'UnityEngine.TextRenderingModule','UniRx','Zenject','Zenject-usage','UnityEngine.AnimationModule','Assembly-CSharp') {
    [void][Reflection.Assembly]::LoadFrom("$managed\$name.dll")
}
foreach ($name in 'Mono.Cecil','MonoMod.Utils','MonoMod.RuntimeDetour','0Harmony','BepInEx') {
    [void][Reflection.Assembly]::LoadFrom("$GameRoot\BepInEx\core\$name.dll")
}
$mod = [Reflection.Assembly]::LoadFrom("$PSScriptRoot\..\bin\Release\netstandard2.1\HornyVillaPatches.dll")
$flags = [Reflection.BindingFlags]'Static,NonPublic'
$panel = $mod.GetType('HornyVillaPatches.PanelData', $true)
$allowed = $panel.GetMethod('UnlockedDate', $flags)
foreach ($state in [Enum]::GetValues([GreenT.Merge.Meta.RoomObjects.EntityStatus])) {
    $date = [GreenT.HornyScapes.Dates.Models.Date]::new(1, [GreenT.HornyScapes.Dates.Models.DatePhrase[]]@())
    $date.SetState($state)
    if (!$allowed.Invoke($null,@($date,$true))) { throw 'Claimed Video Date missing' }
    if ($allowed.Invoke($null,@($date,$false)) -ne ($state.ToString() -in 'InProgress','Complete','Rewarded')) {
        throw "Unexpected date visibility for $state"
    }
}
$panelType = $mod.GetType('HornyVillaPatches.VillaPanel', $true)
$tableType = $mod.GetType('HornyVillaPatches.PanelTable', $true)
$optionType = $mod.GetType('HornyVillaPatches.LocalOptions', $true)
$order = $panelType.GetField('Order', $flags).GetValue($null)
$tables = $tableType.GetField('All', $flags).GetValue($null)
$first = $optionType.GetProperty('SelectedTab', $flags).GetValue($null)
if ($order[0] -ne $first -or $tableType.GetField('Name', [Reflection.BindingFlags]'Instance,NonPublic').GetValue($tables[$first]) -ne 'Overview' -or
    ($order.Length -ne $tables.Length) -or (Compare-Object ($order | Sort-Object) (0..($tables.Length-1)))) {
    throw 'Tab order or opening tab is invalid'
}
'Passed date visibility and tab layout checks'

$path = Join-Path $PSScriptRoot '../bin/visibility-test.ini'
try {
    Set-Content -LiteralPath $path -Value 'SelectedTab=Girls','Table.Girls=Level|True|143.5','FastReveals=False'
    $optionType.GetMethod('LoadFrom', $flags).Invoke($null, @([string]$path))
    $optionType.GetMethod('SaveTo', $flags).Invoke($null, @([string]$path))
    $saved = Get-Content -LiteralPath $path
    foreach ($setting in 'SelectedTab=Girls','Table.Girls=Level|True|143.5','FastReveals=False') {
        if ($setting -notin $saved) { throw "Setting did not round-trip. $setting" }
    }
} finally {
    if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path }
}
'Passed preferences round trip'

# Exercise the game's discovery iterator with a gap in a synthetic merge chain.
$controllerType = [GreenT.HornyScapes.MergeCore.CollectionController]
$controller = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject($controllerType)
$catalog = [GreenT.HornyScapes.MergeCore.CollectionController+CollectionMemento]::new()
$chain = [GreenT.HornyScapes.MergeCore.CollectionController+CollectionMemento+CGroup]::new('example')
foreach ($level in 1..4) {
    $key = [Merge.GIKey]::new($level,'example')
    $chain.Items.Add([GreenT.HornyScapes.MergeCore.CollectionController+CollectionMemento+CItem]::new($key,($level -in 1,3)))
}
$catalog.Groups.Add('example',$chain)
$controllerType.GetField('data',[Reflection.BindingFlags]'Instance,NonPublic').SetValue($controller,$catalog)
$discovered = $controller.GetAllOpened() | ForEach-Object { $_.ID }
if (($discovered -join ',') -ne '1,3') { throw 'The chain exposed an undiscovered item' }
'Passed sparse merge-chain discovery'
