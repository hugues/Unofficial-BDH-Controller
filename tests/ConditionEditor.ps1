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
$conditionBorder = $details.Children[0].Children[0]
$bindingBorder = $details.Children[1]
if ($null -ne $conditionBorder.Background -or
    $null -eq $bindingBorder.Background -or
    -not [object]::ReferenceEquals($bindingBorder.Child, $bindings)) {
    throw 'Only the bindings section should have a background.'
}
$section = $conditionBorder.Child
$addContainer = $section.Children[0]
$list = $section.Children[1]
$groups = $section.Children[2]
$actions = $section.Children[3]
$addButtons = @($addContainer.Children)
$add = $addButtons[0]
$addGroup = $addButtons[1]
$fallback = $actions.Children | Where-Object { $_.GetType().Name -eq 'NumericUpDown' }
$fallbackLabel = $actions.Children | Where-Object { $_ -is [System.Windows.Controls.TextBlock] }
if ($list.GetType().Name -ne 'SHRoundedStackContainer' -or $add.GetType().Name -ne 'SHButtonSecondary') {
    throw 'The condition list must use SimHub controls.'
}
if ($list.SeparatorThickness -ne 0 -or
    $add.HorizontalAlignment -ne [System.Windows.HorizontalAlignment]::Left) {
    throw 'The list separators must not cross rows and the add button must not fill the list.'
}
function Assert-ActionLayout($row, $button, $label, $control) {
    if ($null -eq $button -or $null -eq $label -or $null -eq $control -or
        [System.Windows.Controls.Grid]::GetColumn($button) -ne 0 -or
        [System.Windows.Controls.Grid]::GetColumn($label) -ne 1 -or
        [System.Windows.Controls.Grid]::GetColumn($control) -ne 2) {
        throw 'Add condition and fallback controls must share the same row.'
    }
    foreach ($width in @(360, 600)) {
        $row.Measure((New-Object System.Windows.Size($width, [double]::PositiveInfinity)))
        $row.Arrange((New-Object System.Windows.Rect(0, 0, $width, $row.DesiredSize.Height)))
        $buttonPoint = $button.TranslatePoint((New-Object System.Windows.Point(0, 0)), $row)
        $labelPoint = $label.TranslatePoint((New-Object System.Windows.Point(0, 0)), $row)
        $inputPoint = $control.TranslatePoint((New-Object System.Windows.Point(0, 0)), $row)
        if ($button.ActualWidth -le 0 -or $label.ActualWidth -le 0 -or $control.ActualWidth -le 0 -or
            [Math]::Abs(($buttonPoint.Y + $button.ActualHeight / 2) - ($inputPoint.Y + $control.ActualHeight / 2)) -gt 1 -or
            [Math]::Abs(($buttonPoint.Y + $button.ActualHeight / 2) - ($labelPoint.Y + $label.ActualHeight / 2)) -gt 1 -or
            $buttonPoint.X + $button.ActualWidth -gt $labelPoint.X -or
            $labelPoint.X + $label.ActualWidth -gt $inputPoint.X -or
            $inputPoint.X + $control.ActualWidth -gt $width + 1) {
            throw "Condition action controls overlap or are misaligned at width $width."
        }
    }
}
$fallbackLabel.Text = 'Valeur de repli'
$hapticsParent = New-Object System.Windows.Controls.StackPanel
$hapticsBindings = New-Object System.Windows.Controls.StackPanel
$hapticsRefresh = [Activator]::CreateInstance($refreshType)
$pluginType.GetMethod('AddDynamicEditor', $flags).Invoke($plugin, [object[]]@(
    $hapticsParent.PSObject.BaseObject, 'Haptics', 'Haptics', $true, $read, $true,
    $hapticsRefresh, $hapticsBindings.PSObject.BaseObject)) | Out-Null
$hapticsSection = $hapticsParent.Children[0].Child.Children[1].Children[0].Children[0].Child
$hapticsAddContainer = $hapticsSection.Children[0]
$hapticsActions = $hapticsSection.Children[3]
$hapticsAddButtons = @($hapticsAddContainer.Children)
$hapticsAdd = $hapticsAddButtons[0]
$hapticsAddGroup = $hapticsAddButtons[1]
$hapticsLabel = $hapticsActions.Children | Where-Object { $_ -is [System.Windows.Controls.TextBlock] }
$hapticsFallback = $hapticsActions.Children | Where-Object { $_ -is [System.Windows.Controls.CheckBox] }
$hapticsSetting = $pluginType.GetField('_dynamicSettings', $flags).GetValue($plugin).Values['Haptics']
$hapticsFallback.IsChecked = $true
if (-not $hapticsSetting.DefaultBoolean) { throw 'The haptics fallback checkbox did not update its setting.' }
$hapticsFallback.IsChecked = $false
if ($hapticsSetting.DefaultBoolean) { throw 'The haptics fallback checkbox did not clear its setting.' }
function Click-Button($button) {
    $button.RaiseEvent((New-Object System.Windows.RoutedEventArgs([System.Windows.Controls.Button]::ClickEvent)))
}
Click-Button $add
Click-Button $add
Click-Button $addGroup
if ($setting.Groups.Count -ne 1 -or $groups.Children.Count -ne 1) {
    throw 'Add group did not update both model and editor.'
}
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
if ($null -eq $first.Background -or $null -eq $second.Background -or
    [object]::Equals($first.Background.Color, $second.Background.Color)) {
    throw 'The active condition was not highlighted without hiding inactive condition blocks.'
}
$payloadType = $assembly.GetType('User.BDHEnhancedControls.ConditionDragPayload', $true)
$payload = [Activator]::CreateInstance($payloadType,
    [object[]]@($firstCondition, $setting.Conditions, $first, $setting))
$moveMethod = $pluginType.GetMethods([Reflection.BindingFlags]'Static,NonPublic') |
    Where-Object { $_.Name -eq 'MoveCondition' -and $_.GetParameters().Count -eq 6 }
$moved = $moveMethod.Invoke(
    $null, [object[]]@($payload, $list, $setting.Conditions, $first, $second, $true))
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

Click-Button $add
if ($setting.Conditions.Count -ne 1 -or $list.Children.Count -ne 1) {
    throw 'Add condition did not restore a root condition.'
}
$crossCondition = $setting.Conditions[0]
$crossRow = $list.Children[0]
$groupBorder = $groups.Children[0]
$groupOuter = $groupBorder.Child
$groupDetails = $groupOuter.Children[1]
$groupList = $groupDetails.Children[0]
$crossPayload = [Activator]::CreateInstance($payloadType,
    [object[]]@($crossCondition, $setting.Conditions, $crossRow, $setting))
$movedCross = $moveMethod.Invoke(
    $null, [object[]]@($crossPayload, $groupList, $setting.Groups[0].Conditions, $crossRow, $null, $false))
if (-not $movedCross -or $setting.Conditions.Count -ne 0 -or
    $setting.Groups[0].Conditions.Count -ne 1 -or
    $groupList.Children.Count -ne 1 -or
    $list.Children.Count -ne 0) {
    throw 'Moving a condition into a group did not transfer model and UI ownership.'
}
Write-Output 'Condition editor tests passed.'
