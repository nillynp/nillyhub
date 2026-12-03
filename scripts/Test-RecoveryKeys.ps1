param([Parameter(Mandatory = $true)][string]$Exe)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Release-Signing.ps1')
$root = Split-Path -Parent $PSScriptRoot
$catalogText = [IO.File]::ReadAllText((Join-Path $root 'catalog.json'), [Text.Encoding]::UTF8)
$original = [IO.File]::ReadAllText((Join-Path $root 'releases.json'), [Text.Encoding]::UTF8)
$source = [IO.File]::ReadAllText((Join-Path $root 'desktop\NillyHub.cs'))
$publicClient = [Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $Exe).Path).GetType('NillyHub.GitHubClient', $true)
$fieldFlags = [Reflection.BindingFlags]'NonPublic,Static'
$rows = Read-NillySignedRows $original
$hash = Get-NillyCatalogHash $catalogText

if ($publicClient.GetField('ReleaseKeyModulus', $fieldFlags).GetRawConstantValue() -cne $NillyReleaseModulus -or
    $publicClient.GetField('RecoveryReleaseKeyModulus', $fieldFlags).GetRawConstantValue() -cne $NillyRecoveryReleaseModulus) {
    throw 'The Windows verifier and PowerShell publisher must use the same pinned public keys.'
}
$official = $publicClient.GetMethod('ParseReleaseIndex').Invoke($null, [object[]]@($original.PSObject.BaseObject))
if ($official.Count -ne $rows.Count) { throw 'Published primary-signed index was not accepted consistently.' }
Write-Host 'PASS real public pins match; current production signature still verifies'

$scratch = Join-Path ([IO.Path]::GetTempPath()) ('nillyhub-recovery-test-' + [Guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory -Path $scratch
$mainKey = $null
$backupKey = $null
$foreignKey = $null
try {
    # Disposable test keys are used only inside this process. No real private key is requested or opened.
    $mainKey = [Security.Cryptography.RSACng]::new(3072)
    $backupKey = [Security.Cryptography.RSACng]::new(3072)
    $foreignKey = [Security.Cryptography.RSACng]::new(3072)
    $oldPrimary = $NillyReleaseModulus
    $oldRecovery = $NillyRecoveryReleaseModulus
    $NillyReleaseModulus = [Convert]::ToBase64String($mainKey.ExportParameters($false).Modulus)
    $NillyRecoveryReleaseModulus = [Convert]::ToBase64String($backupKey.ExportParameters($false).Modulus)
    $filename = Join-Path $scratch 'RecoveryVerifierLab.cs'
    $dll = Join-Path $scratch 'RecoveryVerifierLab.dll'
    if (-not $source.Contains($oldPrimary) -or -not $source.Contains($oldRecovery)) { throw 'Could not isolate both lab pins.' }
    [IO.File]::WriteAllText($filename, $source.Replace($oldPrimary, $NillyReleaseModulus).Replace($oldRecovery, $NillyRecoveryReleaseModulus))
    $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    if (-not (Test-Path -LiteralPath $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
    & $csc /nologo /target:library /optimize+ /utf8output "/out:$dll" /r:System.dll /r:System.Core.dll `
        /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll $filename
    if ($LASTEXITCODE -ne 0) { throw 'Unable to compile the isolated recovery verifier.' }
    $lab = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes($dll)).GetType('NillyHub.GitHubClient', $true)
    $parse = $lab.GetMethod('ParseReleaseIndex')

    function New-Fixture([Security.Cryptography.RSA]$Key, [string]$KeyId = '') {
        $sig = $Key.SignData((Get-NillyReleasePayload $hash $rows), [Security.Cryptography.HashAlgorithmName]::SHA256,
            [Security.Cryptography.RSASignaturePadding]::Pkcs1)
        $manifest = [ordered]@{
            schema = 1
            catalogSha256 = $hash
            signature = [Convert]::ToBase64String($sig)
            releases = $rows
        }
        if ($KeyId) { $manifest['keyId'] = $KeyId }
        return ($manifest | ConvertTo-Json -Compress -Depth 5)
    }

    function Assert-Accepted([string]$Json, [string]$Version, [string]$Label) {
        $appRows = $parse.Invoke($null, [object[]]@($Json.PSObject.BaseObject))
        $publisherRows = Read-NillySignedRows $Json
        if ($appRows['nillyhub'].Tag -cne $Version -or $publisherRows['nillyhub'].tag -cne $Version) { throw $Label }
        Write-Host "PASS $Label"
    }

    function Assert-Rejected([string]$Json, [string]$Label) {
        $blocked = $false
        try { $null = $parse.Invoke($null, [object[]]@($Json.PSObject.BaseObject)) }
        catch {
            if ($_.Exception.GetBaseException() -isnot [IO.InvalidDataException]) { throw }
            $blocked = $true
        }
        if (-not $blocked) { throw "$Label was accepted by the Hub." }
        $blocked = $false
        try { $null = Read-NillySignedRows $Json }
        catch {
            if ($_.Exception.Message -notmatch 'signature failed verification|Unknown catalog signing key') { throw }
            $blocked = $true
        }
        if (-not $blocked) { throw "$Label was accepted by the publisher." }
        Write-Host "PASS $Label"
    }

    $installed = $rows['nillyhub'].tag
    Assert-Accepted (New-Fixture $mainKey) $installed 'legacy primary manifest accepted by both verifiers'
    Assert-Accepted (New-Fixture $mainKey 'primary-v1') $installed 'explicitly labeled primary manifest accepted'
    $version = [version]$installed.Substring(1)
    $next = "v$($version.Major).$($version.Minor).$($version.Build + 1)"
    $rows['nillyhub'].tag = $next
    $mainKey.Dispose()
    $mainKey = $null
    $emergency = New-Fixture $backupKey 'recovery-v1'
    Assert-Accepted $emergency $next 'newer manifest accepted after losing the primary test key'
    Assert-Rejected (New-Fixture $foreignKey 'recovery-v1') 'unknown signing key rejected'
    Assert-Rejected ($emergency.Replace('"recovery-v1"', '"primary-v1"')) 'relabeled recovery signature rejected'
    Assert-Rejected ($emergency.Replace('"recovery-v1"', '"unregistered-v1"')) 'unknown key identifier rejected'
    Assert-Rejected ($emergency.Replace('"recovery-v1"', '["recovery-v1"]')) 'non-string key identifier rejected'
    Assert-Rejected ($emergency.Replace(('"' + $next + '"'), '"v99.0.0"')) 'altered version rejected'
    Write-Host 'RECOVERY_VERIFIERS=PASS'
} finally {
    if ($mainKey) { $mainKey.Dispose() }
    if ($backupKey) { $backupKey.Dispose() }
    if ($foreignKey) { $foreignKey.Dispose() }
    Remove-Item -LiteralPath $scratch -Recurse -Force
}
