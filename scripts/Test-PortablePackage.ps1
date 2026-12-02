param([string]$PackageDirectory)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Portable-Package.ps1')
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem

if ($PackageDirectory) {
    $root = Split-Path -Parent $PSScriptRoot
    $catalog = Get-Content -LiteralPath (Join-Path $root 'catalog.json') -Raw -Encoding UTF8 | ConvertFrom-Json
    $index = Get-Content -LiteralPath (Join-Path $root 'releases.json') -Raw -Encoding UTF8 | ConvertFrom-Json
    $apps = @([pscustomobject]@{ repo = 'nillyhub'; prefix = 'NillyHub'; launch = 'NillyHub.exe' }) + @($catalog.apps)
    foreach ($app in $apps) {
        $version = $index.releases.($app.repo).tag
        $zip = Join-Path $PackageDirectory "$($app.prefix)-$version-Portable.zip"
        Assert-NillyPortablePackage -Path $zip -Repo $app.repo -Launcher $app.launch
    }
    Write-Host "PACKAGE_LAYOUTS=$($apps.Count)"
}

$scratch = Join-Path ([IO.Path]::GetTempPath()) ('nillyhub-layout-test-' + [Guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory -Path $scratch
try {
    function New-Fixture([string]$Name, [string[]]$Entries) {
        $file = Join-Path $scratch ($Name + '.zip')
        $zip = [IO.Compression.ZipFile]::Open($file, [IO.Compression.ZipArchiveMode]::Create)
        try {
            foreach ($name in $Entries) {
                $entry = $zip.CreateEntry($name)
                $stream = $entry.Open()
                try { $stream.WriteByte(65) } finally { $stream.Dispose() }
            }
        } finally { $zip.Dispose() }
        return $file
    }

    $good = New-Fixture 'wrapped' @('Example/Install_Example.ps1', 'Example/README.md')
    Assert-NillyPortablePackage -Path $good -Repo 'example' -Launcher 'Example.exe'

    $cases = @(
        @{ Name = 'missing'; Entries = @('README.md'); Repo = 'example'; Launcher = 'Example.exe'; Error = 'missing Install_Example.ps1' },
        @{ Name = 'second-wrapper'; Entries = @('Outer/Inner/Install_Example.ps1'); Repo = 'example'; Launcher = 'Example.exe'; Error = 'missing Install_Example.ps1' },
        @{ Name = 'same-name'; Entries = @('Install_Example.ps1', 'INSTALL_EXAMPLE.PS1'); Repo = 'example'; Launcher = 'Example.exe'; Error = 'Duplicate portable ZIP entry' },
        @{ Name = 'hub-no-build'; Entries = @('Install_NillyHub.ps1', 'README.md'); Repo = 'nillyhub'; Launcher = 'NillyHub.exe'; Error = 'missing desktop/NillyHub.cs' },
        @{ Name = 'shell-with-source'; Entries = @('Install_NillyShellAI.ps1', 'NillyShellAI.exe', 'desktop/main.cs'); Repo = 'nillyshell-ai-downloads'; Launcher = 'NillyShellAI.exe'; Error = 'must not contain application source' }
    )
    foreach ($case in $cases) {
        $file = New-Fixture $case.Name $case.Entries
        $rejected = $false
        try { Assert-NillyPortablePackage -Path $file -Repo $case.Repo -Launcher $case.Launcher }
        catch {
            if ($_.Exception.Message -notlike "*$($case.Error)*") { throw }
            $rejected = $true
        }
        if (-not $rejected) { throw "Invalid package was accepted: $($case.Name)" }
    }
    Write-Host 'PACKAGE_LAYOUT_TESTS=PASS'
} finally {
    Remove-Item -LiteralPath $scratch -Recurse -Force
}
