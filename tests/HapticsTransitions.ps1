param(
    [string]$SimHubPath = "${env:ProgramFiles(x86)}\SimHub"
)

$ErrorActionPreference = 'Stop'
$pluginPath = Join-Path (Split-Path -Parent $PSScriptRoot) 'bin\Release\net481\User.BDHExternalControls.dll'
if (-not (Test-Path -LiteralPath $pluginPath)) {
    throw "Build the plugin in Release mode before running this test: $pluginPath"
}

$resolveAssembly = {
    param($sender, $eventArgs)
    $name = (New-Object System.Reflection.AssemblyName($eventArgs.Name)).Name + '.dll'
    $path = Join-Path $SimHubPath $name
    if (Test-Path -LiteralPath $path) {
        return [Reflection.Assembly]::LoadFrom($path)
    }
    return $null
}
[AppDomain]::CurrentDomain.add_AssemblyResolve($resolveAssembly)
Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase
$assembly = [Reflection.Assembly]::LoadFrom($pluginPath)
$officialAssembly = [Reflection.Assembly]::LoadFrom((Join-Path $SimHubPath 'User.ActiveShifter.dll'))
$pluginType = $assembly.GetType('User.BDHExternalControls.BdhExternalControlsPlugin', $true)
$settingsType = $officialAssembly.GetType('User.ActiveShifter.DeviceSettings', $true)
$flags = [Reflection.BindingFlags]'Instance,NonPublic'
$settingsField = $pluginType.GetField('_automaticSettings', $flags)
$pendingSend = $pluginType.GetField('_automaticSendPending', $flags)
$transition = $pluginType.GetMethod('TransitionHapticsAutoUpdate', $flags)
$update = $pluginType.GetMethod('UpdateAutomaticSettings', $flags)
$restore = $pluginType.GetMethod('RestorePendingHaptics', $flags)

function New-Fixture {
    $plugin = [Activator]::CreateInstance($pluginType)
    $settings = [Activator]::CreateInstance($settingsType)
    return @{
        Plugin = $plugin
        Settings = $settings
        Haptics = $settingsField.GetValue($plugin).Values['Haptics']
    }
}

function Set-Automatic($fixture, [bool]$enabled, $settings) {
    $transition.Invoke($fixture.Plugin, [object[]]@($enabled, $settings)) | Out-Null
}

foreach ($initial in @($true, $false)) {
    $f = New-Fixture
    $f.Haptics.AutoUpdateEnabled = $false
    $f.Haptics.DefaultBoolean = -not $initial
    $f.Settings.IsEnabled = $initial
    Set-Automatic $f $true $f.Settings
    $update.Invoke($f.Plugin, [object[]]@($f.Settings)) | Out-Null
    if ($f.Settings.IsEnabled -eq $initial) {
        throw 'Automatic haptics did not apply the fallback value.'
    }
    Set-Automatic $f $false $f.Settings
    if ($f.Settings.IsEnabled -ne $initial -or -not $pendingSend.GetValue($f.Plugin)) {
        throw 'Disabling automatic haptics did not restore and queue the original state.'
    }
}

$f = New-Fixture
$f.Settings.IsEnabled = $true
Set-Automatic $f $false $f.Settings
if ($f.Settings.IsEnabled) {
    throw 'Disabling without a saved state must restore Off.'
}

$f = New-Fixture
$f.Settings.IsEnabled = $true
$f.Haptics.DefaultBoolean = $false
$update.Invoke($f.Plugin, [object[]]@($f.Settings)) | Out-Null
Set-Automatic $f $false $f.Settings
if (-not $f.Settings.IsEnabled) {
    throw 'Automatic mode did not capture the state on startup.'
}

$f = New-Fixture
$f.Haptics.AutoUpdateEnabled = $false
$f.Settings.IsEnabled = $true
Set-Automatic $f $true $f.Settings
$f.Settings.IsEnabled = $false
Set-Automatic $f $false $null
Set-Automatic $f $true $null
$restore.Invoke($f.Plugin, [object[]]@($f.Settings)) | Out-Null
$update.Invoke($f.Plugin, [object[]]@($f.Settings)) | Out-Null
Set-Automatic $f $false $f.Settings
if (-not $f.Settings.IsEnabled) {
    throw 'Deferred restoration was lost after rapid toggles.'
}

$saved = $settingsField.GetValue($f.Plugin)
$saved.Values['Global Haptics Enable'] = [Activator]::CreateInstance(
    $assembly.GetType('User.BDHExternalControls.ConditionalValue', $true))
$saved.EnsureDefaults()
if ($saved.Values.ContainsKey('Global Haptics Enable')) {
    throw 'Legacy global haptics settings were not removed.'
}

Write-Output 'Haptics transition tests passed.'
