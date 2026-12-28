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
$copy = $panel.GetMethod('ReplayCopy', $flags)
$phrase = [GreenT.HornyScapes.Dates.Models.DatePhrase]::new(
    10, 2, $false, [int[,]]::new(1,1), 7, @('bg'), @('music'), @('fx'), $true, 'Text', 'Speaker')
$phrase.Complete()
$date = [GreenT.HornyScapes.Dates.Models.Date]::new(42, [GreenT.HornyScapes.Dates.Models.DatePhrase[]]@($phrase))
$date.SetDateNumber(3)
$date.SetState([GreenT.Merge.Meta.RoomObjects.EntityStatus]::Complete)
$replay = $copy.Invoke($null, @($date))
$step = $replay.Steps.Dequeue()
if ($replay.ID -ne 42 -or $replay.DateNumber -ne 3 -or $step.ID -ne 10 -or
    $step.Step -ne 2 -or $step.CharacterID -ne 7 -or $step.Text -ne 'Text' -or
    $step.BackgroundIds[0] -ne 'bg' -or $step.SoundEffectKeys[0] -ne 'fx') { throw 'Lost playback data' }
$step.Uncomplete()
$replay.SetState([GreenT.Merge.Meta.RoomObjects.EntityStatus]::Rewarded)
if ($date.State.Value.ToString() -ne 'Complete' -or !$phrase.IsComplete -or $date.Steps.Count -ne 1) {
    throw 'Playback changed original date or dialogue'
}
'Passed replay copy and completion isolation'
