param([switch]$CheckOnly)

$ErrorActionPreference = 'Stop'
$repository = 'nillynp/nillyhub'
$scratch = Join-Path ([IO.Path]::GetTempPath()) ('nillyhub-index-' + [Guid]::NewGuid().ToString('N'))

function Get-ApiJson([string]$Endpoint) {
    $ErrorActionPreference = 'Continue'
    $result = & gh api $Endpoint 2>&1
    if ($LASTEXITCODE -ne 0) { throw "GitHub API request failed for ${Endpoint}: $($result -join ' ')" }
    return ($result -join "`n") | ConvertFrom-Json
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
    $null = New-Item -ItemType Directory -Path $scratch
    [IO.File]::WriteAllBytes((Join-Path $scratch 'catalog.json'), [Convert]::FromBase64String($catalog.content))
    & (Join-Path $PSScriptRoot 'Update-ReleaseIndex.ps1') -RepositoryRoot $scratch
    $fresh = [IO.File]::ReadAllBytes((Join-Path $scratch 'releases.json'))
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
