[CmdletBinding(DefaultParameterSetName = 'Catalog')]
param(
    [Parameter(Mandatory = $true, ParameterSetName = 'Package')][ValidatePattern('\A[a-z0-9-]{3,40}\z')][string]$Repo,
    [Parameter(Mandatory = $true, ParameterSetName = 'Package')][ValidatePattern('\Av[0-9]{1,6}(\.[0-9]{1,6}){1,2}\z')][string]$Tag,
    [Parameter(Mandatory = $true, ParameterSetName = 'Package')][ValidatePattern('\A[0-9a-f]{64}\z')][string]$Sha256,
    [Parameter(Mandatory = $true, ParameterSetName = 'Package')][ValidateRange(1,33554432)][long]$Bytes,
    [switch]$CheckOnly
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Release-Signing.ps1')
$repository = 'nillynp/nillyhub'
$scratch = Join-Path ([IO.Path]::GetTempPath()) ('nillyhub-index-' + [Guid]::NewGuid().ToString('N'))

function Get-ApiJson([string]$Endpoint) {
    $ErrorActionPreference = 'Continue'
    $result = & gh api $Endpoint 2>&1
    if ($LASTEXITCODE -ne 0) { throw "GitHub API request failed for ${Endpoint}: $($result -join ' ')" }
    return ($result -join "`n") | ConvertFrom-Json
}

function Get-ComparableReleaseVersion([string]$ReleaseTag) {
    $number = $ReleaseTag.Substring(1)
    if ($number.Split('.').Length -eq 2) { $number += '.0' }
    return [version]$number
}

try {
    if (-not (Get-Command gh.exe -ErrorAction SilentlyContinue)) {
        $env:Path = (Join-Path $env:ProgramFiles 'GitHub CLI') + ';' + $env:Path
    }
    $null = Get-Command gh -ErrorAction Stop
    $env:GH_PROMPT_DISABLED = '1'
    if ((Get-ApiJson 'user').login -cne 'nillynp') { throw 'The active GitHub CLI account must be nillynp.' }
    $catalogEndpoint = "repos/$repository/contents/catalog.json?ref=main"
    $indexEndpoint = "repos/$repository/contents/releases.json"
    $catalog = Get-ApiJson $catalogEndpoint
    $current = Get-ApiJson "${indexEndpoint}?ref=main"
    $remoteCatalog = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($catalog.content)).TrimStart([char]0xFEFF)
    $localCatalog = [IO.File]::ReadAllText((Join-Path (Split-Path -Parent $PSScriptRoot) 'catalog.json'), [Text.Encoding]::UTF8)
    if ((Get-NillyCatalogHash $remoteCatalog) -cne (Get-NillyCatalogHash $localCatalog)) {
        throw 'Review catalog.json in your trusted checkout and make sure it matches GitHub before signing.'
    }
    $prior = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($current.content))
    $rows = Read-NillySignedRows $prior
    $allowed = @('nillyhub') + @(($localCatalog | ConvertFrom-Json).apps | ForEach-Object { $_.repo })
    foreach ($name in @($rows.Keys)) {
        if ($name -cnotin $allowed) { $rows.Remove($name) }
    }
    if ($PSCmdlet.ParameterSetName -eq 'Package') {
        if ($Repo -cnotmatch '\A[a-z0-9-]{3,40}\z' -or $Repo -cnotin $allowed -or
            $Tag -cnotmatch '\Av[0-9]{1,6}(\.[0-9]{1,6}){1,2}\z' -or $Sha256 -cnotmatch '\A[0-9a-f]{64}\z') {
            throw 'Only registered packages with canonical metadata may be signed.'
        }
        $previous = $rows[$Repo]
        if ($previous) {
            $nextVersion = Get-ComparableReleaseVersion $Tag
            $oldVersion = Get-ComparableReleaseVersion $previous.tag
            if ($nextVersion -lt $oldVersion -or ($nextVersion -eq $oldVersion -and
                ($Tag -cne $previous.tag -or $Sha256 -cne $previous.sha256 -or $Bytes -ne $previous.bytes))) {
                throw 'Refusing to sign a downgrade or replace an already signed version. Use a new version tag.'
            }
        }
        $rows[$Repo] = [ordered]@{ tag = $Tag; sha256 = $Sha256; bytes = $Bytes }
    }
    $fresh = [Text.Encoding]::UTF8.GetBytes((New-NillySignedIndex $localCatalog $rows))
    $proposed = [Convert]::ToBase64String($fresh)
    if ($proposed -ceq ($current.content -replace '\s', '')) {
        Write-Host 'The public release index is up to date.'
        return
    }
    if ($CheckOnly) {
        Write-Host 'A verified release index is ready to publish.'
        return
    }
    if ((Get-ApiJson $catalogEndpoint).sha -cne $catalog.sha) {
        throw 'The catalog changed during this run. Run the publisher again.'
    }

    $null = New-Item -ItemType Directory -Path $scratch
    $body = [ordered]@{
        message = 'Refresh public NillyHub release index'
        branch = 'main'
        content = $proposed
        sha = $current.sha
    } | ConvertTo-Json -Compress
    $requestPath = Join-Path $scratch 'request.json'
    [IO.File]::WriteAllText($requestPath, $body, [Text.UTF8Encoding]::new($false))
    $result = & gh api --method PUT $indexEndpoint --input $requestPath --jq '.commit.sha' 2>&1
    if ($LASTEXITCODE -ne 0) { throw "Index publish failed: $($result -join ' ')" }
    Write-Host "Published the verified public release index in commit $result."
} finally {
    if (Test-Path -LiteralPath $scratch -PathType Container) {
        Remove-Item -LiteralPath $scratch -Recurse -Force
    }
}
