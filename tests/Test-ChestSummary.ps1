# Run in a fresh PowerShell process after a Release build. No game instance or save is used.
param([Parameter(Mandatory)][string]$GameRoot)
$ErrorActionPreference = 'Stop'
$managed = Join-Path $GameRoot 'HornyVilla_Data\Managed'
foreach ($name in 'UnityEngine','UnityEngine.CoreModule','UnityEngine.UI','UnityEngine.UIModule','UnityEngine.InputLegacyModule',
        'UnityEngine.TextRenderingModule','UniRx','Zenject','Zenject-usage','UnityEngine.AnimationModule','Assembly-CSharp') {
    [void][Reflection.Assembly]::LoadFrom("$managed\$name.dll")
}
foreach ($name in 'Mono.Cecil','MonoMod.Utils','MonoMod.RuntimeDetour','0Harmony','BepInEx') {
    [void][Reflection.Assembly]::LoadFrom("$GameRoot\BepInEx\core\$name.dll")
}
$mod = [Reflection.Assembly]::LoadFrom("$PSScriptRoot\..\bin\Release\netstandard2.1\HornyVillaPatches.dll")
$flags = [Reflection.BindingFlags]'Static,NonPublic'
$props = [Reflection.BindingFlags]'NonPublic,Instance'
function New-TestNode([Type]$kind) {
    [Runtime.Serialization.FormatterServices]::GetUninitializedObject($kind)
}

$rw = [StripClub.UI.Rewards.RewardsWindow]
$split = $rw.GetMethod('SetContentToShow', $props)
$show = $rw.GetField('_showContent', $props)
$rest = $rw.GetField('_storedContent', $props)
$boxField = [StripClub.Model.LootboxLinkedContent].GetField('<Lootbox>k__BackingField', $props)
$contentField = [GreenT.HornyScapes.Lootboxes.Lootbox].GetField('_preopenedContent', $props)
$patch = $mod.GetType('HornyVillaPatches.SkipTenPatch', $true)
$test = $patch.GetMethod('IsBatch', $flags)
$run = $patch.GetMethod('ProcessPages', $flags)
$render = $patch.GetMethod('RenderPages', $flags)
$option = $mod.GetType('HornyVillaPatches.LocalOptions').GetProperty('SkipTen', $flags)
if (!$option.GetValue($null)) { throw 'Quick chest summary should default to on' }

function Test-BatchSplit([int[]]$counts, [switch]$Interrupt, [int]$FailDrawing = 0, [switch]$CloseEarly, [switch]$CloseBeforeFirst) {
    $win = New-TestNode $rw
    $head = $null
    $expected = [Collections.Generic.List[StripClub.Model.LinkedContent]]::new()
    foreach ($size in $counts) {
        $box = New-TestNode ([StripClub.Model.LootboxLinkedContent])
        $loot = New-TestNode ([GreenT.HornyScapes.Lootboxes.Lootbox])
        $boxField.SetValue($box, $loot)
        $contents = $null
        for ($n = 0; $n -lt $size; $n++) {
            $reward = New-TestNode ([StripClub.Model.CardLinkedContent])
            if ($null -eq $contents) { $contents = $reward } else { $contents.Insert($reward) }
            $expected.Add($reward)
        }
        $contentField.SetValue($loot, $contents)
        if ($null -eq $head) { $head = $box } else { $head.Insert($box) }
    }

    $result = @{
        Calls = 0; Items = 0; Drawn = 0; RenderedItems = 0
        Mismatch = $false; Simulated = $false
    }
    $applied = [Collections.Generic.List[Collections.Generic.List[StripClub.Model.LinkedContent]]]::new()
    $active = [Func[bool]]{ !$CloseBeforeFirst -and (!$CloseEarly -or $result.Calls -lt 1) }
    $advance = [Action[StripClub.Model.LinkedContent]]{
        param($next)
        $split.Invoke($win, @($next, 10))
    }
    $apply = [Action[StripClub.UI.Rewards.RewardsWindow]]{
        param($target)
        $result.Calls++
        if (!$Interrupt) { $show.SetValue($target, $null) }
    }
    $append = [Action[int,Collections.Generic.List[StripClub.Model.LinkedContent]]]{
        param($page, $drops)
        $result.Drawn++
        # RenderPages catches callback errors, so record failures for the caller.
        if ($page -ne $result.Drawn -or $page -gt $applied.Count -or
            $drops.Count -ne $applied[$page - 1].Count) { $result.Mismatch = $true }
        foreach ($item in $drops) {
            if (![object]::ReferenceEquals($item, $expected[$result.RenderedItems])) { $result.Mismatch = $true }
            $result.RenderedItems++
        }
        if ($page -eq $FailDrawing) {
            $result.Simulated = $true
            throw 'Simulated UI failure'
        }
    }
    $advance.Invoke($head)
    $shouldRun = $counts.Length -gt 1 -or $counts[0] -eq 10
    if ($test.Invoke($null, @($show.GetValue($win).Count(), $true, $rest.GetValue($win))) -ne $shouldRun) {
        throw 'Wrong trigger decision'
    }
    if (!$shouldRun) { return 'Single chest kept its normal reveal' }
    $pending = $rest.GetValue($win)
    try { $complete = $run.Invoke($null, @($win, $apply, $advance, $active, $applied)) }
    catch {
        if ($Interrupt -and $result.Calls -eq 1 -and !$applied.Count -and
            $null -ne $pending -and [object]::ReferenceEquals($pending, $rest.GetValue($win)) -and
            $_.Exception.GetBaseException().Message -match 'did not finish') { return 'Stopped without retry' }
        throw
    }
    if ($CloseBeforeFirst) {
        if ($complete -or $result.Calls -or $applied.Count -or
            ![object]::ReferenceEquals($pending, $rest.GetValue($win))) { throw 'Processed a cancelled batch' }
        return 'Stopped before first award'
    }
    if ($CloseEarly) {
        if ($complete -or $result.Calls -ne 1 -or $applied.Count -ne 1) {throw 'Continued after host closed'}
        return 'Stopped on host cancellation'
    }
    foreach ($drops in $applied) {
        foreach ($item in $drops) {
            if (![object]::ReferenceEquals($item, $expected[$result.Items])) { throw 'Incorrect drop order' }
            $result.Items++
        }
    }
    if ($Interrupt -or !$complete -or $result.Items -ne $expected.Count -or $result.Calls -ne $applied.Count) {
        throw 'Incomplete or repeated batch'
    }
    $rendered = $render.Invoke($null, @($applied, $append))
    if ($result.Mismatch -or $result.RenderedItems -ne $expected.Count -or $result.Simulated -ne ($FailDrawing -gt 0)) {
        throw 'Wrong rendered page, drop sequence or simulated failure'
    }
    if ($rendered -ne ($FailDrawing -eq 0) -or $result.Drawn -ne $applied.Count -or $result.Calls -ne $applied.Count) {
        throw 'Drawing failed to report an error, skipped a later page or repeated a reward'
    }
    if ($FailDrawing) {return "All rewards applied once despite simulated UI failure on page $FailDrawing"}
    "Verified $($counts.Length) chests, $($result.Calls) pages, $($result.Items) drops in order"
}

Test-BatchSplit @(3)
Test-BatchSplit @(10)
Test-BatchSplit @(3,3,3,3,3,3,3,3,3,3)
Test-BatchSplit @(1,6,2,3,4,10,1,9,4,1)
Test-BatchSplit @(1,1)
Test-BatchSplit @(12,3,5)
Test-BatchSplit @(2,3) -Interrupt
Test-BatchSplit @(2,3) -CloseBeforeFirst
Test-BatchSplit @(2,3) -CloseEarly
foreach ($page in 1,5,10) { Test-BatchSplit @(3,3,3,3,3,3,3,3,3,3) -FailDrawing $page }
$option.SetValue($null, $false)
if ($test.Invoke($null, @(10, $true, $null))) { throw 'Disabled option triggered' }
