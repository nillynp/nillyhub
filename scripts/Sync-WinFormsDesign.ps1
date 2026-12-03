param(
    [Parameter(Mandatory = $true)]
    [string] $CheckoutRoot,
    [switch] $Apply
)

$ErrorActionPreference = 'Stop'
$hub = Split-Path $PSScriptRoot -Parent
$catalog = Get-Content -Raw -LiteralPath (Join-Path $hub 'catalog.json') | ConvertFrom-Json
$buttonPattern = '(?ms)^    internal sealed class AkButton : System\.Windows\.Forms\.Button\r?$\s*?\{.*?^    \}'
$canonical = [regex]::Match([IO.File]::ReadAllText((Join-Path $hub 'desktop\NillyHub.cs')), $buttonPattern)
if (!$canonical.Success) { throw 'Could not find the canonical suite button in desktop/NillyHub.cs.' }

foreach ($app in $catalog.apps) {
    $repo = Join-Path $CheckoutRoot $app.repo
    if (!(Test-Path -LiteralPath (Join-Path $repo '.git'))) {
        Write-Output "NO_CHECKOUT $($app.repo)"
        continue
    }

    $desktop = Join-Path $repo 'desktop'
    $sources = @(Get-ChildItem -LiteralPath $desktop -Filter '*.cs' -File -ErrorAction SilentlyContinue)
    if ($sources.Count -ne 1) {
        Write-Output "OTHER_UI $($app.repo)"
        continue
    }

    $file = $sources[0].FullName
    $bytes = [IO.File]::ReadAllBytes($file)
    $bom = $bytes.Length -ge 3 -and $bytes[0] -eq 239 -and $bytes[1] -eq 187 -and $bytes[2] -eq 191
    $content = [IO.File]::ReadAllText($file)
    $buttons = [regex]::Matches($content, $buttonPattern)
    if ($buttons.Count -eq 0) {
        Write-Output "OTHER_UI $($app.repo)"
        continue
    }
    if ($buttons.Count -ne 1) { throw "Expected one WinForms AkButton in $file." }

    $block = $canonical.Value -replace "`r?`n", "`n"
    if ($content.Contains("`r`n")) { $block = $block -replace "`n", "`r`n" }
    $old = $buttons[0]
    $prefix = $content.Substring(0, $old.Index)
    $suffix = $content.Substring($old.Index + $old.Length)
    # Route existing hints through the shared button. The helper leaves non-button tooltips alone.
    $tips = '(?m)\b(_tip|tt|tip|gtt)\.SetToolTip\('
    $updated = ($prefix -replace $tips, 'AkButton.SetHint($1, ') + $block +
        ($suffix -replace $tips, 'AkButton.SetHint($1, ')
    if ($updated -ceq $content) {
        Write-Output "CURRENT $($app.repo)"
    } elseif ($Apply) {
        [IO.File]::WriteAllText($file, $updated, (New-Object System.Text.UTF8Encoding($bom)))
        Write-Output "SYNCED $($app.repo)"
    } else {
        Write-Output "NEEDS_SYNC $($app.repo)"
    }
}
