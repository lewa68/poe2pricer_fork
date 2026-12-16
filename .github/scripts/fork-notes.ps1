# The notes of a fork release: which upstream release it is made from (UPSTREAM_VERSION, set by
# scripts/fork-version.ps1), what the fork changed since the previous fork release (commits whose
# subject begins with "fork:"), and where the run and its checksums are. Written to notes.md
# beside the program.
param(
    [Parameter(Mandatory = $true)][string]$Version
)
$ErrorActionPreference = 'Stop'

$upstream = $env:UPSTREAM_VERSION
if (-not $upstream) { throw 'UPSTREAM_VERSION is not set (scripts/fork-version.ps1 writes it)' }

# The fork release before this one: the highest tag "vX.Y.Z" under this version (upstream's
# old tags are among them; they are lower than every fork release).
$previous = git tag --list 'v*' |
    Where-Object { $_ -match '^v\d+\.\d+\.\d+$' -and [version]($_.TrimStart('v')) -lt [version]$Version } |
    Sort-Object { [version]($_.TrimStart('v')) } |
    Select-Object -Last 1

$since = if ($previous) { $previous } else { "the first fork release, on upstream $upstream" }
$range = if ($previous) { "$previous..HEAD" } else { 'HEAD' }
$changes = git log --format='- %s (%h)' $range | Where-Object { $_ -match '^- fork[: ]' }

$upstreamRepository = $env:UPSTREAM_REPOSITORY
if (-not $upstreamRepository) { $upstreamRepository = 'saxe78/poe2pricer' }

$lines = @(
    "poe2pricer ${Version}: a fork release made from upstream $upstream, with what FORK.md describes.",
    '',
    "- Upstream release: https://github.com/$upstreamRepository/releases/tag/v$upstream",
    "- Upstream changelog: https://github.com/$upstreamRepository/blob/main/CHANGELOG.md",
    "- What this fork adds: [FORK.md](https://github.com/$env:GITHUB_REPOSITORY/blob/main/FORK.md)",
    '',
    "Fork changes since ${since}:"
)
if ($changes) {
    $lines += $changes
}
else {
    $lines += '- nothing beyond the upstream release'
}
$lines += @(
    '',
    "Built by GitHub Actions from commit $env:GITHUB_SHA ($env:GITHUB_SERVER_URL/$env:GITHUB_REPOSITORY/actions/runs/$env:GITHUB_RUN_ID). SHA256 sums in SHA256SUMS.txt and in the log of the run."
)

[IO.File]::WriteAllText((Join-Path $PWD 'notes.md'), ($lines -join "`n") + "`n", [Text.UTF8Encoding]::new($false))
Get-Content notes.md | Write-Host
