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
$names = @($details.Children[1].Children[0].Children | ForEach-Object { $_.ActionName })
if ($names -notcontains 'BDHEnhancedControlsPlugin.Toggle Haptics Value' -or
    $names -notcontains 'BDHEnhancedControlsPlugin.Toggle Haptics') {
    throw 'Haptics bindings must reference the registered value and dynamic actions (known issue: point 1).'
}
Write-Output 'Haptics binding checks passed.'
