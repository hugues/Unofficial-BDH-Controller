# Auto-Update Toggle Feature

## Overview

This feature adds the ability to toggle automatic value updates on a per-property basis. When disabled, users can manually set values without interference from automatic conditions.

## Functionality

### Toggle States

#### Auto-Update ON (Default)
- Current behavior: Automatic conditions evaluate and modify values
- Fallback values determine the default behavior
- Commands from the official plugin update the fallback values
- User override values are ignored

#### Auto-Update OFF
- Conditions are completely ignored
- Current value becomes independently modifiable via commands
- Commands from the official plugin modify the current value, not the fallback
- When toggled OFF, the current override value captures the previous evaluated value

## Properties with Auto-Update Toggle

The following properties support auto-update toggling:

1. **Clutch Biting Point**
2. **Grinding Strength**
3. **Retention Strength**
4. **Unengaged RPM Strength**
5. **Engaged RPM Strength**
6. **Spring Strength**
7. **Haptics**

## Auto-Update Control

Auto-update is controlled using the toggle in each property header. The
**Toggle Haptics** action also switches automatic haptics; the other
auto-update actions are no longer available.

## Data Model

### ConditionalValue Extensions

```csharp
public sealed class ConditionalValue
{
    // Existing fields
    public int DefaultValue { get; set; }
    public bool DefaultBoolean { get; set; }
    public List<Condition> Conditions { get; set; }
    
    // New fields for auto-update toggle
    public bool AutoUpdateEnabled { get; set; } = true;
    public int? OverrideValue { get; set; }
    public bool? OverrideBoolean { get; set; }
}
```

### State Tracking

**Exposed Properties:**
- `AutoUpdateEnabled.[PropertyName]` - Current toggle state for each property (boolean)

**Internal State:**
- When toggle is OFF and no override exists, the current evaluated value is captured
- Override values are session-specific (not persisted between restarts)
- On restart with toggle ON, previous fallback values are used
- On restart with toggle OFF, only the last saved fallback value is available

Haptics are different: enabling automatic haptics captures the official
plugin's current state, and disabling them restores that state (Off if none
was captured). A deferred restoration is retried when the plugin returns.

## Implementation Details

### Evaluation Logic

**EvaluateConditionalNumeric():**
```
if (AutoUpdateEnabled == false AND OverrideValue exists)
    return OverrideValue
else
    return evaluated_conditional_value
```

**EvaluateConditionalBoolean():**
```
if (AutoUpdateEnabled == false AND OverrideBoolean exists)
    return OverrideBoolean
else
    return evaluated_conditional_boolean
```

### Command Behavior

**When AutoUpdateEnabled = true:**
- Increase/Decrease commands modify the DefaultValue
- Conditions can override DefaultValue
- Official plugin command changes affect DefaultValue

**When AutoUpdateEnabled = false:**
- Increase/Decrease commands modify the OverrideValue
- Conditions are completely ignored
- Official plugin command changes affect OverrideValue
- User cannot modify values in the official plugin

## UI Integration

### Properties Exposed for UI Binding

```
AutoUpdateEnabled.Clutch Biting Point
AutoUpdateEnabled.Grinding Strength
AutoUpdateEnabled.Retention Strength
AutoUpdateEnabled.Unengaged RPM Strength
AutoUpdateEnabled.Engaged RPM Strength
AutoUpdateEnabled.Spring Strength
AutoUpdateEnabled.Haptics
```

UI implementations can use these properties to:
- Display the toggle switch state
- Enable/disable the manual value input field accordingly
- Show visual feedback on the auto-update status

## Persistence

- **Override values:** Not persisted (session-only)
- **Toggle state:** Persisted in AutomaticSettings
- **Fallback values:** Persisted in AutomaticSettings (unchanged behavior)

## Backwards Compatibility

- AutoUpdateEnabled defaults to `true` for all properties
- Existing saved settings automatically get AutoUpdateEnabled = true on load
- Override values being null is equivalent to auto-update being enabled
- No breaking changes to existing action system
