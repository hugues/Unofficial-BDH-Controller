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
    if (Test-Path -LiteralPath $path) { return [Reflection.Assembly]::LoadFrom($path) }
    return $null
})
Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase
$assembly = [Reflection.Assembly]::LoadFrom($pluginPath)
$official = [Reflection.Assembly]::LoadFrom((Join-Path $SimHubPath 'User.ActiveShifter.dll'))
$pluginType = $assembly.GetType('User.BDHEnhancedControls.BDHEnhancedControlsPlugin', $true)
$settingsType = $official.GetType('User.ActiveShifter.DeviceSettings', $true)
$conditionType = $assembly.GetType('User.BDHEnhancedControls.Condition', $true)
$flags = [Reflection.BindingFlags]'Instance,NonPublic'
$settingsField = $pluginType.GetField('_dynamicSettings', $flags)
$setDynamic = $pluginType.GetMethod('SetAutoUpdate', $flags)
$toggle = $pluginType.GetMethod('ToggleHaptics', $flags)
$update = $pluginType.GetMethod('UpdateDynamicSettings', $flags)

function New-Fixture {
    $plugin = [Activator]::CreateInstance($pluginType)
    return @{
        Plugin = $plugin
        Device = [Activator]::CreateInstance($settingsType)
        Haptics = $settingsField.GetValue($plugin).Values['Haptics']
    }
}
function Set-Dynamic($fixture, [bool]$enabled) {
    $setDynamic.Invoke($fixture.Plugin, [object[]]@($null, 'Haptics', $enabled)) | Out-Null
}
function Update($fixture) {
    return $update.Invoke($fixture.Plugin, [object[]]@($fixture.Device))
}
function Toggle($fixture, $device) {
    $toggle.Invoke($fixture.Plugin, [object[]]@($device)) | Out-Null
}

foreach ($fallback in @($true, $false)) {
    $f = New-Fixture
    $f.Haptics.DefaultBoolean = $fallback
    $f.Device.IsEnabled = $true
    Set-Dynamic $f $false
    if ($f.Haptics.AutoUpdateEnabled -or $f.Haptics.OverrideBoolean -ne $false -or
        $f.Haptics.DefaultBoolean -ne $fallback) {
        throw 'Disabling dynamic haptics did not select Off while preserving fallback.'
    }
    if (-not (Update $f) -or $f.Device.IsEnabled) {
        throw 'Disabling dynamic haptics did not apply Off.'
    }
    $f.Device.IsEnabled = $true
    Update $f | Out-Null
    if (-not $f.Device.IsEnabled) {
        throw 'Off was applied repeatedly in manual mode.'
    }
}

$f = New-Fixture
$f.Haptics.DefaultBoolean = $false
$f.Device.IsEnabled = $true
Toggle $f $f.Device
if (-not $f.Haptics.DefaultBoolean -or -not $f.Haptics.AutoUpdateEnabled) {
    throw 'Toggling in dynamic mode must change only the fallback.'
}
Update $f | Out-Null
if (-not $f.Device.IsEnabled) { throw 'Dynamic fallback was not applied.' }

$f = New-Fixture
$f.Haptics.DefaultBoolean = $true
$condition = [Activator]::CreateInstance($conditionType)
$condition.Enabled = $false
$f.Haptics.Conditions.Add($condition)
Set-Dynamic $f $false
Update $f | Out-Null
$f.Device.IsEnabled = $false
Toggle $f $f.Device
Update $f | Out-Null
if (-not $f.Device.IsEnabled -or -not $f.Haptics.DefaultBoolean) {
    throw 'Manual toggle must invert the official value without changing the fallback.'
}
Toggle $f $f.Device
Toggle $f $f.Device
Update $f | Out-Null
if (-not $f.Device.IsEnabled) { throw 'Rapid manual toggles did not cancel each other.' }

$f.Haptics.DefaultBoolean = $false
Set-Dynamic $f $true
Update $f | Out-Null
if ($f.Device.IsEnabled -or -not $f.Haptics.AutoUpdateEnabled) {
    throw 'Enabling dynamic mode did not resume evaluation.'
}
Set-Dynamic $f $false
Toggle $f $f.Device
Update $f | Out-Null
if (-not $f.Device.IsEnabled) {
    throw 'A pending fallback overwrote a newer manual toggle.'
}

$profile = [Activator]::CreateInstance($assembly.GetType('User.BDHEnhancedControls.ParameterProfile', $true))
$profileHaptics = [Activator]::CreateInstance($assembly.GetType('User.BDHEnhancedControls.ConditionalValue', $true))
$profileHaptics.AutoUpdateEnabled = $false
$profileHaptics.DefaultBoolean = $false
$profile.Values.Add('Haptics', $profileHaptics)
$pluginType.GetMethod('ApplyProfile', $flags).Invoke($f.Plugin, [object[]]@($profile)) | Out-Null
Update $f | Out-Null
if ($f.Device.IsEnabled) { throw 'Loading a manual profile did not apply its haptics fallback.' }

$simhub = [Reflection.Assembly]::LoadFrom((Join-Path $SimHubPath 'SimHub.Plugins.dll'))
$managerType = $simhub.GetType('SimHub.Plugins.PluginManager', $true)
$manager = [Activator]::CreateInstance($managerType)
$managerType.GetField('Instance', [Reflection.BindingFlags]'Static,Public,NonPublic').SetValue($null, $manager)
$f = New-Fixture
$f.Plugin.PluginManager = $manager
$pluginType.GetMethod('RegisterHapticsActions', $flags).Invoke($f.Plugin, @()) | Out-Null
$actions = $managerType.GetField('GeneratedActions', $flags).GetValue($manager)
$valueAction = @($actions.Values | Where-Object {
    $_.PluginName -eq 'BDHEnhancedControlsPlugin' -and $_.ActionName -eq 'Toggle Haptics'
})
$dynamicAction = @($actions.Values | Where-Object {
    $_.PluginName -eq 'BDHEnhancedControlsPlugin' -and $_.ActionName -eq 'Toggle Dynamic Haptics'
})
if ($valueAction.Count -ne 1 -or $dynamicAction.Count -ne 1) {
    throw 'The separate haptics value and dynamic actions were not registered.'
}
$valueAction[0].ActionStart.Invoke($manager, '')
if (-not $f.Haptics.DefaultBoolean -or -not $f.Haptics.AutoUpdateEnabled) {
    throw 'The haptics value action did not toggle the dynamic fallback.'
}
$dynamicAction[0].ActionStart.Invoke($manager, '')
if ($f.Haptics.AutoUpdateEnabled) {
    throw 'The existing haptics action no longer toggles dynamic mode.'
}
$legacyAction = @($actions.Values | Where-Object {
    $_.PluginName -eq 'BdhExternalControlsPlugin' -and $_.ActionName -eq 'Toggle Haptics'
})
if ($legacyAction.Count -ne 1) {
    throw 'The legacy haptics action alias was not registered.'
}

$officialPluginType = $official.GetType('User.ActiveShifter.DevicePlugin', $true)
$officialPlugin = [Activator]::CreateInstance($officialPluginType)
$officialPluginType.GetField('Settings').SetValue($officialPlugin, $f.Device)
$instanceType = $simhub.GetType('SimHub.Plugins.PluginInstance', $true)
$instance = [Activator]::CreateInstance($instanceType, [object[]]@($officialPlugin))
$managerType.GetField('plugins', $flags).GetValue($manager).Add($instance)
$f.Device.IsEnabled = $true
Update $f | Out-Null
if ($f.Device.IsEnabled) { throw 'The dynamic action did not apply Off.' }
$valueAction[0].ActionStart.Invoke($manager, '')
Update $f | Out-Null
if (-not $f.Device.IsEnabled -or -not $f.Haptics.DefaultBoolean) {
    throw 'The value action did not toggle the official value in manual mode.'
}
$legacyAction[0].ActionStart.Invoke($manager, '')
Update $f | Out-Null
if ($f.Device.IsEnabled) { throw 'The legacy value action did not toggle haptics.' }

$f = New-Fixture
$f.Haptics.DefaultBoolean = $true
$f.Device.IsEnabled = $true
$profile = [Activator]::CreateInstance($assembly.GetType('User.BDHEnhancedControls.ParameterProfile', $true))
$profileHaptics = [Activator]::CreateInstance($assembly.GetType('User.BDHEnhancedControls.ConditionalValue', $true))
$profileHaptics.AutoUpdateEnabled = $false
$profileHaptics.DefaultBoolean = $true
$profile.Values.Add('Haptics', $profileHaptics)
$pluginType.GetMethod('ApplyProfile', $flags).Invoke($f.Plugin, [object[]]@($profile)) | Out-Null
Update $f | Out-Null
if ($f.Device.IsEnabled -or -not $f.Haptics.DefaultBoolean) {
    throw 'A profile disabling dynamic haptics must apply Off and retain its fallback.'
}

Write-Output 'Haptics transition tests passed.'
