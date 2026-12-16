# The version of a fork release: upstream's version from Directory.Build.props with the last
# part one higher than upstream's last part and than the last fork release of the same
# major.minor (tags "vX.Y.Z", made by the release workflow itself). Velopack's packer takes
# three numbers only, so the fork's build number is the last of the three.
# Upstream 1.6.0 gives 1.6.1, then 1.6.2; upstream's next release, 1.6.1, gives 1.6.3 - above
# the fork's 1.6.2 and above upstream's own 1.6.1; a later upstream release, 1.7.0, gives 1.7.1.
# Every fork build sorts above the upstream release it is made from and above the fork build
# before it.
$ErrorActionPreference = 'Stop'

$props = Get-Content -Raw Directory.Build.props
$match = [regex]::Match($props, '<Version>(\d+)\.(\d+)\.(\d+)</Version>')
if (-not $match.Success) { throw 'No <Version>Major.Minor.Patch</Version> in Directory.Build.props' }
$major = $match.Groups[1].Value
$minor = $match.Groups[2].Value
$patch = [int]$match.Groups[3].Value
$prefix = "v$major.$minor."

$highest = -1
foreach ($tag in (git tag --list "$prefix*")) {
    if ($tag -match ('^' + [regex]::Escape($prefix) + '(\d+)$')) {
        $highest = [Math]::Max($highest, [int]$Matches[1])
    }
}

$build = [Math]::Max($patch, $highest) + 1
$version = "$major.$minor.$build"
Write-Host "Upstream $major.$minor.$patch, highest release tagged $prefix$highest, fork build: $version"
"FORK_VERSION=$version" >> $env:GITHUB_ENV
"UPSTREAM_VERSION=$major.$minor.$patch" >> $env:GITHUB_ENV
