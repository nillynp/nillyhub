param([string]$RepositoryRoot = (Split-Path -Parent $PSScriptRoot), [switch]$Bootstrap)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Release-Signing.ps1')
if (-not $Bootstrap) { throw 'Use Publish-SuiteRelease.ps1 for routine releases. -Bootstrap signs a separately reviewed full inventory.' }
$owner = 'nillynp'
$catalogPath = Join-Path $RepositoryRoot 'catalog.json'
$indexPath = Join-Path $RepositoryRoot 'releases.json'
$catalogText = [IO.File]::ReadAllText($catalogPath, [Text.Encoding]::UTF8)
$catalog = $catalogText | ConvertFrom-Json
$packages = @(@{ repo = 'nillyhub'; prefix = 'NillyHub' }) + @($catalog.apps)
$published = [ordered]@{}
$seen = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)

function Get-GitHubJson([string]$Endpoint, [switch]$AllowMissing) {
    $ErrorActionPreference = 'Continue'
    $result = & gh api $Endpoint 2>&1
    if ($LASTEXITCODE -ne 0) {
        $detail = $result -join "`n"
        if ($AllowMissing -and $detail -match '\(HTTP 404\)') { return $null }
        throw "GitHub API failed for ${Endpoint}: $detail"
    }
    return ($result -join "`n") | ConvertFrom-Json
}

$null = Get-Command gh -ErrorAction Stop
foreach ($package in ($packages | Sort-Object { $_.repo })) {
    $repo = $package.repo
    $prefix = $package.prefix
    if ($repo -cnotmatch '\A[a-z0-9-]{3,40}\z' -or
        $prefix -cnotmatch '\A[A-Za-z0-9-]{3,40}\z') {
        throw "Invalid package registration: $repo / $prefix"
    }
    if (-not $seen.Add($repo)) { throw "Duplicate repository in catalog: $repo" }
    $repository = Get-GitHubJson "repos/$owner/$repo" -AllowMissing
    if (-not $repository -or $repository.visibility -cne 'public' -or
        $repository.full_name -cne "$owner/$repo") {
        Write-Warning "Skipping non-public or unavailable repository: $repo"
        continue
    }
    $release = Get-GitHubJson "repos/$owner/$repo/releases/latest" -AllowMissing
    if (-not $release) { continue }
    $tag = $release.tag_name
    if ($release.draft -ne $false -or $release.prerelease -ne $false -or
        $tag -cnotmatch '\Av[0-9]{1,6}(\.[0-9]{1,6}){1,2}\z') {
        Write-Warning "Skipping non-standard stable release: $repo / $tag"
        continue
    }
    $file = "$prefix-$tag-Portable.zip"
    $asset = @($release.assets | Where-Object { $_.name -ceq $file })
    if ($asset.Count -ne 1 -or $asset[0].state -cne 'uploaded' -or
        $asset[0].browser_download_url -cne "https://github.com/$owner/$repo/releases/download/$tag/$file" -or
        $asset[0].digest -cnotmatch '\Asha256:[0-9a-f]{64}\z' -or
        $asset[0].size -le 0 -or $asset[0].size -gt 32MB) {
        Write-Warning "Skipping missing or unverifiable ZIP: $repo / $file"
        continue
    }
    $published[$repo] = [ordered]@{
        tag = $tag
        sha256 = $asset[0].digest.Substring(7)
        bytes = $asset[0].size
    }
}

if (-not $published.Contains('nillyhub')) { throw 'Refusing to publish an index without a verified Hub release.' }
$json = New-NillySignedIndex $catalogText $published
[IO.File]::WriteAllText($indexPath, $json, [Text.UTF8Encoding]::new($false))
Write-Host "Indexed $($published.Count) public stable releases."
