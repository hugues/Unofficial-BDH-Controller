param(
    [string]$SimHubPath = "${env:ProgramFiles(x86)}\SimHub"
)

$ErrorActionPreference = 'Stop'
$pluginPath = Join-Path (Split-Path -Parent $PSScriptRoot) 'bin\Release\net481\User.BDHEnhancedControls.dll'
if (-not (Test-Path -LiteralPath $pluginPath)) {
    throw "Build the plugin in Release mode before running this test: $pluginPath"
}

[AppDomain]::CurrentDomain.add_AssemblyResolve({
    param($sender, $eventArgs)
    $name = (New-Object System.Reflection.AssemblyName($eventArgs.Name)).Name + '.dll'
    $path = Join-Path $SimHubPath $name
    if (Test-Path -LiteralPath $path) {
        return [Reflection.Assembly]::LoadFrom($path)
    }
    return $null
})
Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase
$simhub = [Reflection.Assembly]::LoadFrom((Join-Path $SimHubPath 'SimHub.Plugins.dll'))
$assembly = [Reflection.Assembly]::LoadFrom($pluginPath)
$official = [Reflection.Assembly]::LoadFrom((Join-Path $SimHubPath 'User.ActiveShifter.dll'))
$pluginType = $assembly.GetType('User.BDHEnhancedControls.BDHEnhancedControlsPlugin', $true)
$conditionalType = $assembly.GetType('User.BDHEnhancedControls.ConditionalValue', $true)
$deviceType = $official.GetType('User.ActiveShifter.DeviceSettings', $true)
$managerType = $simhub.GetType('SimHub.Plugins.PluginManager', $true)
$flags = [Reflection.BindingFlags]'Instance,NonPublic'
$staticFlags = [Reflection.BindingFlags]'Static,NonPublic'
$register = $pluginType.GetMethod('RegisterParameterProperties', $flags)
$stateField = $pluginType.GetField('_dynamicSettings', $flags)
$plugin = [Activator]::CreateInstance($pluginType)
$manager = [Activator]::CreateInstance($managerType)
$managerType.GetField('Instance', [Reflection.BindingFlags]'Static,Public,NonPublic').SetValue($null, $manager)
$plugin.PluginManager = $manager
$state = $stateField.GetValue($plugin)

foreach ($parameter in @(
    @('ClutchBitingPoint', 'Clutch Biting Point', 'ClutchBitingPoint'),
    @('GrindingStrength', 'Grinding Strength', 'GrindingStrength'),
    @('RetentionStrength', 'Retention Strength', 'RetentionStrength'),
    @('UnengagedRevolutionsStrength', 'Unengaged RPM Strength', 'UnengagedRevolutionsStrength'),
    @('EngagedRevolutionsStrength', 'Engaged RPM Strength', 'EngagedRevolutionsStrength'),
    @('SpringStrength', 'Spring Strength', 'SpringStrength'),
    @('Haptics', 'Haptics', 'IsEnabled')
)) {
    $isBoolean = $parameter[0] -eq 'Haptics'
    $valueType = if ($isBoolean) { [bool] } else { [int] }
    $fallbackName = if ($isBoolean) { 'DefaultBoolean' } else { 'DefaultValue' }
    $deviceParameter = [Linq.Expressions.Expression]::Parameter($deviceType, 'device')
    $settingParameter = [Linq.Expressions.Expression]::Parameter($conditionalType, 'setting')
    $currentType = [Func``2].MakeGenericType($deviceType, $valueType)
    $fallbackType = [Func``2].MakeGenericType($conditionalType, $valueType)
    $current = [Linq.Expressions.Expression]::Lambda(
        $currentType, [Linq.Expressions.Expression]::Property($deviceParameter, $parameter[2]),
        [Linq.Expressions.ParameterExpression[]]@($deviceParameter)).Compile()
    $fallback = [Linq.Expressions.Expression]::Lambda(
        $fallbackType, [Linq.Expressions.Expression]::Property($settingParameter, $fallbackName),
        [Linq.Expressions.ParameterExpression[]]@($settingParameter)).Compile()
    $unavailable = if ($isBoolean) { $false } else { -1 }
    $register.MakeGenericMethod($valueType).Invoke(
        $plugin, [object[]]@($parameter[0], $parameter[1], $current, $fallback, $unavailable)) | Out-Null

    $setting = $state.Values[$parameter[1]]
    $setting.AutoUpdateEnabled = $false
    if ($isBoolean) { $setting.DefaultBoolean = $true } else { $setting.DefaultValue = 321 }
    $base = 'BDHEnhancedControlsPlugin.' + $parameter[0]
    if ($manager.GetPropertyValue($base + '.Dynamic') -ne $false -or
        $manager.GetPropertyValue($base + '.Current') -ne $unavailable -or
        $manager.GetPropertyValue($base + '.Fallback') -ne $(if ($isBoolean) { $true } else { 321 })) {
        throw "Unexpected properties for $($parameter[0])."
    }
    $setting.AutoUpdateEnabled = $true
    if ($manager.GetPropertyValue($base + '.Dynamic') -ne $true) {
        throw "Dynamic state did not update for $($parameter[0])."
    }
    foreach ($suffix in @('Dynamic', 'Current', 'Fallback')) {
        $legacy = 'BdhExternalControlsPlugin.' + $parameter[0] + '.' + $suffix
        if ($manager.GetPropertyValue($legacy) -ne $manager.GetPropertyValue($base + '.' + $suffix)) {
            throw "Renamed plugin alias $legacy does not match the new property."
        }
    }
}

$officialPluginType = $official.GetType('User.ActiveShifter.DevicePlugin', $true)
$officialPlugin = [Activator]::CreateInstance($officialPluginType)
$device = [Activator]::CreateInstance($deviceType)
$officialPluginType.GetField('Settings').SetValue($officialPlugin, $device)
$instanceType = $simhub.GetType('SimHub.Plugins.PluginInstance', $true)
$instance = [Activator]::CreateInstance($instanceType, [object[]]@($officialPlugin))
$pluginsField = $managerType.GetField('plugins', [Reflection.BindingFlags]'Instance,NonPublic')
$plugins = $pluginsField.GetValue($manager)
$plugins.Add($instance)
$device.GrindingStrength = 750
$device.IsEnabled = $true
if ($manager.GetPropertyValue('BDHEnhancedControlsPlugin.GrindingStrength.Current') -ne 750 -or
    $manager.GetPropertyValue('BDHEnhancedControlsPlugin.Haptics.Current') -ne $true) {
    throw 'Current properties did not read the official plugin settings.'
}

$pluginType.GetMethod('RegisterAutoUpdateProperty', $flags).Invoke(
    $plugin, [object[]]@('Haptics')) | Out-Null
$pluginType.GetMethod('RegisterSettingProperty', $flags).MakeGenericMethod([bool]).Invoke(
    $plugin, [object[]]@('HapticsEnabled', $current, $false)) | Out-Null
$fallbackValue = [Linq.Expressions.Expression]::Property(
    [Linq.Expressions.Expression]::Constant($state.Values['Haptics'], $conditionalType), 'DefaultBoolean')
$fallbackDelegate = [Linq.Expressions.Expression]::Lambda(
    [Func[bool]], $fallbackValue, [Linq.Expressions.ParameterExpression[]]@()).Compile()
$pluginType.GetMethod('RegisterDefaultsProperty', $flags).MakeGenericMethod([bool]).Invoke(
    $plugin, [object[]]@('Haptics', $fallbackDelegate, $false)) | Out-Null
foreach ($suffixes in @(
    @('AutoUpdateEnabled.Haptics', 'Haptics.Dynamic'),
    @('HapticsEnabled', 'Haptics.Current'),
    @('Defaults.Haptics', 'Haptics.Fallback')
)) {
    if ($manager.GetPropertyValue('BDHEnhancedControlsPlugin.' + $suffixes[0]) -ne
        $manager.GetPropertyValue('BDHEnhancedControlsPlugin.' + $suffixes[1])) {
        throw "Legacy alias $($suffixes[0]) does not match $($suffixes[1])."
    }
}

$names = [Collections.Generic.List[string]]::new()
@(
    'BDHEnhancedControlsPlugin.GrindingStrength.Fallback',
    'BDHEnhancedControlsPlugin.GrindingStrength.Current',
    'BDHEnhancedControlsPlugin.GrindingStrength.Dynamic',
    'BDHEnhancedControlsPlugin.GrindingStrength',
    'BDHEnhancedControlsPlugin.Defaults.GrindingStrength',
    'BDHEnhancedControlsPlugin.AutoUpdateEnabled.Grinding Strength',
    'BDHEnhancedControlsPlugin.Haptics.Current',
    'BDHEnhancedControlsPlugin.HapticsEnabled',
    'BDHEnhancedControlsPlugin.ShifterConnected',
    'OtherPlugin.GrindingStrength.Current'
) | ForEach-Object { $names.Add($_) }
$displayed = $pluginType.GetMethod('GetDisplayedPropertyNames', $staticFlags).Invoke(
    $null, [object[]]@($names, 'BDHEnhancedControlsPlugin.'))
$expected = @(
    'BDHEnhancedControlsPlugin.ShifterConnected',
    'BDHEnhancedControlsPlugin.GrindingStrength.Dynamic',
    'BDHEnhancedControlsPlugin.GrindingStrength.Current',
    'BDHEnhancedControlsPlugin.GrindingStrength.Fallback',
    'BDHEnhancedControlsPlugin.Haptics.Current'
)
if (($displayed -join '|') -ne ($expected -join '|')) {
    throw "Unexpected displayed property order: $($displayed -join ', ')"
}

Write-Output 'Parameter property tests passed.'
