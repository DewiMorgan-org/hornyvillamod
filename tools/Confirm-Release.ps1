# Read-only release preflight. Use the accepted PR head, never a moving branch name.
param([Parameter(Mandatory)][int]$Number, [string]$Gh = 'gh')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$repo = 'DewiMorgan-org/hornyvillamod'
function Read-GitHubJson([string]$path) {
    $json = & $Gh api "repos/$repo/$path"
    if ($LASTEXITCODE) { throw "Could not check $path" }
    $json | ConvertFrom-Json
}
$pr = Read-GitHubJson "pulls/$Number"
$sha = $pr.head.sha
$localHead = git -C $root rev-parse HEAD
if ($LASTEXITCODE -or $localHead -ne $sha) {throw 'Check the staged revision.'}
$changes = git -C $root status --porcelain
if ($LASTEXITCODE -or $changes) {throw 'Cannot confirm a clean working tree.'}
if ($pr.state -ne 'open' -or $pr.draft -or $pr.base.ref -ne 'main' -or $pr.head.repo.full_name -ne $repo) {
    throw 'Check the pull request.'
}
$base = (Read-GitHubJson 'git/ref/heads/main').object.sha
git -C $root merge-base --is-ancestor $base $sha
if ($LASTEXITCODE -or !$pr.mergeable) {throw 'Refresh the branch and restage.'}
$file = "$root/bin/staged/$sha/HornyVillaPatches.dll"
$hash = (Get-FileHash -LiteralPath $file).Hash
if ($hash -ne (Get-Content -LiteralPath "$file.sha256" -Raw).Trim()) {throw 'Review the staged artifact digest.'}
$digest = '**DLL SHA-256** ' + [char]96 + $hash + [char]96
$lines = @(($pr.body -split '\r?\n').Trim() | Where-Object { $_.StartsWith('**DLL SHA-256**') })
if ($lines.Count -ne 1 -or $lines[0] -cne $digest) {throw 'Check the published candidate hash.'}

# GitHub returns reviews in chronological order. Comments do not change a decision.
$pages = & $Gh api --paginate --slurp "repos/$repo/pulls/$Number/reviews?per_page=100"
if ($LASTEXITCODE) {throw 'Cannot verify pull request reviews.'}
$latest = @{}
foreach ($page in ($pages | ConvertFrom-Json -NoEnumerate)) {
    foreach ($review in $page) {
        if ($review.state -in 'APPROVED','CHANGES_REQUESTED','DISMISSED' -and $review.user.login) {
            $latest[$review.user.login] = $review
        }
    }
}
$headCommit = Read-GitHubJson "commits/$sha"
$contributors = @($pr.user.login, $headCommit.author.login, $headCommit.committer.login)
$approved = $false
foreach ($login in $latest.Keys) {
    $review = $latest[$login]
    if ($review.state -eq 'DISMISSED' -or $review.user.type -ne 'User' -or $login -in $contributors) {continue}
    $access = Read-GitHubJson "collaborators/$login/permission"
    if ($access.permission -notin 'write','admin','maintain') {continue}
    if ($review.state -eq 'CHANGES_REQUESTED') {throw "Outstanding review by $login."}
    if ($review.state -eq 'APPROVED' -and $review.commit_id -eq $sha) {$approved = $true}
}
if (!$approved) {throw 'Waiting for independent GitHub approval of this revision.'}
$runs = (Read-GitHubJson "commits/$sha/check-runs").check_runs
foreach ($name in 'source','codeql') {
    $check = $runs | Where-Object { $_.name -eq $name -and $_.app.slug -eq 'github-actions' } | Sort-Object id -Descending | Select-Object -First 1
    if ($check.conclusion -ne 'success') {throw "Check $name has not passed."}
}
"Accepted $repo PR #$Number $sha SHA-256 $hash"
