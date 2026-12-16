# The text of the issue the sync workflow keeps while it needs a hand (scripts/fork-issue.ps1):
#   conflict  upstream's main does not merge by itself; the files are named
#   broken    the merge went cleanly but the merged tree does not build or pass its checks
# Reads the upstream commit and the list of conflicted files from the environment (the
# workflow puts the merge step's outputs there: UPSTREAM_SHORT, UPSTREAM_SUBJECT, CONFLICTS).
# The commands stand indented, not in a fence: Markdown shows both alike.
param(
    [Parameter(Mandatory = $true)][ValidateSet('conflict', 'broken')][string]$Kind,
    [Parameter(Mandatory = $true)][string]$Out
)
$ErrorActionPreference = 'Stop'

$upstream = $env:UPSTREAM_REPOSITORY
if (-not $upstream) { $upstream = 'saxe78/poe2pricer' }
$commit = "$env:UPSTREAM_SHORT $env:UPSTREAM_SUBJECT"
$run = "$env:GITHUB_SERVER_URL/$env:GITHUB_REPOSITORY/actions/runs/$env:GITHUB_RUN_ID"
$commands = @(
    '    git checkout main'
    '    git pull'
    "    git remote add upstream https://github.com/$upstream.git"
    '    git fetch upstream'
    '    git merge upstream/main'
    '    git push'
)

if ($Kind -eq 'conflict') {
    $files = $env:CONFLICTS -split "`n" | Where-Object { $_.Trim() } | ForEach-Object { "- $_" }
    $text = @(
        "Upstream's main moved on, and its merge into this fork's main does not go by itself."
        ''
        "- Upstream commit: $commit"
        "- Run: $run"
        ''
        'Files in conflict:'
        ($files -join "`n")
        ''
        'Nothing was pushed and no release was made; installed copies keep the last fork release. Until this is resolved the fork stays on the upstream release it has.'
        ''
        "Keep upstream's changes and the fork's. The push builds the release, and the next sync run closes this issue."
        ''
    )
}
else {
    $text = @(
        "Upstream's main merged cleanly, but the merged tree does not build or its checks fail: upstream's change broke something of the fork."
        ''
        "- Upstream commit: $commit"
        "- Run: $run"
        ''
        'Nothing was pushed and no release was made; installed copies keep the last fork release.'
        ''
        'Make it build and pass the checks. The push builds the release, and the next sync run closes this issue.'
        ''
    )
}

[IO.File]::WriteAllText((Join-Path $PWD $Out), (($text + $commands) -join "`n") + "`n", [Text.UTF8Encoding]::new($false))
