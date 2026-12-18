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
$rootBlocks = $section.Children[1]
$list = $section.Children[2]
$actions = $section.Children[3]
$groups = $rootBlocks
$addButtons = @($addContainer.Children)
$add = $addButtons[0]
$addGroup = $addButtons[1]
$fallback = $actions.Children | Where-Object { $_.GetType().Name -eq 'NumericUpDown' }
$fallbackLabel = $actions.Children | Where-Object { $_ -is [System.Windows.Controls.TextBlock] }
if ($rootBlocks.GetType().Name -ne 'StackPanel' -or $list.GetType().Name -ne 'SHRoundedStackContainer' -or
    $add.GetType().Name -ne 'SHButtonSecondary') {
    throw 'The block list must use SimHub controls.'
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
if ($setting.Values.Count -ne 1 -or $rootBlocks.Children.Count -ne 1) {
    throw 'Add value did not update both model and editor.'
}
$rootValue = $rootBlocks.Children[0]
$typePicker = $rootValue.Child.Children[1].Children | Where-Object { $_ -is [System.Windows.Controls.ComboBox] }
if ($null -eq $typePicker) {
    throw 'Value block is missing its Fixed/Formula selector.'
}

Click-Button $addGroup
$groupBorder = $groups.Children | Where-Object { $_ -is [System.Windows.Controls.Border] -and $_.Tag -is $assembly.GetType('User.BDHEnhancedControls.ConditionGroup', $true) }
if ($setting.Groups.Count -ne 1 -or $null -eq $groupBorder) {
    throw 'Add group did not update both model and editor.'
}
$group = $setting.Groups[0]
if ($group.Name -ne 'Group' -or $group.ConditionFormula.Expression -ne 'true') {
    throw 'New group did not start as a named conditional block with formula true.'
}
$groupOuter = $groupBorder.Child
$groupLayout = $groupOuter.Children[0]
$groupFormulaRow = $groupOuter.Children[1]
$groupDetails = $groupOuter.Children[2]
$nameBox = $groupLayout.Children | Where-Object { $_ -is [System.Windows.Controls.TextBox] }
$groupFormulaPicker = $groupFormulaRow.Children | Where-Object { $formulaType.IsInstanceOfType($_) }
if ($null -eq $nameBox -or $null -eq $groupFormulaPicker) {
    throw 'Group block is missing its name or formula editor.'
}
$nameBox.Text = 'My group'
if ($group.Name -ne 'My group') {
    throw 'Renaming the group did not update the model.'
}
$groupFormulaPicker.Expression = [Activator]::CreateInstance($expressionType,
    [object[]]@('[Gear] > 0', [Enum]::Parse($interpreterType, 'NCalc')))
if ($group.ConditionFormula.Expression -ne '[Gear] > 0') {
    throw 'Editing the group formula did not update the model.'
}
$valuePanel = $groupDetails.Children[0]
if ($null -eq $valuePanel) {
    throw 'Group block is missing its nested value area.'
}

$nestedChildren = @($groupDetails.Children | Where-Object { $_.GetType().Name -eq 'StackPanel' -and $_.Margin.Left -eq 20 })
if ($nestedChildren.Count -ne 1) {
    throw 'Nested values and subgroups do not share the expected indentation level.'
}

$selectMethod = $pluginType.GetMethod('SelectBlock', [Reflection.BindingFlags]'Instance,NonPublic')
$selectMethod.Invoke($plugin, [object[]]@($setting, $group, $groupBorder.PSObject.BaseObject))
$selectedField = $pluginType.GetField('_selectedConditionGroup', $flags).GetValue($plugin)
if (-not [object]::ReferenceEquals($selectedField, $group)) {
    throw 'Selecting a nested group did not update the selection state.'
}
$groupCountBeforeAdd = $group.Groups.Count
Click-Button $addGroup
if ($group.Groups.Count -ne $groupCountBeforeAdd + 1) {
    throw 'Add group did not add a child to the selected group.'
}

$clearMethod = $pluginType.GetMethod('ClearBlockSelection', [Reflection.BindingFlags]'Instance,NonPublic')
$clearMethod.Invoke($plugin, $null)
$selectedField = $pluginType.GetField('_selectedConditionGroup', $flags).GetValue($plugin)
if ($null -ne $selectedField) {
    throw 'Clicking outside a block did not clear the selection.'
}

$valuePayloadType = $assembly.GetType('User.BDHEnhancedControls.ValueBlockDragPayload', $true)
$moveValueMethod = $pluginType.GetMethods([Reflection.BindingFlags]'Static,NonPublic') |
    Where-Object { $_.Name -eq 'MoveValueBlock' -and $_.GetParameters().Count -eq 7 }
$valuePayload = [Activator]::CreateInstance($valuePayloadType,
    [object[]]@($setting.Values[0], $setting.Values, $setting.Groups, $setting.BlockOrder, $rootValue.PSObject.BaseObject))
$registerPayload = $pluginType.GetMethod('RegisterDragPayload', [Reflection.BindingFlags]'Static,NonPublic')
$resolvePayload = $pluginType.GetMethods([Reflection.BindingFlags]'Static,NonPublic') |
    Where-Object { $_.Name -eq 'ResolveDragPayload' -and $_.IsGenericMethodDefinition }
$releasePayload = $pluginType.GetMethod('ReleaseDragPayload', [Reflection.BindingFlags]'Static,NonPublic')
$dragToken = $registerPayload.Invoke($null, [object[]]@($valuePayload))
$dragData = New-Object System.Windows.DataObject
$dragData.SetData('BDHEnhancedControls.ValueBlock', $dragToken, $false)
$resolvedPayload = $resolvePayload.MakeGenericMethod($valuePayloadType).Invoke(
    $null, [object[]]@($dragData.PSObject.BaseObject, 'BDHEnhancedControls.ValueBlock'))
if (-not [object]::ReferenceEquals($resolvedPayload, $valuePayload)) {
    throw 'The value drag payload was not restored from the native DataObject token.'
}
$releasePayload.Invoke($null, [object[]]@($dragToken)) | Out-Null
$movedValue = $moveValueMethod.Invoke(
    $null, [object[]]@($valuePayload, $rootBlocks.PSObject.BaseObject, $setting.Values,
        $setting.Groups, $setting.BlockOrder, $groupBorder.PSObject.BaseObject, $true))
if (-not $movedValue -or $rootBlocks.Children[0].Tag -ne $group -and
    $rootBlocks.Children[1].Tag -ne $setting.Values[0]) {
    throw 'A value block could not be moved beside a group block.'
}
if ($setting.BlockOrder.IndexOf($setting.Values[0].Id) -lt $setting.BlockOrder.IndexOf($group.Id)) {
    throw 'Moving a value beside a group did not update the mixed block order.'
}

$nestedPanel = $groupDetails.Children | Where-Object {
    $_ -is [System.Windows.Controls.StackPanel] -and $_.Margin.Left -eq 20
} | Select-Object -First 1
$nestedPayload = [Activator]::CreateInstance($valuePayloadType,
    [object[]]@($setting.Values[0], $setting.Values, $setting.Groups,
        $setting.BlockOrder, $rootValue.PSObject.BaseObject))
$movedIntoGroup = $moveValueMethod.Invoke(
    $null, [object[]]@($nestedPayload, $nestedPanel.PSObject.BaseObject,
        $group.Values, $group.Groups, $group.BlockOrder, $null, $false))
if (-not $movedIntoGroup -or $setting.Values.Count -ne 0 -or $group.Values.Count -ne 1 -or
    -not [object]::ReferenceEquals($nestedPanel.Children[$nestedPanel.Children.Count - 1], $rootValue)) {
    throw 'Moving a value into a group did not transfer model and visual ownership.'
}

$selectValueMethod = $pluginType.GetMethod('SelectValueBlock', [Reflection.BindingFlags]'Instance,NonPublic')
$selectValueMethod.Invoke($plugin, [object[]]@($setting, $group.Values[0], $group.Values,
    $group.Groups, $group.BlockOrder, $nestedPanel.PSObject.BaseObject, $rootValue.PSObject.BaseObject))
Click-Button $add
if ($group.Values.Count -ne 2 -or
    $group.BlockOrder.IndexOf($group.Values[1].Id) -ne $group.BlockOrder.IndexOf($group.Values[0].Id) + 1) {
    throw 'Add value did not insert after the selected value in the current group.'
}
$secondNestedBorder = $null
foreach ($candidate in $nestedPanel.Children) {
    if ($candidate -is [System.Windows.Controls.Border] -and
        $candidate.Tag -is $assembly.GetType('User.BDHEnhancedControls.ValueBlock', $true) -and
        $candidate.Tag.Id -eq $group.Values[1].Id) {
        $secondNestedBorder = $candidate
    }
}
if ($null -eq $secondNestedBorder) {
    throw 'Could not find the second value block in its parent panel.'
}
$secondNestedValue = $secondNestedBorder.Tag
$firstNestedValue = $rootValue.Tag
$reorderPayload = [Activator]::CreateInstance($valuePayloadType,
    [object[]]@($secondNestedValue, $group.Values, $group.Groups, $group.BlockOrder,
        $secondNestedBorder.PSObject.BaseObject))
$reordered = $moveValueMethod.Invoke($null, [object[]]@(
    $reorderPayload, $nestedPanel.PSObject.BaseObject, $group.Values, $group.Groups,
    $group.BlockOrder, $rootValue.PSObject.BaseObject, $false))
if (-not $reordered -or
    -not [object]::ReferenceEquals($group.Values[0], $secondNestedValue) -or
    -not [object]::ReferenceEquals($group.Values[1], $firstNestedValue) -or
    $group.BlockOrder.IndexOf($secondNestedValue.Id) -ge $group.BlockOrder.IndexOf($firstNestedValue.Id) -or
    $nestedPanel.Children.IndexOf($secondNestedBorder.PSObject.BaseObject) -ge
        $nestedPanel.Children.IndexOf($rootValue.PSObject.BaseObject)) {
    throw 'Reordering two value blocks at the same level did not update model and view.'
}

if ($groupLayout.ColumnDefinitions[0].Width.Value -ne 28 -or
    $rootValue.Child.Children[0].ColumnDefinitions[0].Width.Value -ne 28) {
    throw 'Group and value titles do not share the same handle/title structure.'
}
Write-Output 'Block editor tests passed.'
