# A source-only check for machines without a game installation.
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot)
$files = git ls-files
if ($LASTEXITCODE -or !$files) { throw 'Expected a Git checkout' }
foreach ($file in $files) {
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
