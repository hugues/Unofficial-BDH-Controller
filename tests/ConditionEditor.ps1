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
$accentBrush = New-Object System.Windows.Media.SolidColorBrush([System.Windows.Media.Colors]::DarkCyan)
$application.Resources['AccentColorBrush'] = $accentBrush
$plugin = [Activator]::CreateInstance($pluginType)
$createSectionHeading = $pluginType.GetMethod('CreateSectionHeading', [Reflection.BindingFlags]'Static,NonPublic')
$sectionHeading = $createSectionHeading.Invoke($null, [object[]]@('Grinding Strength'))
if ($sectionHeading.FontSize -gt 14 -or $sectionHeading.Margin.Bottom -gt 6) {
    throw 'Section headings must use compact typography and vertical spacing.'
}
$setting = $pluginType.GetField('_dynamicSettings', $flags).GetValue($plugin).Values['Grinding Strength']
$parent = New-Object System.Windows.Controls.StackPanel
$bindings = New-Object System.Windows.Controls.StackPanel
$refresh = [Activator]::CreateInstance($refreshType)
$pluginType.GetMethod('AddDynamicEditor', $flags).Invoke($plugin, [object[]]@(
    $parent.PSObject.BaseObject, 'Grinding Strength', 'Grinding Strength', $false, $read, $true,
    $refresh, $bindings.PSObject.BaseObject)) | Out-Null
$attachDismissal = $pluginType.GetMethod('AttachConditionSelectionDismissal', $flags)
$attachDismissal.Invoke($plugin, [object[]]@($parent.PSObject.BaseObject))
$details = $parent.Children[0].Child.Children[1]
$parameterHeader = $parent.Children[0].Child.Children[0]
$conditionBorder = $details.Children[0].Children[0]
$bindingBorder = $details.Children[1]
if ($null -ne $conditionBorder.Background -or
    $null -eq $bindingBorder.Background -or
    -not [object]::ReferenceEquals($bindingBorder.Child, $bindings)) {
    throw 'Only the bindings section should have a background.'
}
if ($details.ColumnDefinitions[0].Width.Value -ne 1 -or
    $details.ColumnDefinitions[1].Width.Value -ne 3) {
    throw 'The settings and bindings columns must use the compact 1:3 layout.'
}
if ($parameterHeader.ColumnDefinitions[3].Width.Value -ne 36 -or
    $parameterHeader.ColumnDefinitions[4].Width.Value -ne 66) {
    throw 'The right-aligned Auto-Update toggle must have its full width available.'
}
$autoUpdatePanel = $parameterHeader.Children | Where-Object {
    $_ -is [System.Windows.Controls.StackPanel] -and [System.Windows.Controls.Grid]::GetColumn($_) -eq 4
}
if ($null -eq $autoUpdatePanel -or $autoUpdatePanel.Children.Count -ne 1 -or
    $autoUpdatePanel.Children[0].Width + $autoUpdatePanel.Margin.Left + $autoUpdatePanel.Margin.Right -gt
        $parameterHeader.ColumnDefinitions[4].Width.Value) {
    throw 'The parameter switch must fit entirely inside its dedicated column.'
}
$section = $conditionBorder.Child
$toolbar = $section.Children[0]
$rootZone = $section.Children[1]
$list = $rootZone.Child
$actions = $section.Children[2]
$addReturn = $toolbar.Children[0]
$addConditional = $toolbar.Children[1]
if ($list.GetType().Name -ne 'StackPanel' -or
    $addReturn.GetType().Name -ne 'SHButtonSecondary' -or
    $addConditional.GetType().Name -ne 'SHButtonSecondary') {
    throw 'The block editor must use the shared panel and SimHub add buttons.'
}
if ($toolbar.HorizontalAlignment -ne [System.Windows.HorizontalAlignment]::Right) {
    throw 'The Add buttons must be aligned on the right of the editor.'
}
if ($addReturn.Height -ne $addConditional.Height -or $addReturn.Height -ne 30) {
    throw 'The Add return value and Add conditional block buttons must have the same fixed height.'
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
            $inputPoint.X + $control.ActualWidth -gt $width) {
            throw "Condition action controls overlap or are misaligned at width $width."
        }
    }
}
$hapticsParent = New-Object System.Windows.Controls.StackPanel
$hapticsBindings = New-Object System.Windows.Controls.StackPanel
$hapticsRefresh = [Activator]::CreateInstance($refreshType)
$pluginType.GetMethod('AddDynamicEditor', $flags).Invoke($plugin, [object[]]@(
    $hapticsParent.PSObject.BaseObject, 'Haptics', 'Haptics', $true, $read, $true,
    $hapticsRefresh, $hapticsBindings.PSObject.BaseObject)) | Out-Null
$hapticsSection = $hapticsParent.Children[0].Child.Children[1].Children[0].Children[0].Child
$hapticsActions = $hapticsSection.Children[2]
$hapticsFallback = $hapticsActions.Children | Where-Object { $_ -is [System.Windows.Controls.CheckBox] }
$hapticsSetting = $pluginType.GetField('_dynamicSettings', $flags).GetValue($plugin).Values['Haptics']
$hapticsFallback.IsChecked = $true
if (-not $hapticsSetting.DefaultBoolean) { throw 'The haptics fallback checkbox did not update its setting.' }
$hapticsFallback.IsChecked = $false
if ($hapticsSetting.DefaultBoolean) { throw 'The haptics fallback checkbox did not clear its setting.' }
function Click-Button($button) {
    $button.RaiseEvent((New-Object System.Windows.RoutedEventArgs([System.Windows.Controls.Button]::ClickEvent)))
}

$setting = $pluginType.GetField('_dynamicSettings', $flags).GetValue($plugin).Values['Grinding Strength']
$addButtons = @($addReturn, $addConditional)
$blockKind = $assembly.GetType('User.BDHEnhancedControls.ConditionBlockKind', $true)
$returnMode = $assembly.GetType('User.BDHEnhancedControls.ReturnValueMode', $true)
if ($addButtons.Count -ne 2 -or $addButtons[0].Content -notmatch 'return value' -or
    $addButtons[1].Content -notmatch 'conditional block') {
    throw 'The editor toolbar must expose one return-value button and one conditional-block button.'
}

Click-Button $addConditional
if ($setting.Blocks.Count -ne 1 -or $list.Children.Count -ne 1 -or
    $setting.Blocks[0].Kind -ne [Enum]::Parse($blockKind, 'Conditional')) {
    throw 'Add conditional block did not create a conditional root node.'
}
$group = $setting.Blocks[0]
$groupCard = $list.Children[0]
$groupRoot = $groupCard.Child
$groupTitle = $groupRoot.Children[0]
$groupFormulaRow = $groupRoot.Children[1]
$groupZone = $groupRoot.Children[2]
$groupChildren = $groupZone.Child
foreach ($zone in @($rootZone, $groupZone)) {
    if ($zone.GetType().Name -ne 'Border' -or $zone.CornerRadius.TopLeft -ne 5 -or
        $zone.CornerRadius.TopRight -ne 5 -or $zone.CornerRadius.BottomLeft -ne 5 -or
        $zone.CornerRadius.BottomRight -ne 5 -or $zone.Padding.Left -ne 5 -or
        $zone.Padding.Top -ne 5 -or $zone.Padding.Right -ne 5 -or $zone.Padding.Bottom -ne 5) {
        throw 'Root and nested insertion zones must have rounded corners and 5px padding on every side.'
    }
}
$groupFormula = $groupFormulaRow.Children | Where-Object { $formulaType.IsInstanceOfType($_) }
if ($group.ConditionFormula.Expression -ne '' -or $null -eq $groupFormula -or
    $groupFormulaRow.Children.Count -ne 1) {
    throw "A conditional block must use one SimHub formula editor without an interpreter selector (children=$($groupFormulaRow.Children.Count))."
}
if ($groupFormulaRow.ColumnDefinitions[0].MinWidth -gt 120 -or
    $groupTitle.MinHeight -gt 28) {
    throw 'The block formula editor still enforces an unnecessarily wide minimum.'
}
$groupFormula.Expression = [Activator]::CreateInstance($expressionType,
    [object[]]@('[Gear] > 0', [Enum]::Parse($interpreterType, 'NCalc')))
if ($group.ConditionFormula.Expression -ne '[Gear] > 0') {
    throw 'Editing a group predicate did not update its model.'
}
$groupActions = $groupTitle.Children | Where-Object { $_ -is [System.Windows.Controls.StackPanel] }
$mouseEnter = New-Object System.Windows.Input.MouseEventArgs([System.Windows.Input.Mouse]::PrimaryDevice, 0)
$mouseEnter.RoutedEvent = [System.Windows.UIElement]::MouseEnterEvent
$groupTitle.RaiseEvent($mouseEnter)
if ($groupActions.Visibility -ne [System.Windows.Visibility]::Visible) {
    throw 'Block title actions did not appear on hover.'
}
$titleText = $groupTitle.Children | Where-Object {
    $_ -is [System.Windows.Controls.TextBlock] -and [System.Windows.Controls.Grid]::GetColumn($_) -eq 1
}
$nameEditor = $groupTitle.Children | Where-Object { $_ -is [System.Windows.Controls.TextBox] }
$sourceParameters = New-Object System.Windows.Interop.HwndSourceParameters('ConditionEditorRenameTests')
$sourceParameters.Width = 800
$sourceParameters.Height = 600
$presentationSource = New-Object System.Windows.Interop.HwndSource($sourceParameters)
$presentationSource.RootVisual = $parent
try {
    $doubleClick = New-Object System.Windows.Input.MouseButtonEventArgs(
        [System.Windows.Input.Mouse]::PrimaryDevice, 0, [System.Windows.Input.MouseButton]::Left)
    [System.Windows.Input.MouseButtonEventArgs].GetProperty('ClickCount').GetSetMethod($true).Invoke(
        $doubleClick, [object[]]@(2)) | Out-Null
    $doubleClick.RoutedEvent = [System.Windows.UIElement]::MouseLeftButtonDownEvent
    $titleText.RaiseEvent($doubleClick)
    if ($nameEditor.Visibility -ne [System.Windows.Visibility]::Visible) {
        throw 'Double-clicking a block title must start renaming.'
    }
    $nameEditor.Text = 'Renamed group'
    $enter = New-Object System.Windows.Input.KeyEventArgs(
        [System.Windows.Input.Keyboard]::PrimaryDevice, $presentationSource, 0, [System.Windows.Input.Key]::Enter)
    $enter.RoutedEvent = [System.Windows.Input.Keyboard]::PreviewKeyDownEvent
    $nameEditor.RaiseEvent($enter)
    if ($group.Name -ne 'Renamed group' -or $titleText.Text -ne 'Renamed group' -or
        $nameEditor.Visibility -ne [System.Windows.Visibility]::Collapsed) {
        throw 'Enter must commit the edited name and exit rename mode.'
    }
    Click-Button $groupActions.Children[0]
    $nameEditor.Text = 'Cancelled rename'
    $escape = New-Object System.Windows.Input.KeyEventArgs(
        [System.Windows.Input.Keyboard]::PrimaryDevice, $presentationSource, 0, [System.Windows.Input.Key]::Escape)
    $escape.RoutedEvent = [System.Windows.Input.Keyboard]::PreviewKeyDownEvent
    $nameEditor.RaiseEvent($escape)
    if ($group.Name -ne 'Renamed group' -or $titleText.Text -ne 'Renamed group' -or
        $nameEditor.Visibility -ne [System.Windows.Visibility]::Collapsed) {
        throw 'Escape must restore the original name and exit rename mode.'
    }
}
finally {
    $presentationSource.RootVisual = $null
    $presentationSource.Dispose()
}

$selectBlock = $pluginType.GetMethod('SelectConditionBlock', [Reflection.BindingFlags]'Instance,NonPublic')
$getAccent = $pluginType.GetMethod('GetSimHubAccentBrush', [Reflection.BindingFlags]'Static,NonPublic')
$resolvedAccent = $getAccent.Invoke($null, @())
$expectedAccent = $resolvedAccent.ToString()
$expectedAccentOpacity = $resolvedAccent.Opacity
$defaultGroupBackground = $groupCard.Background
$selectBlock.Invoke($plugin, [object[]]@($setting, $setting.Blocks, $list.PSObject.BaseObject, $group, $groupCard.PSObject.BaseObject))
if ($groupCard.Background.ToString() -ne $expectedAccent -or $groupCard.Background.Opacity -ne 0.5 -or
    $groupCard.BorderBrush.Opacity -ne $expectedAccentOpacity -or $resolvedAccent.Opacity -ne $expectedAccentOpacity) {
    throw 'The selected block must use the SimHub accent background at 50% opacity without changing the shared accent.'
}
foreach ($addButton in @($addReturn, $addConditional)) {
    $addMouseDown = New-Object System.Windows.Input.MouseButtonEventArgs(
        [System.Windows.Input.Mouse]::PrimaryDevice, 0, [System.Windows.Input.MouseButton]::Left)
    $addMouseDown.RoutedEvent = [System.Windows.Input.Mouse]::PreviewMouseDownEvent
    $addButton.RaiseEvent($addMouseDown)
    if ($addMouseDown.Handled -or
        -not [object]::ReferenceEquals($pluginType.GetField('_selectedBlock', $flags).GetValue($plugin), $group)) {
        throw 'Clicking either Add button must preserve the selected block.'
    }
}
$outsideMouseDown = New-Object System.Windows.Input.MouseButtonEventArgs(
    [System.Windows.Input.Mouse]::PrimaryDevice, 0, [System.Windows.Input.MouseButton]::Left)
$outsideMouseDown.RoutedEvent = [System.Windows.Input.Mouse]::PreviewMouseDownEvent
$bindingBorder.RaiseEvent($outsideMouseDown)
if ($outsideMouseDown.Handled -or $null -ne $pluginType.GetField('_selectedBlock', $flags).GetValue($plugin) -or
    -not [object]::ReferenceEquals($groupCard.Background, $defaultGroupBackground)) {
    throw "Clicking outside blocks must clear the selection and restore the original background (handled=$($outsideMouseDown.Handled), selected=$($pluginType.GetField('_selectedBlock', $flags).GetValue($plugin)), background=$($groupCard.Background), original=$defaultGroupBackground)."
}
$blockMouseDown = New-Object System.Windows.Input.MouseButtonEventArgs(
    [System.Windows.Input.Mouse]::PrimaryDevice, 0, [System.Windows.Input.MouseButton]::Left)
$blockMouseDown.RoutedEvent = [System.Windows.Input.Mouse]::PreviewMouseDownEvent
$groupCard.RaiseEvent($blockMouseDown)
if (-not [object]::ReferenceEquals($pluginType.GetField('_selectedBlock', $flags).GetValue($plugin), $group) -or
    $groupCard.Background.ToString() -ne $expectedAccent -or $groupCard.Background.Opacity -ne 0.5) {
    throw 'Clicking a block must select it and show the accent background.'
}
$blockToggle = $groupTitle.Children | Where-Object { $_.GetType().Name -eq 'SHToggleCheckbox' }
if ([System.Windows.Controls.Grid]::GetColumn($blockToggle) -ne 4) {
    throw 'The block enabled/disabled toggle must be at the far right of the title.'
}
if (-not $groupTitle.ColumnDefinitions[4].Width.IsAuto) {
    throw 'The block switch column must fit the native toggle rather than clipping it to a fixed width.'
}
$blockToggle.Width = 60
$blockToggle.Height = 24
$layoutParameters = New-Object System.Windows.Interop.HwndSourceParameters('ConditionEditorToggleLayout')
$layoutParameters.Width = 800
$layoutParameters.Height = 600
$layoutSource = New-Object System.Windows.Interop.HwndSource($layoutParameters)
$layoutSource.RootVisual = $parent
$parameterHeader.Measure((New-Object System.Windows.Size(700, [double]::PositiveInfinity)))
$parameterHeader.Arrange((New-Object System.Windows.Rect(0, 0, 700, $parameterHeader.DesiredSize.Height)))
$parameterSwitch = $autoUpdatePanel.Children[0]
$parameterExpander = $parameterHeader.Children | Where-Object { $_.GetType().Name -eq 'SHExpander' }
$switchPosition = $parameterSwitch.TranslatePoint((New-Object System.Windows.Point(0, 0)), $parameterHeader)
$expanderPosition = $parameterExpander.TranslatePoint((New-Object System.Windows.Point(0, 0)), $parameterHeader)
if ($parameterSwitch.ActualWidth -lt 54 -or $parameterSwitch.ActualHeight -lt 28 -or
    $switchPosition.X + $parameterSwitch.ActualWidth -gt $parameterHeader.ActualWidth -or
    $expanderPosition.X + $parameterExpander.ActualWidth -gt $switchPosition.X) {
    throw 'The parameter switch must be fully visible and not overlap the expander.'
}
$groupTitle.Measure((New-Object System.Windows.Size(500, [double]::PositiveInfinity)))
$groupTitle.Arrange((New-Object System.Windows.Rect(0, 0, 500, $groupTitle.DesiredSize.Height)))
if ($blockToggle.ActualWidth -lt 60 -or $blockToggle.ActualHeight -lt 24 -or
    $groupTitle.ColumnDefinitions[4].ActualWidth -lt 60) {
    throw "The block switch was clipped during WPF layout (toggle=$($blockToggle.ActualWidth)x$($blockToggle.ActualHeight), column=$($groupTitle.ColumnDefinitions[4].ActualWidth), title=$($groupTitle.DesiredSize))."
}
$layoutSource.RootVisual = $null
$layoutSource.Dispose()
$blockToggle.ClearValue([System.Windows.FrameworkElement]::WidthProperty)
$blockToggle.ClearValue([System.Windows.FrameworkElement]::HeightProperty)
$blockToggle.IsChecked = $false
if ($group.Enabled -or $groupCard.Opacity -ge 1) {
    throw 'Disabling a group must gray the whole block and its descendants.'
}
$blockToggle.IsChecked = $true
if (-not $group.Enabled -or $groupCard.Opacity -ne 1) {
    throw 'Enabling a group did not restore its normal appearance.'
}
$previewMouseDown = New-Object System.Windows.Input.MouseButtonEventArgs(
    [System.Windows.Input.Mouse]::PrimaryDevice, 0, [System.Windows.Input.MouseButton]::Left)
$previewMouseDown.RoutedEvent = [System.Windows.UIElement]::PreviewMouseLeftButtonDownEvent
$addReturn.RaiseEvent($previewMouseDown)
$selectedBlock = $pluginType.GetField('_selectedBlock', $flags).GetValue($plugin)
if ($previewMouseDown.Handled -or -not [object]::ReferenceEquals($selectedBlock, $group)) {
    throw 'A toolbar mouse event was intercepted or cleared the selected block before its click.'
}
Click-Button $addReturn
if ($group.Children.Count -ne 1 -or $group.Children[0].Kind -ne [Enum]::Parse($blockKind, 'ReturnValue')) {
    throw 'Adding a return value to the selected group did not create a leaf.'
}
$leaf = $group.Children[0]
if ($leaf.Children.Count -ne 0 -or $leaf.ReturnMode -ne [Enum]::Parse($returnMode, 'Fixed')) {
    throw 'Return-value blocks must be fixed by default and cannot contain children.'
}

$leafCard = $groupChildren.Children | Where-Object { $_ -is [System.Windows.Controls.Border] } | Select-Object -First 1
$leafMouseDown = New-Object System.Windows.Input.MouseButtonEventArgs(
    [System.Windows.Input.Mouse]::PrimaryDevice, 0, [System.Windows.Input.MouseButton]::Left)
$leafMouseDown.RoutedEvent = [System.Windows.Input.Mouse]::PreviewMouseDownEvent
$leafCard.RaiseEvent($leafMouseDown)
if (-not [object]::ReferenceEquals($pluginType.GetField('_selectedBlock', $flags).GetValue($plugin), $leaf) -or
    $leafCard.Background.ToString() -ne $expectedAccent -or $leafCard.Background.Opacity -ne 0.5 -or
    -not [object]::ReferenceEquals($groupCard.Background, $defaultGroupBackground)) {
    throw 'Selecting a child must highlight it and restore its parent background.'
}
$selectBlock.Invoke($plugin, [object[]]@($setting, $setting.Blocks, $list.PSObject.BaseObject, $group, $groupCard.PSObject.BaseObject))
$leafRoot = $leafCard.Child
$leafEditor = $leafRoot.Children[1]
$leafType = $leafEditor.Children | Where-Object { $_ -is [System.Windows.Controls.ComboBox] }
if ([System.Windows.Controls.Grid]::GetColumn($leafType) -ne 1) {
    throw 'The Fixed/Formula selector must be aligned at the right of the return editor.'
}
Click-Button $addReturn
if ($group.Children.Count -ne 2) {
    throw 'Add return value did not append another leaf to the selected group.'
}

$secondLeaf = $group.Children[1]
$secondLeafCard = $groupChildren.Children | Where-Object {
    $_ -is [System.Windows.Controls.Border] -and [object]::ReferenceEquals($_.Tag, $secondLeaf)
} | Select-Object -First 1
$secondLeafEditor = $secondLeafCard.Child.Children[1]
$secondType = $secondLeafEditor.Children | Where-Object { $_ -is [System.Windows.Controls.ComboBox] }
$secondType.SelectedIndex = [int]([Enum]::Parse($returnMode, 'Formula'))
if ($secondLeaf.ReturnMode -ne [Enum]::Parse($returnMode, 'Formula')) {
    throw 'Selecting formula mode did not update the return leaf.'
}
$secondFormula = $secondLeafEditor.Children | Where-Object { $_ -is [System.Windows.Controls.Grid] } |
    ForEach-Object { $_.Children | Where-Object { $formulaType.IsInstanceOfType($_) } } | Select-Object -First 1
$secondFormula.Expression = [Activator]::CreateInstance($expressionType,
    [object[]]@('[Gear] * 100', [Enum]::Parse($interpreterType, 'NCalc')))
if ($secondLeaf.ReturnFormula.Expression -ne '[Gear] * 100') {
    throw 'Editing a return-value formula did not update the model.'
}
$leafTitle = $leafRoot.Children[0]
$leafToggle = $leafTitle.Children | Where-Object { $_.GetType().Name -eq 'SHToggleCheckbox' }
if ($leafCard.Opacity -ne 1 -or $secondLeafCard.Opacity -ge 1) {
    throw 'An enabled return-value block must gray all following siblings.'
}
$leafToggle.IsChecked = $false
if ($leafCard.Opacity -ge 1 -or $secondLeafCard.Opacity -ne 1) {
    throw 'Disabling a return-value block must restore following siblings.'
}
$leafToggle.IsChecked = $true
if ($secondLeafCard.Opacity -ge 1) {
    throw 'Re-enabling a return-value block must gray following siblings again.'
}
if (@($secondLeafEditor.Children | Where-Object { $_ -is [System.Windows.Controls.ComboBox] }).Count -ne 1) {
    throw 'Return-value formulas must not show a NCalc/JavaScript selector.'
}

$pluginType.GetMethod('ClearConditionBlockSelection', [Reflection.BindingFlags]'Instance,NonPublic').Invoke($plugin, @())
Click-Button $addReturn
if ($setting.Blocks.Count -ne 2 -or $setting.Blocks[1].Kind -ne [Enum]::Parse($blockKind, 'ReturnValue')) {
    throw 'Without a selected group, Add return value should append a root leaf.'
}

$rootLeaf = $setting.Blocks[1]
$rootLeafCard = $list.Children | Where-Object { [object]::ReferenceEquals($_.Tag, $rootLeaf) }
$payloadType = $assembly.GetType('User.BDHEnhancedControls.ConditionBlockDragPayload', $true)
$payload = [Activator]::CreateInstance($payloadType,
    [object[]]@($rootLeaf, $setting.Blocks, $list.PSObject.BaseObject, $rootLeafCard.PSObject.BaseObject, $setting))
$showDropMarker = $pluginType.GetMethod('ShowConditionDropMarker', [Reflection.BindingFlags]'Instance,NonPublic')
$clearDropMarker = $pluginType.GetMethod('ClearConditionDropMarker', [Reflection.BindingFlags]'Instance,NonPublic')
$showDropMarker.Invoke($plugin, [object[]]@($list, $groupCard, $false))
$firstPositionMarker = $list.Children | Where-Object {
    $_ -is [System.Windows.Controls.Border] -and $null -eq $_.Tag
} | Select-Object -First 1
if ($null -eq $firstPositionMarker -or $list.Children.IndexOf($firstPositionMarker) -ne 0 -or
    $list.Children.IndexOf($groupCard) -ne 1) {
    throw 'The target before the first block must be visible at sibling index zero.'
}
$clearDropMarker.Invoke($plugin, @())
$showDropMarker.Invoke($plugin, [object[]]@($list, $groupCard, $true))
$rootDropMarker = $list.Children | Where-Object { $_ -is [System.Windows.Controls.Border] -and $null -eq $_.Tag } | Select-Object -First 1
if ($null -eq $rootDropMarker -or $list.Children.IndexOf($rootDropMarker) -ne $list.Children.IndexOf($groupCard) + 1) {
    throw 'Dragging after a block did not display a sibling insertion marker outside its target.'
}
$showDropMarker.Invoke($plugin, [object[]]@($groupChildren, $null, $false))
$nestedDropMarker = $groupChildren.Children | Where-Object { $_ -is [System.Windows.Controls.Border] -and $null -eq $_.Tag } | Select-Object -Last 1
if ($null -eq $nestedDropMarker -or $groupChildren.Children.IndexOf($nestedDropMarker) -ne $groupChildren.Children.Count - 1) {
    throw 'Dragging into a group did not display the same insertion marker at the end of its child panel.'
}
$clearDropMarker.Invoke($plugin, @())
if (@($list.Children | Where-Object { $_ -is [System.Windows.Controls.Border] -and $null -eq $_.Tag }).Count -ne 0 -or
    @($groupChildren.Children | Where-Object { $_ -is [System.Windows.Controls.Border] -and $null -eq $_.Tag }).Count -ne 0) {
    throw 'Leaving a drop target did not remove the sibling marker.'
}
$emptyNestedPanel = New-Object System.Windows.Controls.StackPanel
$showDropMarker.Invoke($plugin, [object[]]@($emptyNestedPanel.PSObject.BaseObject, $null, $false))
if ($emptyNestedPanel.Children.Count -ne 1 -or
    $emptyNestedPanel.Children[0].Height -ne 3) {
    throw 'An empty conditional group must expose a visible insertion target.'
}
$clearDropMarker.Invoke($plugin, @())
$moveBlock = $pluginType.GetMethod('MoveConditionBlock', [Reflection.BindingFlags]'Static,NonPublic')
$moved = $moveBlock.Invoke($null, [object[]]@($payload, $list, $setting.Blocks, $groupCard, $false))
if (-not $moved -or -not [object]::ReferenceEquals($setting.Blocks[0], $rootLeaf) -or
    -not [object]::ReferenceEquals($list.Children[0], $rootLeafCard)) {
    throw 'Reordering sibling blocks did not keep the model and rendered order aligned.'
}
$moveTo = $pluginType.GetMethod('MoveConditionBlockTo', [Reflection.BindingFlags]'Instance,NonPublic')
$moved = $moveTo.Invoke($plugin, [object[]]@($payload, $setting, $groupChildren, $group.Children, $null, $false, $null))
$selectedBlock = $pluginType.GetField('_selectedBlock', $flags).GetValue($plugin)
$selectedSiblings = $pluginType.GetField('_selectedBlockSiblings', $flags).GetValue($plugin)
$selectedPanel = $pluginType.GetField('_selectedBlockPanel', $flags).GetValue($plugin)
if (-not $moved -or $setting.Blocks.Count -ne 1 -or $group.Children.Count -ne 3 -or
    -not [object]::ReferenceEquals($group.Children[2], $rootLeaf) -or
    -not [object]::ReferenceEquals($groupChildren.Children[2], $rootLeafCard) -or
    -not [object]::ReferenceEquals($selectedBlock, $rootLeaf) -or
    -not [object]::ReferenceEquals($selectedSiblings, $group.Children) -or
    -not [object]::ReferenceEquals($selectedPanel, $groupChildren)) {
    throw 'Moving a sibling leaf into a group did not update the model, UI and selected context.'
}
$otherSetting = [Activator]::CreateInstance($setting.GetType())
$otherPanel = New-Object System.Windows.Controls.StackPanel
$rejected = $moveTo.Invoke($plugin, [object[]]@($payload, $otherSetting, $otherPanel.PSObject.BaseObject, $otherSetting.Blocks, $null, $false, $null))
if ($rejected -or $otherSetting.Blocks.Count -ne 0 -or $group.Children.Count -ne 3) {
    throw 'A drag payload from another parameter was accepted.'
}
Click-Button $addReturn
if ($group.Children.Count -ne 4 -or $group.Children[3].Kind -ne [Enum]::Parse($blockKind, 'ReturnValue') -or
    -not [object]::ReferenceEquals($groupChildren.Children[3].Tag, $group.Children[3])) {
    throw "Add return value did not use the moved block's new parent context."
}

$selectBlock.Invoke($plugin, [object[]]@($setting, $setting.Blocks, $list, $group, $groupCard))
Click-Button $addConditional
if ($group.Children.Count -ne 5 -or
    $group.Children[4].Kind -ne [Enum]::Parse($blockKind, 'Conditional')) {
    throw 'Adding a conditional block to a selected group did not create a nested group.'
}
$nestedGroup = $group.Children[4]
$nestedCard = $groupChildren.Children | Where-Object { [object]::ReferenceEquals($_.Tag, $nestedGroup) }
if ($nestedCard.Opacity -ge 1) {
    throw 'A conditional sibling after a return-value block must be grayed.'
}
$selectBlock.Invoke($plugin, [object[]]@($setting, $group.Children, $groupChildren, $nestedGroup, $nestedCard.PSObject.BaseObject))
Click-Button $addReturn
if ($nestedGroup.Children.Count -ne 1 -or
    $nestedGroup.Children[0].Kind -ne [Enum]::Parse($blockKind, 'ReturnValue')) {
    throw 'A nested conditional group could not receive its own return-value leaf.'
}
$nestedLeafCard = $nestedGroup.Children[0]
$nestedLeafVisual = $nestedCard.Child.Children[2].Child.Children | Where-Object {
    $_ -is [System.Windows.Controls.Border] -and [object]::ReferenceEquals($_.Tag, $nestedLeafCard)
} | Select-Object -First 1
if ($null -eq $nestedLeafVisual -or $nestedCard.Opacity * $nestedLeafVisual.Opacity -ge 1) {
    throw 'Descendants of a grayed conditional sibling must also appear grayed.'
}
$groupPayload = [Activator]::CreateInstance($payloadType,
    [object[]]@($group, $setting.Blocks, $list.PSObject.BaseObject, $groupCard.PSObject.BaseObject, $setting))
$rejectedCycle = $moveTo.Invoke($plugin, [object[]]@($groupPayload, $setting, $groupChildren,
    $group.Children, $nestedCard.PSObject.BaseObject, $false, $null))
$rejectedNestedDrop = $moveTo.Invoke($plugin, [object[]]@($groupPayload, $setting, $groupChildren,
    $group.Children, $null, $false, $nestedGroup))
if ($rejectedCycle -or $rejectedNestedDrop -or $setting.Blocks.Count -ne 1 -or
    -not [object]::ReferenceEquals($setting.Blocks[0], $group)) {
    throw 'Dragging a group before its descendant or into a descendant created a cycle.'
}
$nestedPayload = [Activator]::CreateInstance($payloadType,
    [object[]]@($nestedGroup, $group.Children, $groupChildren.PSObject.BaseObject,
        $nestedCard.PSObject.BaseObject, $setting))
$movedOut = $moveTo.Invoke($plugin, [object[]]@($nestedPayload, $setting, $list, $setting.Blocks, $null, $false, $null))
$selectedBlock = $pluginType.GetField('_selectedBlock', $flags).GetValue($plugin)
$selectedSiblings = $pluginType.GetField('_selectedBlockSiblings', $flags).GetValue($plugin)
$selectedPanel = $pluginType.GetField('_selectedBlockPanel', $flags).GetValue($plugin)
if (-not $movedOut -or $group.Children.Count -ne 4 -or $setting.Blocks.Count -ne 2 -or
    -not [object]::ReferenceEquals($setting.Blocks[1], $nestedGroup) -or
    -not [object]::ReferenceEquals($list.Children[1], $nestedCard) -or
    -not [object]::ReferenceEquals($selectedBlock, $nestedGroup) -or
    -not [object]::ReferenceEquals($selectedSiblings, $setting.Blocks) -or
    -not [object]::ReferenceEquals($selectedPanel, $list)) {
    throw 'Dragging a nested group to the root did not update its model, UI and selected context.'
}

$nestedContext = $nestedCard.DataContext
if (-not [object]::ReferenceEquals($nestedContext.SourcePanel, $list) -or
    -not [object]::ReferenceEquals($nestedContext.SourceSiblings, $setting.Blocks)) {
    throw 'The moved conditional card retained its original drag source.'
}
$movedBack = $moveTo.Invoke($plugin, [object[]]@($nestedContext, $setting, $groupChildren,
    $group.Children, $groupChildren.Children[0], $false, $group))
if (-not $movedBack -or -not [object]::ReferenceEquals($group.Children[0], $nestedGroup) -or
    -not [object]::ReferenceEquals($nestedContext.SourcePanel, $groupChildren)) {
    throw 'The same conditional block could not be moved a second time to the first child position.'
}

$rootLeafContext = $rootLeafCard.DataContext
if (-not [object]::ReferenceEquals($rootLeafContext.SourcePanel, $groupChildren) -or
    -not [object]::ReferenceEquals($rootLeafContext.SourceSiblings, $group.Children)) {
    throw 'The moved return-value card retained its original drag source.'
}
$reorderedChild = $moveTo.Invoke($plugin, [object[]]@($rootLeafContext, $setting, $groupChildren,
    $group.Children, $nestedCard.PSObject.BaseObject, $false, $group))
if (-not $reorderedChild -or -not [object]::ReferenceEquals($group.Children[0], $rootLeaf) -or
    -not [object]::ReferenceEquals($groupChildren.Children[0], $rootLeafCard)) {
    throw 'An existing child could not be moved before another child.'
}
$movedOutAgain = $moveTo.Invoke($plugin, [object[]]@($rootLeafContext, $setting, $list,
    $setting.Blocks, $groupCard, $false, $null))
if (-not $movedOutAgain -or -not [object]::ReferenceEquals($setting.Blocks[0], $rootLeaf) -or
    -not [object]::ReferenceEquals($rootLeafContext.SourcePanel, $list)) {
    throw 'A return-value block could not be moved again from a child panel to the root.'
}

$insideChildren = $pluginType.GetMethod('IsConditionDropInsideChildren', [Reflection.BindingFlags]'Instance,NonPublic')
if (-not $insideChildren.Invoke($plugin, [object[]]@($nestedCard.PSObject.BaseObject, $group)) -or
    $insideChildren.Invoke($plugin, [object[]]@($groupCard.PSObject.BaseObject, $group))) {
    throw 'A parent group did not distinguish its child targets from its own drop area.'
}
$targetChildCard = $groupChildren.Children[1]
$sourceChildCard = $groupChildren.Children[$groupChildren.Children.Count - 1]
$registerPayload = $pluginType.GetMethod('RegisterConditionBlockPayload', [Reflection.BindingFlags]'Static,NonPublic')
$releasePayload = $pluginType.GetMethod('ReleaseConditionBlockPayload', [Reflection.BindingFlags]'Static,NonPublic')
$token = $registerPayload.Invoke($null, [object[]]@($sourceChildCard.DataContext))
try {
    $dragData = New-Object System.Windows.DataObject
    $dragData.SetData([System.Windows.DataFormats]::StringFormat, $token, $false)
    $dragConstructor = [System.Windows.DragEventArgs].GetConstructors(
        [Reflection.BindingFlags]'Instance,NonPublic') | Select-Object -First 1
    $dragPoint = New-Object System.Windows.Point(2, 0)
    $dragArgs = $dragConstructor.Invoke([object[]]@($dragData.PSObject.BaseObject,
        [System.Windows.DragDropKeyStates]::LeftMouseButton, [System.Windows.DragDropEffects]::Move,
        $targetChildCard.PSObject.BaseObject, $dragPoint.PSObject.BaseObject))
    $dragArgs.RoutedEvent = [System.Windows.DragDrop]::PreviewDragOverEvent
    $targetChildCard.RaiseEvent($dragArgs)
    $markerPanel = $pluginType.GetField('_conditionInsertionPanel', $flags).GetValue($plugin)
    if ($dragArgs.Effects -ne [System.Windows.DragDropEffects]::Move -or
        -not [object]::ReferenceEquals($markerPanel, $groupChildren)) {
        throw 'A routed drag over a child was intercepted by its parent group.'
    }
    $sourceChild = $sourceChildCard.Tag
    $targetChild = $targetChildCard.Tag
    $previousIndex = $group.Children.IndexOf($sourceChild)
    $dropArgs = $dragConstructor.Invoke([object[]]@($dragData.PSObject.BaseObject,
        [System.Windows.DragDropKeyStates]::LeftMouseButton, [System.Windows.DragDropEffects]::Move,
        $targetChildCard.PSObject.BaseObject, $dragPoint.PSObject.BaseObject))
    $dropArgs.RoutedEvent = [System.Windows.DragDrop]::PreviewDropEvent
    $targetChildCard.RaiseEvent($dropArgs)
    $newIndex = $group.Children.IndexOf($sourceChild)
    if ($dropArgs.Effects -ne [System.Windows.DragDropEffects]::Move -or
        $newIndex -eq $previousIndex -or
        [Math]::Abs($newIndex - $group.Children.IndexOf($targetChild)) -ne 1 -or
        -not [object]::ReferenceEquals($groupChildren.Children[$newIndex], $sourceChildCard)) {
        throw 'A routed drop failed to reorder child cards and their model together.'
    }
}
finally {
    $clearDropMarker.Invoke($plugin, @())
    $releasePayload.Invoke($null, [object[]]@($token))
}
foreach ($dropPanel in @($list, $groupChildren)) {
    $background = $dropPanel.Background
    if ($null -eq $background -or $background.Color.R -gt 40 -or $background.Color.A -ne 255) {
        throw 'Root and nested drop zones must have a visible dark background.'
    }
}
$token = $registerPayload.Invoke($null, [object[]]@($rootLeafCard.DataContext))
try {
    $paddingData = New-Object System.Windows.DataObject
    $paddingData.SetData([System.Windows.DataFormats]::StringFormat, $token, $false)
    foreach ($zone in @($rootZone, $groupZone)) {
        $paddingDrag = $dragConstructor.Invoke([object[]]@($paddingData.PSObject.BaseObject,
            [System.Windows.DragDropKeyStates]::LeftMouseButton, [System.Windows.DragDropEffects]::Move,
            $zone.PSObject.BaseObject, $dragPoint.PSObject.BaseObject))
        $paddingDrag.RoutedEvent = [System.Windows.DragDrop]::DragOverEvent
        $zone.RaiseEvent($paddingDrag)
        if ($paddingDrag.Effects -ne [System.Windows.DragDropEffects]::Move -or
            -not [object]::ReferenceEquals($pluginType.GetField('_conditionInsertionPanel', $flags).GetValue($plugin), $zone.Child)) {
            throw 'The padded part of an insertion zone must accept a drag and show its marker.'
        }
        $clearDropMarker.Invoke($plugin, @())
    }
    $paddingDrop = $dragConstructor.Invoke([object[]]@($paddingData.PSObject.BaseObject,
        [System.Windows.DragDropKeyStates]::LeftMouseButton, [System.Windows.DragDropEffects]::Move,
        $groupZone.PSObject.BaseObject, $dragPoint.PSObject.BaseObject))
    $paddingDrop.RoutedEvent = [System.Windows.DragDrop]::DropEvent
    $groupZone.RaiseEvent($paddingDrop)
    if ($paddingDrop.Effects -ne [System.Windows.DragDropEffects]::Move -or
        -not [object]::ReferenceEquals($group.Children[$group.Children.Count - 1], $rootLeaf)) {
        throw 'Dropping on the padding of a nested zone must move the block into that group.'
    }
}
finally {
    $clearDropMarker.Invoke($plugin, @())
    $releasePayload.Invoke($null, [object[]]@($token))
}

Write-Output 'Condition block editor tests passed.'
