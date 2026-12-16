param(
    [string]$SimHubPath = "${env:ProgramFiles(x86)}\SimHub"
)

$ErrorActionPreference = 'Stop'
$pluginPath = Join-Path (Split-Path -Parent $PSScriptRoot) 'bin\Release\net481\User.BDHEnhancedControls.dll'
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
$deviceType = $official.GetType('User.ActiveShifter.DeviceSettings', $true)
$flags = [Reflection.BindingFlags]'Instance,NonPublic'
$refreshType = [Collections.Generic.List``1].MakeGenericType([Action``1].MakeGenericType($deviceType))
$application = New-Object System.Windows.Application
$plugin = [Activator]::CreateInstance($pluginType)
$parent = New-Object System.Windows.Controls.StackPanel
$refresh = [Activator]::CreateInstance($refreshType)
$pluginType.GetMethod('AddHapticsSection', $flags).Invoke(
    $plugin, [object[]]@($parent.PSObject.BaseObject, $refresh)) | Out-Null
$details = $parent.Children[0].Child.Children[1]
$names = @($details.Children[1].Child.Children | ForEach-Object { $_.ActionName })
if ($names -notcontains 'BDHEnhancedControlsPlugin.Toggle Dynamic Haptics' -or
    $names -notcontains 'BDHEnhancedControlsPlugin.Toggle Haptics') {
    throw 'Haptics bindings must reference the registered value and dynamic actions.'
}
$simhub = [Reflection.Assembly]::LoadFrom((Join-Path $SimHubPath 'SimHub.Plugins.dll'))
$managerType = $simhub.GetType('SimHub.Plugins.PluginManager', $true)
$manager = [Activator]::CreateInstance($managerType)
$officialPluginType = $official.GetType('User.ActiveShifter.DevicePlugin', $true)
$officialPlugin = [Activator]::CreateInstance($officialPluginType)
$device = [Activator]::CreateInstance($deviceType)
$officialPluginType.GetField('Settings').SetValue($officialPlugin, $device)
$instanceType = $simhub.GetType('SimHub.Plugins.PluginInstance', $true)
$instance = [Activator]::CreateInstance($instanceType, [object[]]@($officialPlugin))
$managerType.GetField('plugins', $flags).GetValue($manager).Add($instance)
$plugin.PluginManager = $manager
$setting = $pluginType.GetField('_dynamicSettings', $flags).GetValue($plugin).Values['Haptics']
$header = $parent.Children[0].Child.Children[0]
$toggle = $header.Children | Where-Object {
    $_ -is [System.Windows.Controls.Border] -and [System.Windows.Controls.Grid]::GetColumn($_) -eq 1
} | Select-Object -First 1
$actions = $details.Children[0].Children[0].Child.Children[2]
$fallback = $actions.Children | Where-Object { $_ -is [System.Windows.Controls.CheckBox] } | Select-Object -First 1

function Refresh-Controls {
    foreach ($action in $refresh) { $action.Invoke($device) }
    $knob = $toggle.Child.Children[0]
    $knob.BeginAnimation([System.Windows.Controls.Canvas]::LeftProperty, $null)
    return [System.Windows.Controls.Canvas]::GetLeft($knob)
}

$setting.DefaultBoolean = $true
$device.IsEnabled = $false
if ((Refresh-Controls) -ne 2 -or $toggle.IsEnabled) {
    throw 'Dynamic toggle must show the current off state and remain disabled, even with fallback on.'
}
if ($fallback.Content -ne 'Enabled') { throw 'Checked fallback should display Enabled.' }
$device.IsEnabled = $true
$setting.DefaultBoolean = $false
if ((Refresh-Controls) -ne 28 -or $toggle.IsEnabled) {
    throw 'Dynamic toggle must show the current on state, independently of fallback.'
}
if ($fallback.Content -ne 'Disabled') { throw 'Unchecked fallback should display Disabled.' }
$fallback.IsChecked = $true
if (-not $setting.DefaultBoolean -or $fallback.Content -ne 'Enabled') {
    throw 'Checking the fallback did not update its value and label.'
}
$fallback.IsChecked = $false
if ($setting.DefaultBoolean -or $fallback.Content -ne 'Disabled') {
    throw 'Unchecking the fallback did not update its value and label.'
}
$setting.AutoUpdateEnabled = $false
if ((Refresh-Controls) -ne 28 -or -not $toggle.IsEnabled) {
    throw 'Manual toggle must show the current state and be enabled.'
}
$event = New-Object System.Windows.Input.MouseButtonEventArgs(
    [System.Windows.Input.Mouse]::PrimaryDevice, 0, [System.Windows.Input.MouseButton]::Left)
$event.RoutedEvent = [System.Windows.UIElement]::MouseLeftButtonDownEvent
$toggle.RaiseEvent($event)
$pluginType.GetMethod('UpdateDynamicSettings', $flags).Invoke($plugin, [object[]]@($device)) | Out-Null
if ($device.IsEnabled -or (Refresh-Controls) -ne 2 -or $setting.DefaultBoolean) {
    throw 'Manual toggle must change the current state without changing the fallback.'
}
$setting.AutoUpdateEnabled = $true
$toggle.RaiseEvent($event)
if ($setting.DefaultBoolean) {
    throw 'A stale enabled control must not change the fallback after dynamic mode is activated.'
}
Write-Output 'Haptics binding checks passed.'
