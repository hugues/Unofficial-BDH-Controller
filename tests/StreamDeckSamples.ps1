$ErrorActionPreference = 'Stop'
$directory = Join-Path (Split-Path -Parent $PSScriptRoot) 'Extra'
$actions = @('Enable Haptics', 'Disable Haptics', 'Toggle Haptics', 'Toggle Haptics Value', 'Toggle Dynamic Haptics')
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
                foreach ($match in [regex]::Matches($property.Value, '\[(?:BDHEnhancedControlsPlugin|BdhExternalControlsPlugin)\.[^\]]+\]')) {
                    if ($match.Value -notmatch '^\[BDHEnhancedControlsPlugin\.(?:BdhPluginAvailable|ShifterConnected|(?:ClutchBitingPoint|GrindingStrength|RetentionStrength|UnengagedRevolutionsStrength|EngagedRevolutionsStrength|SpringStrength|Haptics)\.(?:Dynamic|Current|Fallback))\]$') {
                        throw "${file}: unknown or obsolete property in formula: $($match.Value)"
                    }
                }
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
    if ($file.Name -like '*Haptics.shsdb') {
        $drawing = @($content.StreamDeckButtonSetting.Drawings | Where-Object { $_.Name -eq 'Temporary Disable' })
        if ($drawing.Count -ne 1 -or $drawing[0].Bindings.Visible.Formula.Expression -ne
            '!isnull([InputStatus.ControlMapperPlugin.BD-H Active temporary disable haptics]) && [InputStatus.ControlMapperPlugin.BD-H Active temporary disable haptics]') {
            throw "${file}: missing external Control Mapper indicator."
        }
        foreach ($state in $content.StreamDeckButtonSetting.States) {
            if ($state.OnLongPress -and $state.OnLongPress.SimHubActionName -ne
                'BDHEnhancedControlsPlugin.Toggle Dynamic Haptics') {
                throw "${file}: long press must toggle dynamic haptics"
            }
        }
        if ($content.StreamDeckButtonSetting.States[0].OnShortPress.SimHubActionName -ne
            'BDHEnhancedControlsPlugin.Toggle Haptics') {
            throw "${file}: short press must toggle haptics"
        }
    }
    if ($file.Name -like '*Grind-Retention.shsdb' -or $file.Name -like '*Vibrations.shsdb') {
        foreach ($index in @(2, 3)) {
            if ($content.StreamDeckButtonSetting.States[$index].IsEnabledExpression.Expression -notlike
                '*[[]InputStatus.ControlMapperPlugin.BD-H Active temporary disable haptics[]]*') {
                throw "${file}: missing external Control Mapper condition in state $index."
            }
        }
    }
}
Write-Output 'Stream Deck sample checks passed.'
