$NillyReleaseKeyName = 'NillyHub.ReleaseCatalog.v1'
$NillyReleaseModulus = 'tCFC5S2Qb1NWbqGFjXYG7Tq1+WUk1LFpUOYj0tNLdBoQue99nkMlOW/Bec6XFyf05qw/RvV99W9QQ0Bdkvi15M/YtIDWMDEpw30VcToujA3EZibgcbPU4ucML2JdqGefo6pJurV3wz46k2hK7JnMjdzMhN0Sd3YS0a2cOCqwB8AOx51lkdbGkkqHpI7rfW011vuHGFHqhNCMHK+KFGcT8NvtTWfYUwcAdloXHIDoGSqAVBKcD/eNUOpm/5G9gidqbaH/mB+Z25fK3ox4NG7TTaqIqQrj47pJ5byeWwt4WzWV9aBBKVagAke7bKRlcbbWlC0LM0/AxKFIhJOzI3cluDGJl7WWXTwBG9RtbfCTvCoOElhSFnBC3WaaTMAiDJ8F1TF7+PrbnTTMupAgmTUL9meu8koETQs+DOq+kbMf569m2bH4ARvdGfsU+v3YsBCcozTclOGU8+lsq73edOCGditra8sTyo8tRWkZWXpOf5IwYt3/9hZN0yIwE9lHuoDB'
$NillyRecoveryReleaseModulus = 'yqm/5Lv1/I19cetaEQ6uDpwWPG9HjPh4AfWq4UIbO6aq502S6oHoRqIUcerAAoF6hVDkJu+cT06RX6tM5coI9SBmNEuzPSl/XANXJubhUS7R3ofO1B0S5Vre5jWBcfWb0cNJAV2HO9sbpHtwe6m5vRQKyNS8Bq8ax+STJIGnBwz8gQ2WQjbuud2gA2boXcwQsFQlhpw9eXhxDupIhOPczCbiZpTC359FpHbAfKQ/r9S5jREloBbVqlWCrUzPSKGGJHZwfBMHMt2Xv/6CeBNovzz6ozUbFga+qUAQ/9Q2icpO142LFQA1Iroa1avlvKpZUWD3nvHsK5So7j97b9M0tQXOh1SN0HvKug8hau3SV2AfwfWe55LdJHFteHe9SJR9BQw2gzz+71tHma3BFMIod2Wfk6WdP/CkQGHAUNCkGXSoNdZDXxIWGN26boMTbIioaABZYEOv3UKKhaMtuAgq5DmfLr3GAraq4T33+l6DxfMVD8rGZdCXJLRUf1QCTFtB'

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
