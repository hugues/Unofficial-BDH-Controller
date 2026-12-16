# BDH H-Pattern Active Shifter – Extended controls for SimHub

**WARNING** This is an **UNOFFICIAL** plugin, it comes as-is, without any warranty.

This plugin allows extended SimHub controls over your BDH H-Pattern Active Shifter.

## Installation and updates

Download `BDH-ActiveShifter-EnhancedControls-<version>-Setup.exe` from the latest GitHub release and run it
on Windows. Select the folder containing `SimHubWPF.exe`. The installer requests
SimHub to close normally, installs the plugin and its language files, then starts
SimHub again. It does not replace the official BDH plugin. Administrator rights
may be required to write to the SimHub installation folder.

When upgrading from BDH External Controls, the installer removes the old plugin
and French resource DLLs so both plugins do not load. Existing `.backup` files
are left untouched. Legacy settings and profiles are imported without deleting
their originals; existing new settings are not overwritten.

The Information tab offers a direct download button when a newer release contains
the installer. If it does not, the tab reports that the installer is unavailable.
Use **Check for updates** to check again without restarting SimHub.

To build a release, install Inno Setup 6 and the .NET SDK on a Windows machine
with SimHub and the official BDH plugin installed, then run `build-and-package.ps1`.
Publish the generated `releases/BDH-ActiveShifter-EnhancedControls-<version>-Setup.exe`
on the GitHub release, whose tag must match the version in the filename
(for example `v0.7.1` and `BDH-ActiveShifter-EnhancedControls-0.7.1-Setup.exe`).

## Key features

- Exposes the main available properties from the official BDH Plugin

    <img width="800" alt="BDH Properties" src="Extra/Properties.png" />
  
- Offers SimHub Actions for all available properties (increase/decrease or switch on/off/toggle),
  except for the orientation (for obvious reasons)
- Allows the user to define default values for all properties, and add any Conditional values based on Ncalc/javacript formulas

    <img width="800" alt="BDH Controls" src="Extra/Bindings - Computed values.png" />

- Offers a per-game / per-car settings experience through SimHub's profiles managser

    <img width="800" alt="BDH Extended values" src="Extra/Profiles.png" />

- Uses SimHub's profiles manager to save and restore parameter settings (fallback values, conditions and
  dynamic mode). Input bindings, block order and expansion state are not part of profiles. Select or manage
  profiles at the top of the Settings page; automatic selection follows SimHub's best-match rules.
  Existing JSON profiles in `PluginsData\BDHEnhancedControls\Profiles` are imported once and left untouched.
  Review each imported profile's game and car selections in the manager: the former car model text may not
  be the car ID expected by SimHub, and native automatic-selection rules differ from the previous ones.
  Native profiles are stored in SimHub's common plugin settings.

Each parameter needs at least one condition before dynamic mode can be enabled.
For numeric parameters, disabling dynamic mode initially applies the fallback.
For haptics, disabling dynamic mode instead applies **Off**, without changing
the fallback. **Toggle Dynamic Haptics** switches dynamic mode; **Toggle
Haptics** inverts the fallback in dynamic mode or the official haptics value in
manual mode. The value switch displays the official haptics state and is
editable only in manual mode. The former **Toggle Haptics Value**
action remains an alias. Existing bindings to **Toggle Haptics** must be
reassigned to **Toggle Dynamic Haptics** if they should continue changing modes.

Parameter properties use `BDHEnhancedControlsPlugin.<Parameter>` for the current
value, plus `.Dynamic` and `.Fallback`. The former `.Current` suffix and the
`BdhExternalControlsPlugin` property prefix are no longer available; update
existing formulas and dashboards. Action bindings using the old prefix remain
supported.

## Examples

- Bypasses the haptics when the clutch is fully pressed during a certain amount of time
- Lowers the grind effects to match current RPM
- Disable the grind effects (value set to 0) when the engine is Off, or no game is launched
- De-activates the haptics when launching any unsupported game such as truck simulators

### Using a extra "Push-to-disable" haptics

Here is an example of this `ClutchDisengaged` configuration, mapped with a delayed
axis-to-button, and a threshold put to the extreme end :

- <img width="400" alt="Control Mapper - Clutch Disengaged Delayed Axis-to-Button" src="Extra/Sample - ControlMapper ClutchDisengaged.png" />

Now you are free to use this trigger inside your formula conditions to detect
the physical clutch (disregarding the `[Clutch]` value from the Game).

### StreamDeck integration

The examples in `Extra` use SimHub's Stream Deck integration. The haptics button
uses short press for **Toggle Haptics** and long press for **Toggle Dynamic
Haptics**. Some clutch displays refer to a vJoy device named `vJoy_Device`
(axis Z and buttons 0/1) using Control Mapper Plugin; adapt these references to
your setup. The haptics, retention and vibration examples also reference this
external Control Mapper input `ClutchDisengaged`; configure it in
Control Mapper or adapt those formulas if your input has a different name.

- <img width="400" alt="BDH StreamDeck+ 1" src="Extra/Streamdeck + - Sample 1.png" />
- <img width="400" alt="BDH StreamDeck+ 2" src="Extra/Streamdeck + - Sample 2.png" />