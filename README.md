# BDH H-Pattern Active Shifter – Extended controls for SimHub

**WARNING** This is an **UNOFFICIAL** plugin, it comes as-is, without any warranty.

This plugin allows extended SimHub controls over your BDH H-Pattern Active Shifter.

## Installation and updates

Download `BDHEnhancedControls-Setup.exe` from the latest GitHub release and run it
on Windows. Select the folder containing `SimHubWPF.exe`. The installer requests
SimHub to close normally, installs the plugin and its language files, then starts
SimHub again. It does not replace the official BDH plugin. Administrator rights
may be required to write to the SimHub installation folder.

The Information tab offers a direct download button when a newer release contains
the installer. If it does not, the tab reports that the installer is unavailable.

To build a release, install Inno Setup 6 and the .NET SDK on a Windows machine
with SimHub and the official BDH plugin installed, then run `build-and-package.ps1`.
Publish the generated `releases/BDHEnhancedControls-Setup.exe` as an asset with
that exact name on the GitHub release, whose tag must match the plugin version
(for example `v0.7.1`).

## Key features

- Exposes the main available properties from the official BDH Plugin

    <img width="800" alt="BDH Properties" src="Extra/BDH Available properties.png" />
  
- Offers SimHub Actions for all available properties (increase/decrease or switch on/off/toggle),
  except for the orientation (for obvious reasons)

    <img width="800" alt="BDH Controls" src="Extra/BDH Extended controls - bindings.png" />

- Allows the user to define default values for all properties, and add any Conditional values based on Ncalc/javacript formulas

    <img width="800" alt="BDH Extended values" src="Extra/BDH Extended simhub controls.png" />

- Uses SimHub's profiles manager to save and restore parameter settings (fallback values, conditions and
  dynamic mode). Input bindings, block order and expansion state are not part of profiles. Select or manage
  profiles at the top of the Settings page; automatic selection follows SimHub's best-match rules.
  Existing JSON profiles in `PluginsData\BDHEnhancedControls\Profiles` are imported once and left untouched.
  Review each imported profile's game and car selections in the manager: the former car model text may not
  be the car ID expected by SimHub, and native automatic-selection rules differ from the previous ones.
  Native profiles are stored in SimHub's common plugin settings.

The **Toggle Haptics** action switches dynamic haptics on or off. Disabling it
applies the fallback value. The separate **Toggle Haptics Value** action and
switch invert the fallback in dynamic mode, or the official value in manual mode.

## Examples

- Bypasses the haptics when the clutch is fully pressed during a certain amount of time
- Lowers the grind effects to match current RPM
- Disable the grind effects (value set to 0) when the engine is Off, or no game is launched
- De-activates the haptics when launching any unsupported game such as truck simulators

### StreamDeck integration

- <img width="400" alt="BDH StreamDeck+ 1" src="Extra/Streamdeck + - Sample 1.png" />
- <img width="400" alt="BDH StreamDeck+ 2" src="Extra/Streamdeck + - Sample 2.png" />
