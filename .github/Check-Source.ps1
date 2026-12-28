# A source-only check for machines without a game installation.
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot)
$files = git -c core.quotepath=false ls-files
if ($LASTEXITCODE -or !$files) { throw 'Expected a Git checkout' }
# Catch bundled media and binary payloads. Review provenance separately.
$utf8 = [Text.UTF8Encoding]::new($false, $true)
foreach ($file in $files) {
    if ($file -match '\.(png|jpe?g|gif|bmp|webp|svgz?|avif|ico|psd|mp[34]|wav|ogg|flac|webm|mov|ttf|otf|woff2?|atlas|skel|bundle|assets|unitypackage|fbx|glb)$') {
        throw "Keep media and game assets out of the repository: $file"
    }
    $text = $utf8.GetString([IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $file)))
    if ($text.Contains([char]0) -or $text.StartsWith('version https://git-lfs.github.com/spec/v1') -or
        $text -match 'data:[^,\s]{1,150};base64,') {
        throw "Check for bundled content in $file"
    }
    if ($file -match '\.(dll|exe|zip|pdb|log|ini|csv|props|nupkg|sarif)$|(^|/)(bin|obj|Lib)/') {
        throw "Local or generated file tracked in Git: $file"
    }
    if ($file.EndsWith('.cs')) {
        $tree = [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText([IO.File]::ReadAllText((Resolve-Path -LiteralPath $file)))
        foreach ($diagnostic in $tree.GetDiagnostics()) {
            if ($diagnostic.Severity -eq 'Error') { throw "$file $diagnostic" }
        }
    }
    if ($file.EndsWith('.ps1')) {
        $errors = $null
        [void][Management.Automation.Language.Parser]::ParseFile((Resolve-Path -LiteralPath $file), [ref]$null, [ref]$errors)
        if ($errors) { throw "$file $errors" }
    }
}
[xml]$project = Get-Content ./HornyVillaPatches.csproj -Raw
$version = $project.SelectSingleNode('/Project/PropertyGroup/Version').InnerText
if (!(Get-Content ./Plugin.cs -Raw).Contains('"Villa Tools", "' + $version + '"')) { throw 'Plugin and project versions differ' }
$baseline = $null
foreach ($code in 'de','es','fr','it','pl','pt','ru','tr','zh','zh-TW') {
    $keys = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    foreach ($line in Get-Content -LiteralPath "Translations/$code.txt" -Encoding utf8) {
        $key, $value = $line -split '=', 2
        if (!$key -or [string]::IsNullOrWhiteSpace($value) -or !$keys.Add($key)) { throw "Invalid or duplicate key in $code ($key)" }
    }
    if (!$keys.Count) { throw "Empty translation $code" }
    if ($null -eq $baseline) { $baseline = $keys }
    if (!$keys.SetEquals($baseline)) { throw "Inconsistent translation keys in $code" }
}
"Checked source syntax, release metadata, tracked files and $($baseline.Count) keys in each translation."
