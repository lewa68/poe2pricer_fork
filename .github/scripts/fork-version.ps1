# The version of a fork release: upstream's version from Directory.Build.props, and as a
# fourth part the number of this fork's build of it — one more than the highest that is
# tagged already (tags "v<upstream>.<n>", made by the release workflow itself).
# Upstream 1.6.0 gives 1.6.0.1, 1.6.0.2, ...; upstream's next release, 1.6.1, gives 1.6.1.1.
# Every fork build sorts above the upstream release it is made from and below the next one.
$ErrorActionPreference = 'Stop'

$props = Get-Content -Raw Directory.Build.props
$upstream = [regex]::Match($props, '<Version>([^<]+)</Version>').Groups[1].Value
if (-not $upstream) { throw 'No <Version> in Directory.Build.props' }

$highest = 0
foreach ($tag in (git tag --list "v$upstream.*")) {
    if ($tag -match ('^v' + [regex]::Escape($upstream) + '\.(\d+)$')) {
        $highest = [Math]::Max($highest, [int]$Matches[1])
    }
}

$version = "$upstream.$($highest + 1)"
Write-Host "Upstream $upstream, fork build $($highest + 1): $version"
"FORK_VERSION=$version" >> $env:GITHUB_ENV
