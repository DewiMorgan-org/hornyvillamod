# Build with the .NET SDK compiler and Windows' .NET Framework libraries.
param([string]$TestDownloads)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$lib = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$sdk = (dotnet --list-sdks | Select-Object -Last 1)
if ($sdk -notmatch '^(\S+) \[(.+)\]$') { throw 'Install the .NET SDK.' }
$csc = Join-Path $Matches[2] "$($Matches[1])\Roslyn\bincore\csc.dll"
$dll = Join-Path $root 'bin\Release\netstandard2.1\HornyVillaPatches.dll'
if (!(Test-Path -LiteralPath $dll)) { throw 'Build the Release plugin first.' }
$refs = foreach ($name in 'mscorlib','System','System.Core','System.Windows.Forms','System.Drawing','System.IO.Compression','System.Net.Http','Microsoft.CSharp') {
    "/reference:$lib\$name.dll"
}
$target = Join-Path $root 'bin\Release\VillaToolsSetup.exe'
$kind = '/target:winexe'
$entry = 'Window.cs'
if ($TestDownloads) {
    $target = Join-Path $root 'bin\Release\SetupTests.exe'
    $kind = '/target:exe'
    $entry = 'Checks.cs'
}
dotnet $csc /nologo /nostdlib /noconfig /platform:x64 /deterministic /optimize+ $kind "/out:$target" "/resource:$dll,VillaTools.dll" $refs "$PSScriptRoot\Steam.cs" "$PSScriptRoot\Install.cs" "$PSScriptRoot\$entry"
if ($LASTEXITCODE) { throw 'Setup compilation failed' }
if ($TestDownloads) {
    & $target $TestDownloads
    if ($LASTEXITCODE) { throw 'Setup tests failed' }
}
Get-FileHash -LiteralPath $target
