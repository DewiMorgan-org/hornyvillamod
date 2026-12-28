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
$approval = Read-GitHubJson "commits/$sha/statuses?per_page=100" | Where-Object context -eq 'human-acceptance' | Select-Object -First 1
if ($approval.state -ne 'success' -or $approval.target_url -ne $pr.html_url -or
    $approval.creator.login -ne 'github-actions[bot]' -or $approval.description -cne "PR #$Number accepted DLL $hash") {
    throw 'Waiting for owner acceptance of this exact revision and DLL.'
}
# Verify the owner's actual checkbox edit independently of the status writer.
$owner, $project = $repo.Split('/')
$query = 'query($owner:String!, $repo:String!, $number:Int!){repository(owner:$owner,name:$repo){pullRequest(number:$number){headRefOid body userContentEdits(first:2){nodes{editor{login} diff}}}}}'
$data = & $Gh api graphql -f "query=$query" -f "owner=$owner" -f "repo=$project" -F "number=$Number"
if ($LASTEXITCODE) {throw 'Cannot verify the owner edit.'}
$live = ($data | ConvertFrom-Json).data.repository.pullRequest
$edits = $live.userContentEdits.nodes
if ($live.headRefOid -ne $sha -or $edits.Count -ne 2 -or $edits[0].editor.login -ne $owner -or
    $edits[0].diff -cne $live.body) {throw 'Missing owner edit on the current PR.'}
$label = 'Accept after testing and review of ' + [char]96 + $sha + [char]96
$digest = '**DLL SHA-256** ' + [char]96 + $hash + [char]96
foreach ($i in 0,1) {
    $lines = ($edits[$i].diff -split '\r?\n').Trim()
    $votes = @($lines | Where-Object { $_.EndsWith($label) })
    $hashes = @($lines | Where-Object { $_.StartsWith('**DLL SHA-256**') })
    $expected = if ($i -eq 0) { "- [x] $label" } else { "- [ ] $label" }
    if ($votes.Count -ne 1 -or $votes[0] -ne $expected -or $hashes.Count -ne 1 -or $hashes[0] -cne $digest) {
        throw 'Review the checkbox transition and tested DLL hash.'
    }
}
$runs = (Read-GitHubJson "commits/$sha/check-runs").check_runs
foreach ($name in 'source','codeql') {
    $check = $runs | Where-Object { $_.name -eq $name -and $_.app.slug -eq 'github-actions' } | Sort-Object id -Descending | Select-Object -First 1
    if ($check.conclusion -ne 'success') {throw "Check $name has not passed."}
}
"Accepted $repo PR #$Number $sha SHA-256 $hash"
