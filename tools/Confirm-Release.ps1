# Read-only release preflight. Use the accepted PR head, never a moving branch name.
param([Parameter(Mandatory)][int]$Number, [string]$Gh = 'gh')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$repo = 'DewiMorgan/hornyvillamod'
function Read-GitHubJson([string]$path) {
    $json = & $Gh api "repos/$repo/$path"
    if ($LASTEXITCODE) { throw "Could not check $path" }
    $json | ConvertFrom-Json
}
$pr = Read-GitHubJson "pulls/$Number"
$sha = $pr.head.sha
if ($pr.state -ne 'open' -or $pr.draft -or $pr.base.ref -ne 'main' -or $pr.head.repo.full_name -ne $repo -or
    $sha -ne (git -C $root rev-parse HEAD) -or (git -C $root status --porcelain)) {throw 'Check PR, checkout and working tree.'}
$base = (Read-GitHubJson 'git/ref/heads/main').object.sha
git -C $root merge-base --is-ancestor $base $sha
if ($LASTEXITCODE -or !$pr.mergeable) {throw 'Refresh the branch and restage.'}
$approval = Read-GitHubJson "commits/$sha/statuses?per_page=100" | Where-Object context -eq 'human-acceptance' | Select-Object -First 1
$label = '- [x] Accept after testing and review of ' + [char]96 + $sha + [char]96
if ($approval.state -ne 'success' -or $approval.target_url -ne $pr.html_url -or
    $approval.creator.login -ne 'github-actions[bot]' -or $label -notin ($pr.body -split '\r?\n')) {
    throw 'Waiting for owner acceptance of this exact revision.'
}
$runs = (Read-GitHubJson "commits/$sha/check-runs").check_runs
foreach ($name in 'source','codeql') {
    $check = $runs | Where-Object { $_.name -eq $name -and $_.app.slug -eq 'github-actions' } | Sort-Object id -Descending | Select-Object -First 1
    if ($check.conclusion -ne 'success') {throw "Check $name has not passed."}
}
$file = "$root/bin/staged/$sha/HornyVillaPatches.dll"
$hash = (Get-FileHash -LiteralPath $file).Hash
if ($hash -ne (Get-Content -LiteralPath "$file.sha256" -Raw).Trim() -or !$pr.body.Contains($hash)) {throw 'Review the staged artifact digest.'}
"Accepted $repo PR #$Number $sha SHA-256 $hash"
