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
$pluginType = $assembly.GetType('User.BDHEnhancedControls.BDHEnhancedControlsPlugin', $true)
$flags = [Reflection.BindingFlags]'Instance,NonPublic'
$application = New-Object System.Windows.Application
$context = New-Object System.Windows.Threading.DispatcherSynchronizationContext
[System.Threading.SynchronizationContext]::SetSynchronizationContext($context)

function New-ReleaseJson([string]$version, [bool]$hasInstaller) {
    $name = "BDH-ActiveShifter-EnhancedControls-$version-Setup.exe"
    $assets = @()
    if ($hasInstaller) {
        $assets = @(@{
            name = $name
            state = 'uploaded'
            browser_download_url = "https://github.com/hugues/bdh-activeshifter-enhancedcontrols/releases/download/v$version/$name"
        })
    }
    return @{ tag_name = "v$version"; assets = $assets } | ConvertTo-Json -Compress -Depth 5
}

$responses = New-Object 'System.Collections.Generic.Queue[System.Threading.Tasks.Task[string]]'
$responses.Enqueue([System.Threading.Tasks.Task]::FromResult((New-ReleaseJson '0.8.1' $true)))
$responses.Enqueue([System.Threading.Tasks.Task]::FromResult((New-ReleaseJson '0.8.2' $true)))
$responses.Enqueue([System.Threading.Tasks.Task]::FromResult((New-ReleaseJson '0.8.3' $false)))
$failed = New-Object 'System.Threading.Tasks.TaskCompletionSource[string]'
$failed.SetException((New-Object System.Exception('Simulated network failure')))
$responses.Enqueue($failed.Task)
$pending = New-Object 'System.Threading.Tasks.TaskCompletionSource[string]'
$responses.Enqueue($pending.Task)
$responses.Enqueue([System.Threading.Tasks.Task]::FromResult((New-ReleaseJson '0.8.0' $true)))
$state = @{ Calls = 0 }
$fetch = [Func[System.Threading.Tasks.Task[string]]] {
    $state.Calls++
    return $responses.Dequeue()
}
$plugin = [Activator]::CreateInstance($pluginType)
$panel = $pluginType.GetMethod('CreateInformationsPanel', $flags).Invoke($plugin, [object[]]@($null, $fetch))
$section = $panel.Children[1]
$latest = $section.Children[1]
$check = $section.Children[2]
$download = $section.Children[3]
if ($state.Calls -ne 1 -or $latest.Text -ne '0.8.1' -or
    $download.Visibility -ne 'Visible' -or $download.Tag -notlike '*0.8.1-Setup.exe') {
    throw "The initial update check did not display the installer: calls=$($state.Calls), latest=$($latest.Text), visibility=$($download.Visibility), tag=$($download.Tag)."
}

function Click-Check {
    $check.RaiseEvent((New-Object System.Windows.RoutedEventArgs([System.Windows.Controls.Button]::ClickEvent)))
}

Click-Check
if ($state.Calls -ne 2 -or $latest.Text -ne '0.8.2' -or $download.Tag -notlike '*0.8.2-Setup.exe') {
    throw 'A repeated check did not replace the previous installer.'
}
Click-Check
if ($latest.Text -notlike '*0.8.3*' -or $download.Visibility -ne 'Collapsed' -or $null -ne $download.Tag) {
    throw 'A release without an installer left a stale download visible.'
}
Click-Check
if ($latest.Text -ne 'Unable to fetch' -or -not $check.IsEnabled -or
    $download.Visibility -ne 'Collapsed' -or $null -ne $download.Tag) {
    throw 'A failed check did not show an error and allow retry.'
}
Click-Check
if ($check.IsEnabled -or $download.Visibility -ne 'Collapsed' -or $state.Calls -ne 5) {
    throw 'The button was not disabled while a check was in progress.'
}
Click-Check
if ($state.Calls -ne 5) { throw 'A second check started while one was in progress.' }
$pending.SetResult((New-ReleaseJson '0.8.4' $true))
$frame = New-Object System.Windows.Threading.DispatcherFrame
$application.Dispatcher.BeginInvoke([System.Windows.Threading.DispatcherPriority]::Background,
    [Action]{ $frame.Continue = $false }) | Out-Null
[System.Windows.Threading.Dispatcher]::PushFrame($frame)
if (-not $check.IsEnabled -or $latest.Text -ne '0.8.4' -or $download.Tag -notlike '*0.8.4-Setup.exe') {
    throw 'The completed asynchronous check did not update the page.'
}
Click-Check
if ($latest.Text -ne '0.8.0' -or $download.Visibility -ne 'Collapsed' -or $null -ne $download.Tag) {
    throw 'An up-to-date release left a stale download visible.'
}
Write-Output 'Update check tests passed.'
