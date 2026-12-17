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

## Developer setup

The project builds on Windows and targets `.NET Framework 4.8.1`. A .NET 8 SDK or newer is required to run the .NET build tooling.

### Prerequisites

Install the following components:

- Windows with SimHub and the official **BDH Active Shifter** plugin
- .NET SDK 10 or newer
- .NET Framework 4.8.1 reference assemblies (restored automatically by NuGet)
- Inno Setup 6
- SimHub assemblies, normally available in `C:\Program Files (x86)\SimHub`

SimHub must contain the DLLs referenced by `BDHEnhancedControls.csproj`, including `SimHub.Plugins.dll`, `GameReaderCommon.dll` and `User.ActiveShifter.dll`.

### Check the build environment

From the project directory, run:

```powershell
.\Check-BuildPrerequisites.ps1
```

The check reports the SDK, .NET Framework reference assemblies, SimHub installation, required SimHub DLLs and Inno Setup. It exits with code `1` while one or more components are missing.

.NET 10 and Inno Setup 6 can be installed with:

```powershell
.\Check-BuildPrerequisites.ps1 -InstallMissing
```

The .NET Framework 4.8.1 reference assemblies are restored by NuGet. If SimHub is installed elsewhere, specify the location:

```powershell
.\Check-BuildPrerequisites.ps1 -SimHubPath "C:\chemin\vers\SimHub"
```

PowerShell execution policy can block local scripts. If necessary, run:

```powershell
powershell -ExecutionPolicy Bypass -NoProfile -File .\Check-BuildPrerequisites.ps1
```

### Compile

Build the plugin in Release mode only:

```powershell
dotnet build .\BDHEnhancedControls.csproj --configuration Release --nologo
```

The primary output is generated under `bin\Release\net481\`. It contains `User.BDHEnhancedControls.dll`, `User.BDHEnhancedControls.pdb` and the French resource assembly.

To compile the plugin and create the Windows installer:

```powershell
.\build-and-package.ps1
```

The installer is written to:

```text
releases\BDH-ActiveShifter-EnhancedControls-<version>-Setup.exe
```

Use `build-and-package.bat` as the Windows command-prompt alternative. The optional `-OutputDir` parameter accepts a relative or absolute output directory:

```powershell
.\build-and-package.ps1 -OutputDir "C:\temp\bdh-release"
```

### Publish a release

Before publishing:

1. Increase `Version`, `AssemblyVersion` and `FileVersion` in `BDHEnhancedControls.csproj` consistently.
2. Run `.\Check-BuildPrerequisites.ps1` and resolve every missing component.
3. Run `.\build-and-package.ps1`.
4. Verify the generated installer and test it with SimHub closed.
5. Create a GitHub tag matching the version with a `v` prefix, for example `v0.7.1`.
6. Attach `BDH-ActiveShifter-EnhancedControls-0.7.1-Setup.exe` as a release asset with exactly that filename.

The installer filename and GitHub tag must match the project's release metadata used by the in-app update check. Do not publish a ZIP as the update asset.

### Tests and troubleshooting

PowerShell test scripts are available in `tests\`. Run the relevant script from the project directory after changing the corresponding behavior.

If the build fails:

- Run `dotnet --info` and confirm that at least one .NET 10 or newer SDK is listed.
- Run `dotnet build .\BDHEnhancedControls.csproj --configuration Release --nologo` directly to show C# compiler errors.
- Confirm `C:\Program Files (x86)\SimHub\User.ActiveShifter.dll` and the other project references exist.
- Confirm `ISCC.exe` is in `PATH` or in `C:\Users\<name>\AppData\Local\Programs\Inno Setup 6\ISCC.exe`.
- Check the project output and the version in `BDHEnhancedControls.csproj`.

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