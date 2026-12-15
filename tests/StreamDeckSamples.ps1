$ErrorActionPreference = 'Stop'
$directory = Join-Path (Split-Path -Parent $PSScriptRoot) 'Extra'
$actions = @('Enable Haptics', 'Disable Haptics', 'Toggle Haptics', 'Toggle Haptics Value')
foreach ($name in @('Clutch Biting Point', 'Grinding Strength', 'Retention Strength',
    'Unengaged RPM Strength', 'Engaged RPM Strength', 'Spring Strength')) {
    $actions += "Increase $name", "Decrease $name", "Toggle Dynamic $name"
}

function Test-Node($node, [string]$file) {
    if ($null -eq $node) { return }
    if ($node -is [array]) {
        foreach ($item in $node) { Test-Node $item $file }
    }
    elseif ($node -is [pscustomobject]) {
        foreach ($property in $node.PSObject.Properties) {
            if ($property.Name -eq 'SimHubActionName' -and
                $property.Value -like 'BDHEnhancedControlsPlugin.*') {
                $action = $property.Value.Substring('BDHEnhancedControlsPlugin.'.Length)
                if ($actions -notcontains $action) {
                    throw "${file}: unknown plugin action $action"
                }
            }
            if ($property.Name -eq 'Expression' -and $property.Value -is [string]) {
                $expression = $property.Value -replace "'(?:[^']|'')*'", ''
                if (([regex]::Matches($expression, '\(')).Count -ne
                    ([regex]::Matches($expression, '\)')).Count) {
                    throw "${file}: unbalanced formula parentheses: $($property.Value)"
                }
            }
            Test-Node $property.Value $file
        }
    }
}

foreach ($file in Get-ChildItem -LiteralPath $directory -Filter '*.shsdb') {
    $content = Get-Content -LiteralPath $file.FullName -Raw -Encoding UTF8 | ConvertFrom-Json
    Test-Node $content $file.Name
}
Write-Output 'Stream Deck sample checks passed.'
