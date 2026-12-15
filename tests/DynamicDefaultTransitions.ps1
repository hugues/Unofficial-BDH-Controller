param(
    [string]$SimHubPath = "${env:ProgramFiles(x86)}\SimHub"
)

$ErrorActionPreference = 'Stop'
$pluginPath = Join-Path (Split-Path -Parent $PSScriptRoot) 'bin\Release\net481\User.BDHExternalControls.dll'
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
$assembly = [Reflection.Assembly]::LoadFrom($pluginPath)
$officialAssembly = [Reflection.Assembly]::LoadFrom((Join-Path $SimHubPath 'User.ActiveShifter.dll'))
$pluginType = $assembly.GetType('User.BDHExternalControls.BdhExternalControlsPlugin', $true)
$conditionType = $assembly.GetType('User.BDHExternalControls.Condition', $true)
$settingsType = $officialAssembly.GetType('User.ActiveShifter.DeviceSettings', $true)
$flags = [Reflection.BindingFlags]'Instance,NonPublic'
$settingsField = $pluginType.GetField('_dynamicSettings', $flags)
$setAutoUpdate = $pluginType.GetMethod('SetAutoUpdate', $flags)
$update = $pluginType.GetMethod('UpdateDynamicSettings', $flags)

foreach ($parameter in @(
    @('Clutch Biting Point', 'ClutchBitingPoint'),
    @('Grinding Strength', 'GrindingStrength'),
    @('Retention Strength', 'RetentionStrength'),
    @('Unengaged RPM Strength', 'UnengagedRevolutionsStrength'),
    @('Engaged RPM Strength', 'EngagedRevolutionsStrength'),
    @('Spring Strength', 'SpringStrength')
)) {
    $plugin = [Activator]::CreateInstance($pluginType)
    $device = [Activator]::CreateInstance($settingsType)
    $setting = $settingsField.GetValue($plugin).Values[$parameter[0]]
    $setting.DefaultValue = 200
    $setting.OverrideValue = 900
    if ($parameter[0] -ne 'Clutch Biting Point') {
        $condition = [Activator]::CreateInstance($conditionType)
        $setting.Conditions.Add($condition)
        $setting.GetType().GetField('ActiveCondition', $flags).SetValue($setting, $condition)
    }
    $device.($parameter[1]) = 700

    $setAutoUpdate.Invoke($plugin, [object[]]@($null, $parameter[0], $false)) | Out-Null
    if ($setting.AutoUpdateEnabled -or $setting.OverrideValue -ne 200 -or
        $null -ne $setting.GetType().GetField('ActiveCondition', $flags).GetValue($setting)) {
        throw "Disabling $($parameter[0]) did not select its fallback value."
    }
    $update.Invoke($plugin, [object[]]@($device)) | Out-Null
    if ($device.($parameter[1]) -ne 200) {
        throw "The fallback value was not applied for $($parameter[0])."
    }

    $device.($parameter[1]) = 300
    $update.Invoke($plugin, [object[]]@($device)) | Out-Null
    if ($device.($parameter[1]) -ne 300) {
        throw "The fallback value was reapplied after switching to manual mode."
    }
}

$plugin = [Activator]::CreateInstance($pluginType)
$device = [Activator]::CreateInstance($settingsType)
$setting = $settingsField.GetValue($plugin).Values['Grinding Strength']
$setting.DefaultValue = 200
$device.GrindingStrength = 700
$setAutoUpdate.Invoke($plugin, [object[]]@($null, 'Grinding Strength', $false)) | Out-Null
$setting.OverrideValue = 250
$update.Invoke($plugin, [object[]]@($device)) | Out-Null
if ($device.GrindingStrength -ne 250) {
    throw 'A newer manual value was overwritten by a pending fallback.'
}

$condition = [Activator]::CreateInstance($conditionType)
$condition.Enabled = $false
$setting.Conditions.Add($condition)
$setAutoUpdate.Invoke($plugin, [object[]]@($null, 'Grinding Strength', $true)) | Out-Null
$setAutoUpdate.Invoke($plugin, [object[]]@($null, 'Grinding Strength', $false)) | Out-Null
$setAutoUpdate.Invoke($plugin, [object[]]@($null, 'Grinding Strength', $true)) | Out-Null
$device.GrindingStrength = 700
$setting.DefaultValue = 400
$update.Invoke($plugin, [object[]]@($device)) | Out-Null
if ($device.GrindingStrength -ne 400) {
    throw 'A pending manual value was applied after dynamic mode was re-enabled.'
}

Write-Output 'Dynamic default transition tests passed.'
