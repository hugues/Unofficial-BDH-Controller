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
$simhub = [Reflection.Assembly]::LoadFrom((Join-Path $SimHubPath 'SimHub.Plugins.dll'))
$official = [Reflection.Assembly]::LoadFrom((Join-Path $SimHubPath 'User.ActiveShifter.dll'))
$pluginType = $assembly.GetType('User.BDHEnhancedControls.BDHEnhancedControlsPlugin', $true)
$deviceType = $official.GetType('User.ActiveShifter.DeviceSettings', $true)
$formulaType = $simhub.GetType('SimHub.Plugins.OutputPlugins.Dash.WPFUI.FormulaPicker', $true)
$expressionType = $simhub.GetType('SimHub.Plugins.OutputPlugins.Dash.GLCDTemplating.ExpressionValue', $true)
$interpreterType = $simhub.GetType('SimHub.Plugins.OutputPlugins.Dash.GLCDTemplating.Interpreter', $true)
$flags = [Reflection.BindingFlags]'Instance,NonPublic'
$refreshType = [Collections.Generic.List``1].MakeGenericType([Action``1].MakeGenericType($deviceType))
$readType = [Func``2].MakeGenericType($deviceType, [object])
$parameter = [Linq.Expressions.Expression]::Parameter($deviceType, 'settings')
$read = [Linq.Expressions.Expression]::Lambda(
    $readType, [Linq.Expressions.Expression]::Constant([object]0, [object]),
    [Linq.Expressions.ParameterExpression[]]@($parameter)).Compile()
$application = New-Object System.Windows.Application
$theme = New-Object System.Windows.ResourceDictionary
$theme.Source = New-Object Uri('pack://application:,,,/SimHub.Plugins;component/Themes/Generic.xaml')
$application.Resources.MergedDictionaries.Add($theme)
$plugin = [Activator]::CreateInstance($pluginType)
$setting = $pluginType.GetField('_dynamicSettings', $flags).GetValue($plugin).Values['Grinding Strength']
$parent = New-Object System.Windows.Controls.StackPanel
$bindings = New-Object System.Windows.Controls.StackPanel
$refresh = [Activator]::CreateInstance($refreshType)
$pluginType.GetMethod('AddDynamicEditor', $flags).Invoke($plugin, [object[]]@(
    $parent.PSObject.BaseObject, 'Grinding Strength', 'Grinding Strength', $false, $read, $true,
    $refresh, $bindings.PSObject.BaseObject)) | Out-Null
$details = $parent.Children[0].Child.Children[1]
$conditionBorder = $details.Children[0].Children[1]
$bindingBorder = $details.Children[1]
if ($null -ne $conditionBorder.Background -or
    $null -eq $bindingBorder.Background -or
    -not [object]::ReferenceEquals($bindingBorder.Child, $bindings)) {
    throw 'Only the bindings section should have a background.'
}
$section = $conditionBorder.Child
$list = $section.Children[1]
$add = $section.Children[2]
if ($list.GetType().Name -ne 'SHRoundedStackContainer' -or $add.GetType().Name -ne 'SHButtonSecondary') {
    throw 'The condition list must use SimHub controls.'
}
if ($list.SeparatorThickness -ne 0 -or
    $add.HorizontalAlignment -ne [System.Windows.HorizontalAlignment]::Left) {
    throw 'The list separators must not cross rows and the add button must not fill the list.'
}
function Click-Button($button) {
    $button.RaiseEvent((New-Object System.Windows.RoutedEventArgs([System.Windows.Controls.Button]::ClickEvent)))
}
Click-Button $add
Click-Button $add
if ($setting.Conditions.Count -ne 2 -or $list.Children.Count -ne 2) {
    throw 'Adding conditions did not update both model and list.'
}
$first = $list.Children[0]
$second = $list.Children[1]
$firstCondition = $setting.Conditions[0]
$secondCondition = $setting.Conditions[1]
$checkbox = $first.Children | Where-Object { $_.GetType().Name -eq 'SHToggleCheckbox' }
$pickers = @($first.Children | Where-Object { $formulaType.IsInstanceOfType($_) })
$delete = $first.Children | Where-Object { $_.GetType().Name -eq 'SHButtonChromeless' }
if ($null -eq $checkbox -or $pickers.Count -ne 2 -or $null -eq $delete) {
    throw 'Condition row is missing a native toggle, formula editor, or delete button.'
}
$checkbox.IsChecked = $false
if ($firstCondition.Enabled) { throw 'Disabling a condition did not update the model.' }
$checkbox.IsChecked = $true
if (-not $firstCondition.Enabled) { throw 'Enabling a condition did not update the model.' }
$expression = [Activator]::CreateInstance($expressionType,
    [object[]]@('[Gear] > 0', [Enum]::Parse($interpreterType, 'NCalc')))
$pickers[0].Expression = $expression
if ($firstCondition.ConditionFormula.Expression -ne '[Gear] > 0') {
    throw 'Editing a condition formula did not update the model.'
}
$multiline = [Activator]::CreateInstance($expressionType,
    [object[]]@("first line`r`nsecond line`r`nthird line", [Enum]::Parse($interpreterType, 'NCalc')))
$pickers[1].Expression = $multiline
$pickers[1].Measure((New-Object System.Windows.Size(400, [double]::PositiveInfinity)))
if ($pickers[1].DesiredSize.Height -le 30) {
    throw 'The SimHub formula editor did not grow to display multiline expressions.'
}
$activeField = $setting.GetType().GetField('ActiveCondition', $flags)
$activeField.SetValue($setting, $firstCondition)
$device = [Activator]::CreateInstance($deviceType)
foreach ($action in $refresh) { $action.Invoke($device) }
if ($null -eq $first.Background -or $null -ne $second.Background) {
    throw 'The active condition was not highlighted.'
}
$moved = $pluginType.GetMethod('MoveCondition', [Reflection.BindingFlags]'Static,NonPublic').Invoke(
    $null, [object[]]@($list, $setting, $first, $second, $true))
if (-not $moved -or -not [object]::ReferenceEquals($setting.Conditions[0], $secondCondition) -or
    -not [object]::ReferenceEquals($list.Children[1], $first) -or $null -ne $activeField.GetValue($setting)) {
    throw 'Reordering did not preserve list/model order or clear the active condition.'
}
Click-Button $delete
if ($setting.Conditions.Count -ne 1 -or $list.Children.Count -ne 1 -or
    -not [object]::ReferenceEquals($setting.Conditions[0], $secondCondition)) {
    throw 'Deleting a reordered condition removed the wrong row.'
}
$lastDelete = $second.Children | Where-Object { $_.GetType().Name -eq 'SHButtonChromeless' }
Click-Button $lastDelete
if ($setting.Conditions.Count -ne 0 -or $list.Children.Count -ne 0 -or $setting.AutoUpdateEnabled) {
    throw 'Deleting the last condition must disable dynamic mode.'
}
Write-Output 'Condition editor tests passed.'
