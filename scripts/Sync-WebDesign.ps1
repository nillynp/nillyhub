param(
    [Parameter(Mandatory = $true)]
    [string] $CheckoutRoot
)

$ErrorActionPreference = 'Stop'
$hub = Split-Path $PSScriptRoot -Parent
foreach ($name in @('nillyview-pro', 'nillydoc-pro')) {
    $repo = Join-Path $CheckoutRoot $name
    if (!(Test-Path -LiteralPath (Join-Path $repo '.git'))) { throw "Expected a checkout: $repo" }
    $web = Join-Path $repo 'web'
    $index = Join-Path $web 'index.html'
    $html = [IO.File]::ReadAllText($index)
    if (!$html.Contains('suite-controls.css')) {
        $css = '  <link rel="stylesheet" href="./suite-controls.css?v=1" />'
        $js = '  <script src="./suite-controls.js?v=1"></script>'
        $nl = if ($html.Contains("`r`n")) { "`r`n" } else { "`n" }
        $html = $html.Replace('</head>', $css + $nl + '</head>').Replace('</body>', $js + $nl + '</body>')
        [IO.File]::WriteAllText($index, $html, (New-Object System.Text.UTF8Encoding($false)))
    }
    foreach ($asset in @('suite-controls.css', 'suite-controls.js')) {
        Copy-Item -LiteralPath (Join-Path $hub "design\web\$asset") -Destination $web -Force
    }
    Write-Output "SYNCED $name"
}
