param([Parameter(Mandatory = $true)][string]$Exe)

$ErrorActionPreference = 'Stop'
$assembly = [Reflection.Assembly]::LoadFrom($Exe)
$client = $assembly.GetType('NillyHub.GitHubClient', $true)
$catalog = $assembly.GetType('NillyHub.SuiteCatalog', $true)
$parse = $client.GetMethod('ParseReleaseIndex')
$apply = $catalog.GetMethod('ApplyReleaseIndex')
$json = Get-Content -LiteralPath (Join-Path (Split-Path -Parent $PSScriptRoot) 'releases.json') -Raw
$index = $parse.Invoke($null, [object[]]@($json.PSObject.BaseObject))
$root = Split-Path -Parent $PSScriptRoot
$catalogText = [IO.File]::ReadAllText((Join-Path $root 'catalog.json'), [Text.Encoding]::UTF8)
$signedHash = ($json | ConvertFrom-Json).catalogSha256
$hashCheck = $client.GetMethod('CatalogHashMatches')
if (-not $hashCheck.Invoke($null, [object[]]@($catalogText.PSObject.BaseObject, $signedHash.PSObject.BaseObject)) -or
    $hashCheck.Invoke($null, [object[]]@(($catalogText + ' ').PSObject.BaseObject, $signedHash.PSObject.BaseObject))) {
    throw 'The signature must bind the catalog text and reject unexpected modifications.'
}
$apps = $catalog.GetMethod('BuildBundledCatalog').Invoke($null, $null)
$missing = @($apps | Where-Object { -not $index.ContainsKey($_.RepoName) })
if ($missing.Count -ne 0) { throw "Catalog apps missing verified packages: $($missing.RepoName -join ', ')" }

$app = $apps | Where-Object { $_.Id -eq 'nillyshell' }
if (-not $app) { throw 'NillyShell AI missing from the bundled catalog.' }
$app.IsInstalled = $false
$apply.Invoke($null, [object[]]@($apps.PSObject.BaseObject, $index.PSObject.BaseObject))
if (-not $app.FoundOnGitHub -or $app.HasUpdate) { throw 'Missing app must offer installation, not an update.' }
$stable = $index[$app.RepoName].Tag
try {
    $app.IsInstalled = $true
    $app.LocalVersion = $stable
    $apply.Invoke($null, [object[]]@($apps.PSObject.BaseObject, $index.PSObject.BaseObject))
    if ($app.HasUpdate) { throw 'Current release must not show an update.' }
    $index[$app.RepoName].Tag = 'v999.0.0'
    $apply.Invoke($null, [object[]]@($apps.PSObject.BaseObject, $index.PSObject.BaseObject))
    if (-not $app.HasUpdate -or $app.RemoteVersion -ne 'v999.0.0') { throw 'Newer release must show an update.' }
    $index[$app.RepoName].Tag = 'v0.0.0'
    $apply.Invoke($null, [object[]]@($apps.PSObject.BaseObject, $index.PSObject.BaseObject))
    if ($app.HasUpdate) { throw 'Older release must not show an update.' }
} finally {
    $index[$app.RepoName].Tag = $stable
}
$null = $index.Remove($app.RepoName)
$apply.Invoke($null, [object[]]@($apps.PSObject.BaseObject, $index.PSObject.BaseObject))
if ($app.FoundOnGitHub -or $app.HasUpdate -or -not $app.IsInstalled) { throw 'Withdrawn package must not be offered; the installed app must stay available.' }

$invalid = @(
    ($json -replace '"schema"\s*:\s*1', '"schema": 9'),
    ($json -replace '"[a-f0-9]{64}"', '"not-a-sha256"'),
    ($json -replace '"bytes"\s*:\s*\d+', '"bytes": 0'),
    ($json -replace '"tag"\s*:\s*"v[0-9.]+"', '"tag": "v1.0.0-beta"'),
    ($json -replace '"tag"\s*:\s*"v[0-9.]+"', '"tag": "v999.0.0"'),
    ($json -replace '"signature"\s*:\s*"[A-Za-z0-9+/]+",', '"signature": "",')
)
foreach ($fixture in $invalid) {
    $rejected = $false
    try { $null = $parse.Invoke($null, [object[]]@($fixture.PSObject.BaseObject)) }
    catch {
        if ($_.Exception.GetBaseException() -isnot [IO.InvalidDataException]) { throw }
        $rejected = $true
    }
    if (-not $rejected) { throw 'Malformed release index was accepted.' }
}
Write-Host 'RELEASE_INDEX_TESTS=PASS'
