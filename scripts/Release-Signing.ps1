$NillyReleaseKeyName = 'NillyHub.ReleaseCatalog.v1'
$NillyReleaseModulus = 'vi4UoQ+xnW2A3Y0ccSes0iqlc34NRG+xlWQLUPSyeQz1SORMvFh1xe/fdGomP/UiYcXqQaqh7WbdvwKRSogkqHoumoTB/+QFOJHlY9RFbrgjGVe1tX+i9c0ERhLQceJn9tVpL7jqo4jkO3B3Awy1/hII24QC0KPeLI7GOzRx7T7rYJIh2sZRXDDdIYWbJXIugKCGCOmX0K7Zl+ALZLuMuxrwElpBcl2RpSdjIOnSWAOYeuLHN6Tyz34BlgDC+8dQ+6Buup3j2ac4Nn+cX8beKz5t2cwWINo53NtklFO8NBI2m8QiYAjfPoi9V5o8sN1tCtBiFy2oE5zyzNfr4CjoOPugcL38OmlEn2tILg06VSghuZ8iNAU6juSsuX/d+XITYnDIChIiHAYcDrrsmm28gS9zfv7NHbG2IBpK2RWzJAdOWDoUeIDWS9/kJkxWdHvVdsOu3ObIXMiG745VjK4BB5VHWOQi3oDxFah8LX0x060ajopxwNRuyBxY5mbnuzgx'
$NillyRecoveryReleaseModulus = '51lkKN408gAnkTJnawRGOulEuaJxpDkl+g6IHY3ALRQpWOFg99Gow9rJoWq4GgncDpZtAE157nzrrOb269AxIp+IAUqrhEQkko01vglN1xBrwICWTIbySxvn557831zXCv9B7BZ2j1NmiwtII/tyKJK3wjQsMFx+ckWLzhRlB1vDHmY0aCRKti/5ciXItBzs9Yn2HEi/8XSL8YIWsCQu7OJEvhgUnDHzC8tmp/NZ3mqFlG75zVrIkEWaNw7I66/ySuhaJPRySPu+a+QIWiTOHU/PupwqbfSGVvrpYoCO1AYEWxbfyy+68QZ09ZJ+JDtxqqdTZiqoT7gOwMOkTX6zMB0hc92G7gwnmhwWKpP9aSwnVbfY8+4D2YhWa1uXiTdD5Cmv8SWqxExO/udrG3sjBdMx+etIPMTe7+cmf9C8oj0gdA3kenwMC5IRQlVWFvAR5V2noGoumvCuOqgxUv9KUpr4NTOt5xUK8gd+j8Wnxef16OgXD/D2gKrFQk6VR3CD'

function Open-NillyReleaseSigner {
    $provider = [Security.Cryptography.CngProvider]::MicrosoftSoftwareKeyStorageProvider
    if (-not [Security.Cryptography.CngKey]::Exists($NillyReleaseKeyName, $provider)) {
        throw "The NillyHub catalog signing key is not available in this Windows user's key store."
    }
    $key = [Security.Cryptography.CngKey]::Open($NillyReleaseKeyName, $provider)
    try { $rsa = [Security.Cryptography.RSACng]::new($key) }
    finally { $key.Dispose() }
    $public = $rsa.ExportParameters($false)
    if ([Convert]::ToBase64String($public.Modulus) -cne $NillyReleaseModulus -or
        [Convert]::ToBase64String($public.Exponent) -cne 'AQAB') {
        $rsa.Dispose()
        throw 'The available release key does not match the key trusted by NillyHub.'
    }
    return $rsa
}

function Get-NillyCatalogHash([string]$CatalogText) {
    $sha = [Security.Cryptography.SHA256]::Create()
    try {
        $bytes = [Text.Encoding]::UTF8.GetBytes($CatalogText.Replace("`r`n", "`n"))
        return [BitConverter]::ToString($sha.ComputeHash($bytes)).Replace('-', '').ToLowerInvariant()
    } finally { $sha.Dispose() }
}

function Get-NillyReleasePayload([string]$CatalogHash, [Collections.IDictionary]$Packages) {
    # Keep this ASCII format in sync with GitHubClient.VerifyReleaseSignature.
    $names = [string[]]@($Packages.Keys)
    [Array]::Sort($names, [StringComparer]::Ordinal)
    $data = [Text.StringBuilder]::new("NillyHub catalog v1`n$CatalogHash`n")
    foreach ($repo in $names) {
        $release = $Packages[$repo]
        $count = ([long]$release.bytes).ToString([Globalization.CultureInfo]::InvariantCulture)
        $null = $data.Append("$repo`t$($release.tag)`t$($release.sha256)`t$count`n")
    }
    return ,([Text.Encoding]::ASCII.GetBytes($data.ToString()))
}

function Get-NillyReleaseSignature([string]$CatalogHash, [Collections.IDictionary]$Packages) {
    $rsa = Open-NillyReleaseSigner
    try {
        $sig = $rsa.SignData((Get-NillyReleasePayload $CatalogHash $Packages),
            [Security.Cryptography.HashAlgorithmName]::SHA256, [Security.Cryptography.RSASignaturePadding]::Pkcs1)
        return [Convert]::ToBase64String($sig)
    } finally { $rsa.Dispose() }
}

function Read-NillySignedRows([string]$Json) {
    $data = $Json | ConvertFrom-Json
    if ($data.schema -ne 1 -or $data.catalogSha256 -cnotmatch '\A[0-9a-f]{64}\z' -or
        $data.signature -cnotmatch '\A[A-Za-z0-9+/]{512}\z') {
        throw 'The existing catalog is not a signed NillyHub catalog.'
    }
    $keyField = $data.PSObject.Properties | Where-Object { $_.Name -ceq 'keyId' }
    if ($null -eq $keyField) { $modulus = $NillyReleaseModulus }
    elseif ($keyField.Value -isnot [string]) { throw 'Unknown catalog signing key.' }
    elseif ($keyField.Value -ceq 'primary-v1') { $modulus = $NillyReleaseModulus }
    elseif ($keyField.Value -ceq 'recovery-v1') { $modulus = $NillyRecoveryReleaseModulus }
    else { throw 'Unknown catalog signing key.' }
    $packages = [ordered]@{}
    foreach ($entry in $data.releases.PSObject.Properties) {
        $row = $entry.Value
        if ($entry.Name -cnotmatch '\A[a-z0-9-]{3,40}\z' -or $row.tag -cnotmatch '\Av[0-9]{1,6}(\.[0-9]{1,6}){1,2}\z' -or
            $row.sha256 -cnotmatch '\A[0-9a-f]{64}\z' -or $row.bytes -le 0 -or $row.bytes -gt 32MB) {
            throw 'The existing signed catalog contains invalid package metadata.'
        }
        $packages[$entry.Name] = [ordered]@{ tag = $row.tag; sha256 = $row.sha256; bytes = [long]$row.bytes }
    }
    if (-not $packages.Contains('nillyhub')) { throw 'The signed catalog is missing the Hub.' }
    $rsa = [Security.Cryptography.RSA]::Create()
    try {
        $public = [Security.Cryptography.RSAParameters]::new()
        $public.Modulus = [Convert]::FromBase64String($modulus)
        $public.Exponent = [Convert]::FromBase64String('AQAB')
        $rsa.ImportParameters($public)
        if (-not $rsa.VerifyData((Get-NillyReleasePayload $data.catalogSha256 $packages), [Convert]::FromBase64String($data.signature),
            [Security.Cryptography.HashAlgorithmName]::SHA256, [Security.Cryptography.RSASignaturePadding]::Pkcs1)) {
            throw 'The existing catalog signature failed verification.'
        }
    } finally { $rsa.Dispose() }
    return $packages
}

function New-NillySignedIndex([string]$CatalogText, [Collections.IDictionary]$Packages) {
    $names = [string[]]@($Packages.Keys)
    [Array]::Sort($names, [StringComparer]::Ordinal)
    $lines = foreach ($repo in $names) {
        '    "' + $repo + '": ' + ($Packages[$repo] | ConvertTo-Json -Compress)
    }
    $hash = Get-NillyCatalogHash $CatalogText
    $signature = Get-NillyReleaseSignature $hash $Packages
    return "{`n  `"schema`": 1,`n  `"catalogSha256`": `"$hash`",`n  `"signature`": `"$signature`",`n  `"releases`": {`n" +
        ($lines -join ",`n") + "`n  }`n}`n"
}
