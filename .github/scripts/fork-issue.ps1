# Tells of a sync that needs a hand: one open issue with the label upstream-sync, its text
# brought up to date with each run (a new comment each run would be a flood, four times a day).
param(
    [Parameter(Mandatory = $true)][string]$Title,
    [Parameter(Mandatory = $true)][string]$BodyFile
)
$ErrorActionPreference = 'Stop'

$label = 'upstream-sync'
$null = gh label create $label --color D93F0B --description 'The automatic sync with upstream needs a hand' 2>$null

$open = gh issue list --label $label --state open --json number --jq '.[0].number'
if ($open) {
    gh issue edit $open --title $Title --body-file $BodyFile
    if ($LASTEXITCODE) { exit $LASTEXITCODE }
    Write-Host "Issue #$open brought up to date."
} else {
    gh issue create --title $Title --label $label --body-file $BodyFile
    if ($LASTEXITCODE) { exit $LASTEXITCODE }
}
