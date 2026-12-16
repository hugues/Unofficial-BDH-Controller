# Auto-Update Toggle Feature - Implementation Summary

> Historical implementation note; behavior, property names, actions and packaging
> below may be outdated. See [the current user guide](AUTO_UPDATE_USER_GUIDE.md) and
> [build guide](BUILD_GUIDE.md).

## Overview

The Auto-Update Toggle feature has been successfully implemented. This feature allows users to toggle dynamic value updates on a per-property basis, providing fine-grained control over when values should be dynamically updated vs. manually controlled.

## Commits Created

### Commit 1: feat(auto-update-toggle): Core Logic
**Hash:** 52900b3

Implemented the core functionality:
- Added `AutoUpdateEnabled`, `OverrideValue`, and `OverrideBoolean` properties to `ConditionalValue` class
- Modified `EvaluateConditionalNumeric()` to check override values when AutoUpdateEnabled is false
- Modified `EvaluateConditionalBoolean()` to check override values when AutoUpdateEnabled is false  
- Modified `AdjustDefaultValue()` to modify override values when AutoUpdateEnabled is false
- Originally implemented auto-update action handlers, since removed. Use the
  toggle in each property header, or **Toggle Haptics** for dynamic haptics.
- Exposed `AutoUpdateEnabled.[PropertyName]` delegates for UI binding

### Commit 2: ui(auto-update-toggle): UI Integration
**Hash:** 56ee2bc

Implemented the user interface:
- Modified `AddDynamicEditor()` to include Auto-Update toggle checkbox at the top of each property section
- Toggle state drives manual value input functionality:
  - When ON (checked): Dynamic conditions evaluate normally
  - When OFF (unchecked): Override values take precedence
- Initially captured the current value when toggling OFF; numeric properties now use their fallback value instead
- Added auto-clear of override values when toggling ON
- Added English localization: "Auto-Update"
- Added French localization: "Mise à jour automatique"

## Properties with Auto-Update Toggle

The following properties support per-property auto-update control:

1. **Clutch Biting Point**
2. **Grinding Strength**
3. **Retention Strength**
4. **Unengaged RPM Strength**
5. **Engaged RPM Strength**
6. **Spring Strength**
7. **Haptics**

## Technical Details

### State Machine

```
AUTO-UPDATE ON (default)
├── Conditions can evaluate and modify values
├── Fallback values determine defaults
└── Official plugin changes affect fallback

AUTO-UPDATE OFF
├── Conditions completely ignored
├── Numeric properties initially use their fallback value
├── Override values take precedence
├── Current value independently modifiable
└── Official plugin changes affect override
```

### Data Flow

**Numeric Value Evaluation:**
```csharp
if (!AutoUpdateEnabled && OverrideValue != null)
    return OverrideValue
else
    return evaluated_conditional_value_or_default
```

**Boolean Value Evaluation:**
```csharp
if (!AutoUpdateEnabled && OverrideBoolean != null)
    return OverrideBoolean
else
    return evaluated_conditional_boolean_or_default
```

### Command Behavior Changes

#### Increase/Decrease Commands
- **When AutoUpdateEnabled = true:** Modifies `DefaultValue`
- **When AutoUpdateEnabled = false:** Modifies `OverrideValue`

#### Apply Commands (Enable/Disable/Toggle)
- **When AutoUpdateEnabled = true:** Modifies device settings immediately
- **When AutoUpdateEnabled = false:** Modifies device settings and captures override

## User Workflow

### Scenario 1: Normal Operation (Auto-Update ON)
1. User checks the "Auto-Update" checkbox (default)
2. Conditions evaluate based on game state
3. Values update dynamically
4. User can adjust fallback values via UI or commands
5. Official plugin values update fallback values

### Scenario 2: Manual Control (Auto-Update OFF)
1. User unchecks the "Auto-Update" checkbox
2. The numeric fallback value becomes the initial manual override
3. Conditions are completely ignored
4. User can manually adjust value via commands
5. Official plugin changes only affect the override value
6. User can re-enable Auto-Update anytime

## Persistence

- **Auto-Update Toggle State:** Persisted in DynamicSettings
- **Override Values:** Session-only (not persisted between restarts)
- **Fallback Values:** Persisted (unchanged from previous behavior)

## Backwards Compatibility

- All properties default to `AutoUpdateEnabled = true`
- Existing saved settings dynamically get AutoUpdateEnabled = true on load
- Override values being null is equivalent to auto-update being enabled
- No breaking changes to existing action system or API

## Testing Recommendations

1. **Toggle Functionality:**
   - Toggle auto-update ON/OFF for each property
   - Verify conditions are evaluated when ON
   - Verify conditions are ignored when OFF

2. **Value Override:**
   - Verify numeric fallback values are applied when toggling OFF
   - Verify override values clear when toggling ON
   - Test Increase/Decrease commands in both states

3. **Official Plugin Interaction:**
   - Verify changes from official plugin work correctly
   - Test with auto-update ON and OFF states
   - Verify override behavior is correct

4. **Persistence:**
   - Save settings and restart SimHub
   - Verify toggle state is restored
   - Verify default/fallback values are correct

5. **UI:**
   - Verify toggle checkbox appears in all property sections
   - Test on-the-fly toggling in real gameplay
   - Verify visual feedback is clear

## Files Modified

- `BDHEnhancedControlsPlugin.cs` - Core logic and UI implementation
- `Languages/User.BDHEnhancedControls.resx` - English localizations
- `Languages/User.BDHEnhancedControls.fr.resx` - French localizations
- `FEATURE_AUTO_UPDATE_TOGGLE.md` - Feature documentation

## Build Status

✅ Build successful
✅ No compilation errors
✅ All changes packaged correctly

Package created: `User.BDHEnhancedControls_56ee2bc_2026-12-08_19-26-47.zip`
