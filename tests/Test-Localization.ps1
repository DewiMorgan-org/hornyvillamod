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
$ui = $mod.GetType('HornyVillaPatches.UiText', $true)
$select = $ui.GetMethod('Select', $flags)
$lookup = $ui.GetMethod('T', $flags)
$tables = $mod.GetType('HornyVillaPatches.PanelTable', $true).GetField('All', $flags).GetValue($null)
$instance = [Reflection.BindingFlags]'Instance,NonPublic'
# Read only the first row of each export. The Girls data rows require a running game.
$dataType = $mod.GetType('HornyVillaPatches.PanelData', $true)
$reader = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject($dataType)
$export = $dataType.GetMethod('Export', $instance)
function Get-CsvHeading([int]$tab) {
    $sequence = $export.Invoke($reader, @($tab, $null))
    return [Linq.Enumerable]::First[string[]]($sequence) -join ','
}
$english = for ($i = 0; $i -lt $tables.Length; $i++) { Get-CsvHeading $i }
if (!$english[4].StartsWith('#,Character name,Current Skin,')) {throw 'Unexpected Girls CSV schema'}
$girls = $tables[4]
$restore = $girls.GetType().GetMethod('Restore', $instance)
$preference = $girls.GetType().GetProperty('Preference', $instance)
$selection = $mod.GetType('HornyVillaPatches.LocalOptions').GetProperty('SelectedTab', $flags)
$selection.SetValue($null, 4)
$restore.Invoke($girls, @('Level|True|143.5'))
$rowType = $mod.GetType('HornyVillaPatches.PanelData+Row', $true)
$ranks = foreach ($key in [Enum]::GetNames([StripClub.Model.Cards.Rarity])) {
    $row = $rowType.GetConstructors($instance)[0].Invoke(@('Example', '', '', '', $null))
    $rowType.GetMethod('Fields', $instance).Invoke($row, (, [object[]]@(1,$key)))
}
$compare = $girls.GetType().GetMethod('Compare')
$natural = $girls.GetType().GetMethod('CompareText', $flags)
foreach ($case in @(
    @('Room 2', 'Room 10', -1),
    @('Item 01-007', 'Item 1-7', 0),
    @('Story 0', 'Story 000', 0),
    @('Room 01B', 'room 1a', 1),
    @('ID 100000000000000000000', 'ID 99999999999999999999', 1)
)) {
    $a, $b, $expected = $case
    if ([Math]::Sign($natural.Invoke($null, @($a, $b))) -ne $expected -or
        [Math]::Sign($natural.Invoke($null, @($b, $a))) -ne -$expected) { throw "Unexpected order for $a and $b" }
}
$keys = $null
foreach ($code in 'fr','de','es','it','pt','tr','pl','ru','zh','zh-TW') {
    $select.Invoke($null, @($code))
    $words = $ui.GetField('words', $flags).GetValue($null)
    if ($words.Count -lt 164 -or $words['Overview'] -eq 'Overview') {throw "Language pack unavailable for $code"}
    if ($keys -and (Compare-Object $keys @($words.Keys))) {throw "Different translation keys for $code"}
    $keys = @($words.Keys)
    $restore.Invoke($girls, @('Rank|False|0'))
    for ($r = 1; $r -lt $ranks.Length; $r++) {
        if ($compare.Invoke($girls, @($ranks[$r-1], $ranks[$r])) -ge 0) {throw "$code rank order changed"}
    }
    $restore.Invoke($girls, @('Level|True|143.5'))
    for ($i = 0; $i -lt $tables.Length; $i++) {
        if ((Get-CsvHeading $i) -cne $english[$i]) {throw "$code changed the CSV header on tab $i"}
        $columns = $tables[$i].GetType().GetField('Columns', $instance).GetValue($tables[$i])
        foreach ($column in $columns) {
            $title = $column.GetType().GetField('Title', $instance).GetValue($column)
            if ($title -notin '#','ID' -and !$words.ContainsKey($title)) {throw "$code missing heading $title"}
        }
    }
    foreach ($term in $keys) {
        if ([string]::IsNullOrWhiteSpace($words[$term]) -or $words[$term].Contains([char]0xfffd)) {throw "$code missing $term"}
    }
    if ($preference.GetValue($girls) -ne 'Level|True|143.5' -or $selection.GetValue($null) -ne 4) { throw 'Language changed preferences' }
}
foreach ($alias in @{'German'='de';'ZH-HANS-TW'='zh-TW';'ZH-HANS-CN'='zh';'Portuguese'='pt';'es-419'='es';'unknown'='en'}.GetEnumerator()) {
    $select.Invoke($null, @($alias.Key))
    if ($ui.GetProperty('Language', $flags).GetValue($null) -ne $alias.Value) {throw $alias.Key}
    if ($lookup.Invoke($null,@('unmapped')) -ne 'unmapped') {throw 'Missing fallback'}
}
$select.Invoke($null,@('English'))
if ($lookup.Invoke($null,@('Overview')) -ne 'Overview') {throw 'English fallback'}
"Passed embedded translation, heading, CSV and preference checks ($($keys.Count) labels per language)"

$panelType = $mod.GetType('HornyVillaPatches.VillaPanel',$true)
$csv = $panelType.GetMethod('CsvField', $flags)
$originalCulture = [Globalization.CultureInfo]::CurrentCulture
foreach ($c in 'en-US','de-DE','fr-FR','tr-TR','zh-TW','ru-RU') {
    [Globalization.CultureInfo]::CurrentCulture = $c
    foreach ($cell in ('=1+1', '   =100/2', '@Sample', '+SUM(1)', '-SUM(1)', "`t=1", "`n@Text", "`r`n-1+2")) {
        $result = $csv.Invoke($null,@($cell))
        if (!$result.StartsWith([string][char]34+[char]39)) {throw "$c formula character escaping"}
    }
    foreach ($cell in 'hello','汉字','"quote"','-78','+100',"line1,`nline2") {
        $result = $csv.Invoke($null,@($cell))
        if ($result -cne ('"'+$cell.Replace('"','""')+'"')) {throw "$c CSV quoting"}
    }
}
'Passed CSV quoting and leading formula markers in six cultures'
[Globalization.CultureInfo]::CurrentCulture = $originalCulture
