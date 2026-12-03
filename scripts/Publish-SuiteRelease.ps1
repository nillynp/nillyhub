param(
    [Parameter(Mandatory = $true)][ValidatePattern('\A[a-z0-9-]{3,40}\z')][string]$Repo,
    [Parameter(Mandatory = $true)][ValidatePattern('\Av[0-9]{1,6}(\.[0-9]{1,6}){1,2}\z')][string]$Tag,
    [Parameter(Mandatory = $true)][string]$Zip,
    [Parameter(Mandatory = $true)][ValidateNotNullOrEmpty()][string]$Notes,
    [switch]$CheckOnly
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Portable-Package.ps1')
. (Join-Path $PSScriptRoot 'Release-Signing.ps1')
$owner = 'nillynp'
$target = "$owner/$Repo"

function Get-ApiJson([string]$Endpoint, [switch]$AllowMissing) {
    # Windows PowerShell wraps gh's redirected stderr in an error record. Inspect the exit code ourselves.
    $ErrorActionPreference = 'Continue'
    $result = & gh api $Endpoint 2>&1
    if ($LASTEXITCODE -ne 0) {
        $detail = $result -join ' '
        if ($AllowMissing -and $detail -match '\(HTTP 404\)') { return $null }
        throw "GitHub API request failed for ${Endpoint}: $detail"
    }
    return ($result -join "`n") | ConvertFrom-Json
}

$null = Get-Command gh -ErrorAction Stop
if ((Get-ApiJson 'user').login -cne $owner) { throw "Sign in to GitHub CLI as $owner." }
if ($Tag -cnotmatch '\Av[0-9]{1,6}(\.[0-9]{1,6}){1,2}\z' -or
    $Repo -cnotmatch '\A[a-z0-9-]{3,40}\z') { throw 'Use the exact lower-case repository name and stable release tag.' }

$source = Get-ApiJson "repos/$target"
if ($source.visibility -cne 'public' -or $source.full_name -cne $target) {
    throw 'Only public Nilly download repositories may be published.'
}
$catalogFile = Get-ApiJson "repos/$owner/nillyhub/contents/catalog.json?ref=main"
$remoteCatalog = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($catalogFile.content)).TrimStart([char]0xFEFF)
$localCatalog = [IO.File]::ReadAllText((Join-Path (Split-Path -Parent $PSScriptRoot) 'catalog.json'), [Text.Encoding]::UTF8)
if ((Get-NillyCatalogHash $remoteCatalog) -cne (Get-NillyCatalogHash $localCatalog)) {
    throw 'Review catalog.json in your trusted checkout and make sure it matches GitHub before signing.'
}
$catalog = $localCatalog | ConvertFrom-Json
$registered = if ($Repo -ceq 'nillyhub') {
    @([pscustomobject]@{ name = 'NillyHub'; prefix = 'NillyHub'; launch = 'NillyHub.exe' })
} else {
    @($catalog.apps | Where-Object { $_.repo -ceq $Repo })
}
$registered = @($registered)
if ($registered.Count -ne 1 -or $registered[0].prefix -cnotmatch '\A[A-Za-z0-9-]{3,40}\z') {
    throw "Register $target once in the public NillyHub catalog before publishing."
}

$file = Get-Item -LiteralPath $Zip
$name = "$($registered[0].prefix)-$Tag-Portable.zip"
if ($file.PSIsContainer -or $file.Name -cne $name -or $file.Length -le 0 -or $file.Length -gt 32MB) {
    throw "Expected a non-empty $name of at most 32 MB."
}
Assert-NillyPortablePackage -Path $file.FullName -Repo $Repo -Launcher $registered[0].launch
if (-not $CheckOnly) {
    # Check before publishing any immutable asset; the catalog must be signable.
    $signer = Open-NillyReleaseSigner
    $signer.Dispose()
}
$digest = 'sha256:' + (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
$release = Get-ApiJson "repos/$target/releases/tags/$Tag" -AllowMissing
if (-not $release) {
    if ($CheckOnly) {
        Write-Host "$target $Tag can be published with $name ($digest)."
        return
    }
    $scratch = Join-Path ([IO.Path]::GetTempPath()) ('nillyhub-checksum-' + [Guid]::NewGuid().ToString('N'))
    $null = New-Item -ItemType Directory -Path $scratch
    try {
        $checksumName = if ($Repo -ceq 'nillyhub') { 'SHA256SUMS_hub.txt' } else { 'SHA256SUMS.txt' }
        $checksum = Join-Path $scratch $checksumName
        [IO.File]::WriteAllText($checksum, "$($digest.Substring(7))  $name`n", [Text.Encoding]::ASCII)
        & gh release create $Tag $file.FullName $checksum --repo $target --title "$($registered[0].name) $Tag" --notes $Notes
        if ($LASTEXITCODE -ne 0) { throw 'GitHub release creation failed.' }
    } finally {
        Remove-Item -LiteralPath $scratch -Recurse -Force
    }
    $release = Get-ApiJson "repos/$target/releases/tags/$Tag"
}
$asset = @($release.assets | Where-Object { $_.name -ceq $name })
if ($release.draft -ne $false -or $release.prerelease -ne $false -or
    $asset.Count -ne 1 -or $asset[0].state -cne 'uploaded' -or
    $asset[0].digest -cne $digest -or $asset[0].size -ne $file.Length) {
    throw 'Published asset does not match the stable release and local ZIP. Do not overwrite an existing version.'
}
$latest = Get-ApiJson "repos/$target/releases/latest"
if ($latest.tag_name -cne $Tag) { throw "$Tag is not the latest stable release. The Hub index was not changed." }
if ($CheckOnly) {
    Write-Host "Verified existing release $target $Tag ($digest)."
    return
}
& (Join-Path $PSScriptRoot 'Publish-ReleaseIndex.ps1') -Repo $Repo -Tag $Tag -Sha256 ($digest.Substring(7)) -Bytes $file.Length
