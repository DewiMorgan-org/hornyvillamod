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

# Inspect metadata only. These checks run outside Unity and do not patch game methods.
[void][Reflection.Assembly]::LoadFrom("$managed\UnityEngine.dll")
$types = $mod.GetTypes() | Where-Object { !$_.IsNested -and $_.IsDefined([HarmonyLib.HarmonyPatch], $false) }
$methods = [Reflection.BindingFlags]'Public,NonPublic,DeclaredOnly,Static,Instance'
function Get-Target($member, $target, $method) {
    $attr = $member.CustomAttributes | Where-Object { $_.AttributeType.Name -eq 'HarmonyPatch' }
    $signature = $null
    foreach ($a in $attr.ConstructorArguments) {
        if ($a.ArgumentType -eq [type]) { $target = $a.Value }
        if ($a.ArgumentType -eq [string]) { $method = $a.Value }
        if ($a.ArgumentType -eq [type[]]) { $signature = [type[]]@($a.Value | ForEach-Object Value) }
    }
    return @{Target=$target;Method=$method;Signature=$signature}
}
$verified=0
foreach ($t in $types) {
    $primary = Get-Target $t $null $null
    foreach ($m in $t.GetMethods($methods)) {
        if (!$m.IsDefined([HarmonyLib.HarmonyPrefix],$false) -and !$m.IsDefined([HarmonyLib.HarmonyPostfix],$false) -and !$m.IsDefined([HarmonyLib.HarmonyFinalizer],$false)) {continue}
        $hook = Get-Target $m $primary.Target $primary.Method
        if (!$hook.Target) {
            if ($t.Name -eq 'PanelInput') {continue} # Dynamic targets are checked below.
            throw "No target for $($t.Name).$($m.Name)"
        }
        $target = $hook.Target
        $match = if ($null -ne $hook.Signature) { $target.GetMethod($hook.Method, $methods, $null, $hook.Signature, $null) } else {$target.GetMethod($hook.Method, $methods)}
        if (!$match) { throw "Missing method $($target.Name).$($hook.Method)" }
        foreach ($param in $m.GetParameters()) {
            if (!$param.Name.StartsWith('___')) {continue}
            $field = $param.Name.Substring(3)
            $hostType = $target
            while ($hostType -and !$hostType.GetField($field,$methods)) { $hostType = $hostType.BaseType }
            if (!$hostType) {throw "Missing field $($target.Name).$field"}
            $expected = $param.ParameterType
            if ($expected.IsByRef) {$expected = $expected.GetElementType()}
            if ($hostType.GetField($field,$methods).FieldType -ne $expected) {throw "Incorrect field type $($target.Name).$field"}
        }
        $verified++
    }
}
if (!$verified) { throw 'No patches were inspected' }
"Verified $verified patch targets and injected field types"
$flags = [Reflection.BindingFlags]'Static,NonPublic'
$targets = $mod.GetType('HornyVillaPatches.PanelInput',$true).GetMethod('TargetMethods',$flags).Invoke($null,$null)
$names = foreach ($target in $targets) {
    if (!$target) {throw 'Missing input method'}
    $target.DeclaringType.Name + '.' + $target.Name
}
foreach ($name in 'PCNavigation.Update','PCUserInputDetector.Update') {
    if ($name -notin $names) {throw "Missing input target $name"}
}
"Verified $($names.Count) input methods including optional mouse predicates"
