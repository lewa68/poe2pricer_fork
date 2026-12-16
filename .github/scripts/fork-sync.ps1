# Brings upstream's main into this fork's main, in the checkout of the sync workflow:
#   state=none       every upstream commit is in already; nothing to merge
#   state=merged     the merge went cleanly (the caller builds it and pushes it)
#   state=conflict   the merge has conflicts; it is undone here, and "conflicts" names the files
# push=true when the checkout holds commits that origin/main lacks (a merge, or the keepalive
# commit) and is to be pushed.
# Upstream: the subject of upstream's newest commit.
$ErrorActionPreference = 'Stop'

$upstream = $env:UPSTREAM_REPOSITORY
if (-not $upstream) { throw 'UPSTREAM_REPOSITORY is not set' }
# UPSTREAM_URL: another address for the same repository (a local clone, to try the script).
$url = if ($env:UPSTREAM_URL) { $env:UPSTREAM_URL } else { "https://github.com/$upstream.git" }

$null = git remote add upstream $url
$null = git fetch --no-tags upstream main
if ($LASTEXITCODE) { throw 'upstream/main could not be fetched' }

# GitHub switches a repository's schedules off after 60 days without a push. A commit with
# nothing in it, in good time before, keeps them on; "[skip ci]" keeps it from making a release.
$last = [int](git log -1 --format=%ct origin/main)
$age = [DateTimeOffset]::UtcNow.ToUnixTimeSeconds() - $last
if ($age -gt 45 * 24 * 3600) {
    git commit --allow-empty -m '[skip ci] fork: keepalive: a push now and then keeps GitHub running the schedules'
    if ($LASTEXITCODE) { throw 'the keepalive commit failed' }
    Write-Host 'Keepalive commit made (no push for 45 days).'
}

$subject = git log -1 --format=%s upstream/main
$short = git log -1 --format=%h upstream/main

git merge-base --is-ancestor upstream/main HEAD
if ($LASTEXITCODE -eq 0) {
    Write-Host "Upstream/main ($short) is in already: nothing to merge."
    "state=none" >> $env:GITHUB_OUTPUT
} else {
    git merge --no-ff --no-edit -m "fork: merge upstream ${short}: $subject" upstream/main | Out-Host
    if ($LASTEXITCODE) {
        $conflicts = @(git diff --name-only --diff-filter=U)
        git merge --abort
        Write-Host "The merge has conflicts in $($conflicts.Count) file(s); it is undone."
        "state=conflict" >> $env:GITHUB_OUTPUT
        "conflicts<<EOF`n$($conflicts -join "`n")`nEOF" >> $env:GITHUB_OUTPUT
    } else {
        Write-Host "Upstream/main merged cleanly."
        "state=merged" >> $env:GITHUB_OUTPUT
    }
}

$ahead = @(git log origin/main..HEAD --oneline)
if ($ahead.Count -gt 0) { "push=true" >> $env:GITHUB_OUTPUT }
"upstream=$subject" >> $env:GITHUB_OUTPUT
"upstream-short=$short" >> $env:GITHUB_OUTPUT
