# BDH H-Pattern Active Shifter – Extended controls for SimHub

**WARNING** This is an **UNOFFICIAL** plugin, it comes as-is, without any warranty.

This plugin allows extended SimHub controls over your BDH H-Pattern Active Shifter.

## Installation, update and uninstall

Download `BDHEnhancedControls-Setup.msi` from the latest GitHub release and run it
on Windows. The installation folder is SimHub's folder and must contain
`SimHubWPF.exe`; otherwise Setup warns you and refuses to continue (silent installs
fail with the same error). A running SimHub is asked to exit (`SimHubWPF.exe -exit`)
before files are replaced, and is started again afterwards. Installing a newer MSI
upgrades the plugin in place.

To uninstall, use Windows "Installed apps" and choose Remove. Setup then asks whether
to keep your plugin settings in SimHub (default) or to delete all plugin files,
including those settings. Silent uninstall: `msiexec /x BDHEnhancedControls-Setup.msi REMOVESETTINGS=1`
deletes the settings, otherwise they are kept.

The Information tab offers a direct download button when a newer release contains
the MSI. If it does not, the tab reports that the installer is unavailable.

To build a release on Windows, install the .NET SDK, SimHub with the official BDH
plugin, and WiX 5 (`dotnet tool install --global wix --version 5.0.2`), then run
`build-and-package.ps1`. Publish the generated `releases/BDHEnhancedControls-Setup.msi`
as an asset with that exact name on the GitHub release, whose tag must match the
plugin version (for example `v0.5.5.11`). The script also produces a manual ZIP package.

## Key features

- Exposes the main available properties from the official BDH Plugin

    <img width="800" alt="BDH Properties" src="Extra/BDH Available properties.png" />
  
- Offers SimHub Actions for all available properties (increase/decrease or switch on/off/toggle),
  except for the orientation (for obvious reasons)

    <img width="800" alt="BDH Controls" src="Extra/BDH Extended controls - bindings.png" />

- Allows the user to define default values for all properties, and add any Conditional values based on Ncalc/javacript formulas

    <img width="800" alt="BDH Extended values" src="Extra/BDH Extended simhub controls.png" />

The **Toggle Haptics** action switches automatic haptics on or off. Enabling it
saves the official plugin's haptics state; disabling it restores that state, or
Off if no state was saved.

## Examples

- Bypasses the haptics when the clutch is fully pressed during a certain amount of time
- Lowers the grind effects to match current RPM
- Disable the grind effects (value set to 0) when the engine is Off, or no game is launched
- De-activates the haptics when launching any unsupported game such as truck simulators

### StreamDeck integration

- <img width="400" alt="BDH StreamDeck+ 1" src="Extra/Streamdeck + - Sample 1.png" />
- <img width="400" alt="BDH StreamDeck+ 2" src="Extra/Streamdeck + - Sample 2.png" />
