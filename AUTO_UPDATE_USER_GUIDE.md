# Auto-Update Toggle Feature - User Guide

## Overview

The Auto-Update Toggle feature allows you to control whether each property's value is dynamically updated based on conditions or manually set.

## Quick Start

For each property (Clutch Biting Point, Grinding Strength, etc.):

1. **Auto-Update ON (checked)** ✅
   - Dynamic conditions evaluate based on game state
   - Values update dynamically
   - Fallback values define the defaults

2. **Auto-Update OFF (unchecked)** ❌
   - Conditions are ignored
   - Numeric properties switch to their fallback value
   - Haptics switches to Off, independently of its fallback
   - Current value becomes independently modifiable
   - Official plugin changes update your manual value
   - You have full control over the value

## Properties with Auto-Update Toggle

Each of these properties has an auto-update toggle:

| Property | Use Case |
|----------|----------|
| **Clutch Biting Point** | Fixed or dynamic based on conditions? |
| **Grinding Strength** | Constant or conditional? |
| **Retention Strength** | Manual or dynamic? |
| **Unengaged RPM Strength** | Fixed RPM feedback or conditional? |
| **Engaged RPM Strength** | Fixed RPM or dynamic? |
| **Spring Strength** | Constant spring or variable? |
| **Haptics** | Always use conditions or manual override? |

## Typical Workflows

### Workflow 1: Race-Day Setup (Auto-Update ON)
You want to use dynamic conditions based on track/car:
1. Set up conditions for different cars/tracks
2. ✅ Enable auto-update for the properties with conditions
3. Fallback values act as default when no condition matches
4. Values dynamically adjust as you race

### Workflow 2: Testing Setup (Auto-Update OFF)
You want to test specific values without interference:
1. ❌ Disable auto-update for the property you're testing
2. Use in-game commands or UI to adjust your test value
3. Conditions are ignored; your manual value is used
4. When done, re-enable auto-update or adjust fallback and re-enable

### Workflow 3: Mixed Setup
Some properties dynamic, some manual:
1. ✅ Enable auto-update for properties that should be conditional
2. ❌ Disable auto-update for properties you want to control manually
3. Each operates independently

## Auto-Update Control

Use the toggle in each property header or the assignable **Toggle Dynamic**
action to enable or disable dynamic updates; at least one condition is required
to enable it. **Toggle Dynamic Haptics** switches dynamic haptics. For each parameter, the SimHub properties
`BDHEnhancedControlsPlugin.<Parameter>.Dynamic`, `.Current` and `.Fallback`
expose its dynamic state, current value and fallback value. The former property
names and the `BdhExternalControlsPlugin` property prefix are no longer available;
update existing formulas and dashboards to use the current names.

Disabling dynamic haptics applies Off without changing the fallback. The value
switch shows the current official state and is editable only in manual mode.
The **Toggle Haptics** action inverts the fallback while dynamic mode is on,
or the official haptics value while it is off. **Toggle Haptics Value**
remains an alias. Existing bindings to **Toggle Haptics** that should switch
the mode must be reassigned to **Toggle Dynamic Haptics**.

## State Preservation

### What Gets Saved
✅ Auto-Update toggle state (ON/OFF for each property)
✅ Fallback values (defaults when no condition matches)
✅ Condition formulas and settings

### What Gets Lost Between Restarts
❌ Manual override values (session-only)
- If you disable auto-update, modify the value, then restart SimHub, 
  the manual value is lost but the toggle state is remembered

### Recommendation
If you want to preserve manual values, adjust the Fallback value instead, 
then re-enable auto-update. The fallback value will be saved.

## Tips & Tricks

**Tip 1: Testing a New Condition**
- Keep auto-update ON for the property
- Add your new condition and test
- If it works, keep it; otherwise delete it
- No need to manage override values

**Tip 2: Emergency Override**
- During a race, disable auto-update to take manual control
- Adjust your value with commands
- After the race, enable auto-update or adjust fallback and re-enable

**Tip 3: Per-Track Fine-Tuning**
- Use conditions with auto-update ON for each track
- In special cases, disable auto-update to override for that session
- Original settings are preserved for next time

**Tip 4: Gradual Transition**
- Add conditions before enabling auto-update for the desired properties
- Disable auto-update for specific properties you want more control over
- Keep fallback values as your safety defaults

## Troubleshooting

**Q: I disabled auto-update but my value changed when I restarted SimHub**
A: Override values are session-only and don't persist. If you want to save a custom value:
   - Adjust the Fallback value instead
   - Disable auto-update if you want manual control

**Q: Conditions aren't working**
A: Check that auto-update is enabled (✅) for that property. When disabled (❌), all conditions are ignored.

**Q: I can't remember if auto-update is on or off for a property**
A: Look at the checkbox in the UI - checked (✅) means ON, unchecked (❌) means OFF.

**Q: Official plugin changes aren't affecting my value**
A: When auto-update is OFF, manual values take precedence. The official plugin will update your manual value, but your conditions won't evaluate. Enable auto-update if you want conditions to control the value.

## Technical Details

For users interested in the implementation:

- When auto-update is ON: Conditions evaluate first, fallback value is used if no condition matches
- When auto-update is OFF: Conditions are skipped entirely, override value is used
- Increase/Decrease commands modify the appropriate value based on toggle state
- Official plugin integration respects the toggle state

## Localization

The feature supports multiple languages:
- **English:** "Auto-Update"
- **French:** "Mise à jour automatique"

The UI dynamically displays in your SimHub language setting.
