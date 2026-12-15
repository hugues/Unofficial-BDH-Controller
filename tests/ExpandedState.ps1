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
[Reflection.Assembly]::LoadFrom((Join-Path $SimHubPath 'Newtonsoft.Json.dll')) | Out-Null
$assembly = [Reflection.Assembly]::LoadFrom($pluginPath)
$official = [Reflection.Assembly]::LoadFrom((Join-Path $SimHubPath 'User.ActiveShifter.dll'))
$pluginType = $assembly.GetType('User.BDHEnhancedControls.BDHEnhancedControlsPlugin', $true)
$stateType = $assembly.GetType('User.BDHEnhancedControls.DynamicSettings', $true)
$deviceType = $official.GetType('User.ActiveShifter.DeviceSettings', $true)
$flags = [Reflection.BindingFlags]'Instance,NonPublic'
$stateField = $pluginType.GetField('_dynamicSettings', $flags)
$editor = $pluginType.GetMethod('AddDynamicEditor', $flags)
$refreshType = [Collections.Generic.List``1].MakeGenericType([Action``1].MakeGenericType($deviceType))
$readType = [Func``2].MakeGenericType($deviceType, [object])
$parameter = [Linq.Expressions.Expression]::Parameter($deviceType, 'settings')
$read = [Linq.Expressions.Expression]::Lambda(
    $readType, [Linq.Expressions.Expression]::Constant([object]0, [object]),
    [Linq.Expressions.ParameterExpression[]]@($parameter)).Compile()
$application = New-Object System.Windows.Application

function New-Block($plugin, [string]$name, [bool]$isBoolean) {
    $parent = New-Object System.Windows.Controls.StackPanel
    $bindings = New-Object System.Windows.Controls.StackPanel
    $refresh = [Activator]::CreateInstance($refreshType)
    $editor.Invoke($plugin, [object[]]@(
        $parent.PSObject.BaseObject, $name, $name, $isBoolean, $read, $true,
        $refresh, $bindings.PSObject.BaseObject)) | Out-Null
    $header = $parent.Children[0].Child.Children[0]
    return ($header.Children | Where-Object { $_ -is [System.Windows.Controls.Expander] } | Select-Object -First 1)
}

$plugin = [Activator]::CreateInstance($pluginType)
$state = $stateField.GetValue($plugin)
$numeric = New-Block $plugin 'Grinding Strength' $false
$haptics = New-Block $plugin 'Haptics' $true
if ($numeric.IsExpanded -or $haptics.IsExpanded) {
    throw 'New blocks should initially be collapsed.'
}

$numeric.IsExpanded = $true
$haptics.IsExpanded = $true
$haptics.IsExpanded = $false
if (-not $state.Values['Grinding Strength'].IsExpanded -or $state.Values['Haptics'].IsExpanded) {
    throw 'Expander changes were not saved independently in the settings.'
}

$json = [Newtonsoft.Json.JsonConvert]::SerializeObject($state)
$restored = [Newtonsoft.Json.JsonConvert]::DeserializeObject($json, $stateType)
$restored.EnsureDefaults()
$restarted = [Activator]::CreateInstance($pluginType)
$stateField.SetValue($restarted, $restored)
$numeric = New-Block $restarted 'Grinding Strength' $false
$haptics = New-Block $restarted 'Haptics' $true
if (-not $numeric.IsExpanded -or $haptics.IsExpanded) {
    throw 'Blocks did not restore their saved expansion states.'
}
$numeric.IsExpanded = $false
if ($restored.Values['Grinding Strength'].IsExpanded) {
    throw 'A restored block did not save its subsequent collapsed state.'
}

$legacy = [Newtonsoft.Json.JsonConvert]::DeserializeObject(
    '{"Values":{"Grinding Strength":{"DefaultValue":123}}}', $stateType)
$legacy.EnsureDefaults()
if ($legacy.Values['Grinding Strength'].IsExpanded -or $legacy.Values['Grinding Strength'].DefaultValue -ne 123) {
    throw 'Legacy settings did not preserve their values and default to collapsed.'
}

$plugin = [Activator]::CreateInstance($pluginType)
$state = $stateField.GetValue($plugin)
$parent = New-Object System.Windows.Controls.StackPanel
$refresh = [Activator]::CreateInstance($refreshType)
$pluginType.GetMethod('AddHapticsSection', $flags).Invoke(
    $plugin, [object[]]@($parent.PSObject.BaseObject, $refresh)) | Out-Null
$layout = $parent.Children[0].Child
$header = $layout.Children[0]
$toggle = $header.Children | Where-Object {
    $_ -is [System.Windows.Controls.Border] -and [System.Windows.Controls.Grid]::GetColumn($_) -eq 1
} | Select-Object -First 1
if ($null -eq $toggle) { throw 'The haptics value toggle is missing.' }
$event = New-Object System.Windows.Input.MouseButtonEventArgs(
    [System.Windows.Input.Mouse]::PrimaryDevice, 0, [System.Windows.Input.MouseButton]::Left)
$event.RoutedEvent = [System.Windows.UIElement]::MouseLeftButtonDownEvent
$toggle.RaiseEvent($event)
if (-not $state.Values['Haptics'].DefaultBoolean) {
    throw 'The haptics value toggle did not change the dynamic fallback.'
}
$details = $layout.Children[1]
$bindingPanel = $details.Children[1].Children[0]
$names = @($bindingPanel.Children | ForEach-Object { $_.ActionName })
if ($names -notcontains 'BDHEnhancedControlsPlugin.Toggle Haptics Value' -or
    $names -notcontains 'BDHEnhancedControlsPlugin.Toggle Haptics') {
    throw 'The separate haptics value and dynamic bindings are missing.'
}

Write-Output 'Expanded state tests passed.'
