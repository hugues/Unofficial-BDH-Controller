using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;
using GameReaderCommon;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SimHub.Plugins;
using SimHub.Plugins.OutputPlugins.Dash.GLCDTemplating;
using SimHub.Plugins.ProfilesCommon;
using User.BDHEnhancedControls;

internal sealed class GameManagerProxy : RealProxy
{
    private readonly GameReaderCommon.GameSettings.Car.CarManager _cars;

    public GameManagerProxy() : base(typeof(IGameManager))
    {
        _cars = (GameReaderCommon.GameSettings.Car.CarManager)
            System.Runtime.Serialization.FormatterServices.GetUninitializedObject(
                typeof(GameReaderCommon.GameSettings.Car.CarManager));
        _cars.GameSettings = (GameReaderCommon.GameSettings.Car.GameSettings)Activator.CreateInstance(
            typeof(GameReaderCommon.GameSettings.Car.GameSettings), true);
        var choices = _cars.GameSettings.GetType().GetProperty("CarSettings");
        if (choices.GetValue(_cars.GameSettings) == null)
        {
            choices.SetValue(_cars.GameSettings, Activator.CreateInstance(choices.PropertyType));
        }
    }

    public override IMessage Invoke(IMessage message)
    {
        var call = (IMethodCallMessage)message;
        var method = (MethodInfo)call.MethodBase;
        object result = method.Name == "get_CarManager" ? _cars :
            method.ReturnType == typeof(string) ? "AssettoCorsa" :
            method.ReturnType == typeof(void) || !method.ReturnType.IsValueType ? null :
            Activator.CreateInstance(method.ReturnType);
        return new ReturnMessage(result, null, 0, call.LogicalCallContext, call);
    }
}

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        if (Environment.GetEnvironmentVariable("BDH_PROFILE_TEST_CHILD") != "1")
        {
            RunIsolated();
            return;
        }

        string simHub = Environment.GetEnvironmentVariable("SIMHUB_TEST_PATH") ??
            @"C:\Program Files (x86)\SimHub";
        AppDomain.CurrentDomain.AssemblyResolve += (sender, args) =>
        {
            string path = Path.Combine(simHub, new AssemblyName(args.Name).Name + ".dll");
            return File.Exists(path) ? Assembly.LoadFrom(path) : null;
        };
        Run();
    }

    private static void RunIsolated()
    {
        string directory = Path.Combine(Path.GetTempPath(), "BDHNativeProfileTests-" + Guid.NewGuid());
        Directory.CreateDirectory(directory);
        try
        {
            string executable = Path.Combine(directory, "NativeProfileTests.exe");
            File.Copy(Assembly.GetExecutingAssembly().Location, executable);
            File.Copy(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "User.BDHEnhancedControls.dll"),
                Path.Combine(directory, "User.BDHEnhancedControls.dll"));
            var start = new ProcessStartInfo(executable)
            {
                UseShellExecute = false,
                WorkingDirectory = directory
            };
            start.EnvironmentVariables["BDH_PROFILE_TEST_CHILD"] = "1";
            using (Process process = Process.Start(start))
            {
                process.WaitForExit();
                if (process.ExitCode != 0)
                {
                    throw new InvalidOperationException("Isolated profile tests failed: " + process.ExitCode);
                }
            }
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Run()
    {
        Environment.CurrentDirectory = AppDomain.CurrentDomain.BaseDirectory;
        Directory.CreateDirectory(Path.Combine(Environment.CurrentDirectory, "JavascriptExtensions"));
        string data = Path.Combine(Environment.CurrentDirectory, "PluginsData");
        if (Directory.Exists(data))
        {
            throw new InvalidOperationException("Run the tests from a clean output directory: " + data);
        }

        string oldProfiles = Path.Combine(data, "BDHExternalControls", "Profiles");
        Directory.CreateDirectory(oldProfiles);
        string legacyPath = Path.Combine(oldProfiles, "Legacy.json");
        var oldProfile = new ParameterProfile { AutoLoad = true };
        var oldSetting = new ConditionalValue { DefaultValue = 640, AutoUpdateEnabled = true };
        oldSetting.Conditions.Add(new Condition
        {
            ConditionFormula = new ExpressionValue("true", Interpreter.NCalc),
            ValueFormula = new ExpressionValue("450", Interpreter.NCalc)
        });
        oldProfile.Values.Add("Spring Strength", oldSetting);
        JObject oldDocument = JObject.FromObject(oldProfile);
        oldDocument["BlockOrder"] = new JArray("Haptics");
        string legacy = oldDocument.ToString();
        File.WriteAllText(legacyPath, legacy);

        var manager = new PluginManager();
        typeof(PluginManager).GetField("_manager", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(manager, new GameManagerProxy().GetTransparentProxy());
        typeof(PluginManager).GetField("Instance", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
            .SetValue(null, manager);
        var plugin = new BDHEnhancedControlsPlugin { PluginManager = manager };
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        string oldCommon = manager.GetCommonStoragePath("BdhExternalControlsPlugin.DynamicSettings.json");
        string newCommon = manager.GetCommonStoragePath("BDHEnhancedControlsPlugin.DynamicSettings.json");
        Directory.CreateDirectory(Path.GetDirectoryName(oldCommon));
        File.WriteAllText(oldCommon, "{\"SelectedTabIndex\":1}");
        var migrateCommon = typeof(BDHEnhancedControlsPlugin).GetMethod("MigrateLegacyCommonSettings", flags);
        migrateCommon.Invoke(plugin, null);
        Require(File.ReadAllText(newCommon) == File.ReadAllText(oldCommon), "Legacy settings were not copied.");
        File.WriteAllText(newCommon, "{\"SelectedTabIndex\":2}");
        migrateCommon.Invoke(plugin, null);
        Require(File.ReadAllText(newCommon).Contains("2"), "Existing new settings were overwritten.");
        var state = (DynamicSettings)typeof(BDHEnhancedControlsPlugin).GetField("_dynamicSettings", flags).GetValue(plugin);
        state.Values["Spring Strength"].IsExpanded = true;
        state.BlockOrder.Add("Spring Strength");

        typeof(BDHEnhancedControlsPlugin).GetMethod("InitializeNativeProfiles", flags).Invoke(plugin, null);
        var settings = (BdhNativeProfileSettings)typeof(BDHEnhancedControlsPlugin)
            .GetField("_nativeProfiles", flags).GetValue(plugin);
        Require(settings.LegacyMigrationComplete && settings.Profiles.Count == 1, "Legacy profile was not migrated.");
        Require(settings.Profiles[0].Settings == settings && settings.Profiles[0].MigrationNeedsReview,
            "The migrated profile was not initialized or marked for review.");
        Require(File.ReadAllText(legacyPath) == legacy, "Migration modified the legacy profile.");
        Require(state.Values["Spring Strength"].DefaultValue == 640, "Migrated values were not activated.");
        var migratedBlocks = state.Values["Spring Strength"].Blocks;
        Require(state.Values["Spring Strength"].AutoUpdateEnabled &&
            migratedBlocks.Count == 1 &&
            migratedBlocks[0].Kind == ConditionBlockKind.Conditional &&
            migratedBlocks[0].ConditionFormula.Expression == "true" &&
            migratedBlocks[0].Children.Count == 1 &&
            migratedBlocks[0].Children[0].Kind == ConditionBlockKind.ReturnValue &&
            migratedBlocks[0].Children[0].ReturnFormula.Expression == "450" &&
            state.Values["Spring Strength"].Conditions.Count == 1,
            "Migration did not preserve the legacy rule as a conditional group containing a return-value leaf.");
        Require(state.Values["Spring Strength"].IsExpanded && state.BlockOrder[0] == "Spring Strength",
            "Migration changed the interface state.");

        var first = settings.CurrentProfile;
        state.Values["Spring Strength"].DefaultValue = 222;
        var second = new BdhNativeProfile { Name = "Second", Values = (JObject)first.Values.DeepClone() };
        second.Values["Spring Strength"]["DefaultValue"] = 800;
        second.Values["Spring Strength"]["AutoUpdateEnabled"] = false;
        settings.AddProfile(second, false);
        settings.CurrentProfile = second;
        Require((int)first.Values["Spring Strength"]["DefaultValue"] == 222, "Switching lost the previous profile.");
        Require(state.Values["Spring Strength"].DefaultValue == 800, "Switching did not apply the new profile.");
        var official = Assembly.LoadFrom(Path.Combine(
            Environment.GetEnvironmentVariable("SIMHUB_TEST_PATH") ?? @"C:\Program Files (x86)\SimHub",
            "User.ActiveShifter.dll"));
        Type deviceType = official.GetType("User.ActiveShifter.DeviceSettings", true);
        object device = Activator.CreateInstance(deviceType);
        typeof(BDHEnhancedControlsPlugin).GetMethod("UpdateDynamicSettings", flags).Invoke(plugin, new[] { device });
        Require((int)deviceType.GetProperty("SpringStrength").GetValue(device) == 800,
            "A manual value from the selected profile was not applied to the shifter.");
        Require(state.Values["Spring Strength"].IsExpanded && state.BlockOrder[0] == "Spring Strength",
            "Switching profiles changed the interface state.");
        settings.CurrentProfile = first;
        settings.CurrentProfile = second;
        settings.CurrentProfile = first;
        var engine = typeof(BDHEnhancedControlsPlugin).GetField("_formulaEngine", flags);
        engine.SetValue(plugin, Activator.CreateInstance(engine.FieldType));

        var evaluateNumeric = typeof(BDHEnhancedControlsPlugin).GetMethod("EvaluateConditionalNumeric", flags);
        var nestedValue = new ConditionalValue { DefaultValue = 123, AutoUpdateEnabled = true };
        var outerGroup = new ConditionBlock
        {
            Kind = ConditionBlockKind.Conditional,
            ConditionFormula = new ExpressionValue("true", Interpreter.NCalc)
        };
        var innerGroup = new ConditionBlock
        {
            Kind = ConditionBlockKind.Conditional,
            ConditionFormula = new ExpressionValue("true", Interpreter.NCalc)
        };
        innerGroup.Children.Add(new ConditionBlock
        {
            Kind = ConditionBlockKind.ReturnValue,
            ReturnMode = ReturnValueMode.Fixed,
            FixedValue = 321
        });
        outerGroup.Children.Add(innerGroup);
        nestedValue.Blocks.Add(outerGroup);
        Require((int)evaluateNumeric.Invoke(plugin, new object[] { "Spring Strength", nestedValue }) == 321,
            "Nested conditional groups did not return a fixed numeric leaf.");
        foreach (string expression in new[] { "", "  " })
        {
            outerGroup.ConditionFormula = new ExpressionValue(expression, Interpreter.NCalc);
            Require((int)evaluateNumeric.Invoke(plugin, new object[] { "Spring Strength", nestedValue }) == 321,
                "A blank conditional expression did not evaluate as true.");
        }
        outerGroup.ConditionFormula = null;
        Require((int)evaluateNumeric.Invoke(plugin, new object[] { "Spring Strength", nestedValue }) == 321,
            "A missing conditional expression did not evaluate as true.");

        var formulaLeaf = new ConditionBlock
        {
            Kind = ConditionBlockKind.ReturnValue,
            ReturnMode = ReturnValueMode.Formula,
            ReturnFormula = new ExpressionValue("450", Interpreter.NCalc)
        };
        nestedValue.Blocks.Clear();
        nestedValue.Blocks.Add(formulaLeaf);
        Require((int)evaluateNumeric.Invoke(plugin, new object[] { "Spring Strength", nestedValue }) == 450,
            "An NCalc return-value leaf did not evaluate.");
        formulaLeaf.ReturnFormula = new ExpressionValue("return 525;", Interpreter.Javascript);
        Require(formulaLeaf.ReturnFormula.Interpreter == Interpreter.Javascript,
            "The JavaScript interpreter selection was not retained by the return-value model.");
        formulaLeaf.ReturnFormula = new ExpressionValue("450", Interpreter.NCalc);
        Require((int)evaluateNumeric.Invoke(plugin, new object[] { "Spring Strength", nestedValue }) == 450,
            "Restoring NCalc did not restore numeric formula evaluation.");

        var noMatch = new ConditionBlock
        {
            Kind = ConditionBlockKind.Conditional,
            ConditionFormula = new ExpressionValue("false", Interpreter.NCalc)
        };
        nestedValue.Blocks.Clear();
        nestedValue.Blocks.Add(noMatch);
        Require((int)evaluateNumeric.Invoke(plugin, new object[] { "Spring Strength", nestedValue }) == 123,
            "A non-matching group did not use the setting fallback.");

        var evaluateBoolean = typeof(BDHEnhancedControlsPlugin).GetMethod("EvaluateConditionalBoolean", flags);
        var booleanSetting = new ConditionalValue { DefaultBoolean = false, AutoUpdateEnabled = true };
        var booleanGroup = new ConditionBlock
        {
            Kind = ConditionBlockKind.Conditional,
            ConditionFormula = new ExpressionValue("true", Interpreter.NCalc)
        };
        booleanGroup.Children.Add(new ConditionBlock
        {
            Kind = ConditionBlockKind.ReturnValue,
            ReturnMode = ReturnValueMode.Fixed,
            FixedBoolean = true
        });
        booleanSetting.Blocks.Add(booleanGroup);
        Require((bool)evaluateBoolean.Invoke(plugin, new object[] { "Haptics", booleanSetting }),
            "A conditional group did not return a fixed boolean leaf.");

        deviceType.GetProperty("SpringStrength").SetValue(device, 700);
        typeof(BDHEnhancedControlsPlugin).GetMethod("UpdateDynamicSettings", flags).Invoke(plugin, new[] { device });
        Require((int)deviceType.GetProperty("SpringStrength").GetValue(device) == 450,
            "A pending manual value replaced the new profile's dynamic value.");

        var haptics = state.Values["Haptics"];
        haptics.DefaultBoolean = false;
        haptics.AutoUpdateEnabled = true;
        haptics.Conditions.Add(new Condition
        {
            ConditionFormula = new ExpressionValue("true", Interpreter.NCalc),
            ValueFormula = new ExpressionValue("true", Interpreter.NCalc)
        });
        var toggleHaptics = typeof(BDHEnhancedControlsPlugin).GetMethod("ToggleHaptics", flags);
        toggleHaptics.Invoke(plugin, new[] { device });
        toggleHaptics.Invoke(plugin, new[] { device });
        typeof(BDHEnhancedControlsPlugin).GetMethod("UpdateDynamicSettings", flags).Invoke(plugin, new[] { device });
        Require((bool)deviceType.GetProperty("IsEnabled").GetValue(device) && !haptics.DefaultBoolean,
            "An active haptics condition did not take priority over its fallback.");
        typeof(BDHEnhancedControlsPlugin).GetMethod("SetAutoUpdate", flags)
            .Invoke(plugin, new object[] { manager, "Haptics", false });
        typeof(BDHEnhancedControlsPlugin).GetMethod("UpdateDynamicSettings", flags).Invoke(plugin, new[] { device });
        Require(!(bool)deviceType.GetProperty("IsEnabled").GetValue(device),
            "Disabling dynamic haptics did not apply Off.");
        settings.CurrentProfile = second;

        settings.EnablePerGameProfile = false;
        string json = JsonConvert.SerializeObject(settings);
        Require(!json.Contains("\"IsExpanded\"") && !json.Contains("\"BlockOrder\""),
            "Native profiles contain interface state.");
        var imported = JsonConvert.DeserializeObject<BdhNativeProfile>(
            "{\"Values\":{\"Spring Strength\":{\"DefaultValue\":123,\"IsExpanded\":true}},\"BlockOrder\":[\"Haptics\"]}");
        Require(!JsonConvert.SerializeObject(imported).Contains("\"IsExpanded\""),
            "Importing an old profile retained the block expansion state.");
        oldProfile.Game = "AssettoCorsa";
        oldProfile.Car = "car1";
        var migratedCar = BdhNativeProfile.FromLegacy("Car", oldProfile);
        Require(migratedCar.GameCode == "AssettoCorsa" && migratedCar.CarChoices.Count == 1 &&
            migratedCar.CarChoices[0].CarId == "car1" && migratedCar.MigrationNeedsReview,
            "Migration did not retain the legacy game and car for review.");
        var restored = JsonConvert.DeserializeObject<BdhNativeProfileSettings>(json);
        Require(restored.LegacyMigrationComplete && restored.Profiles.Count == 2 && !restored.EnablePerGameProfile,
            "Native settings did not survive serialization.");
        settings.EnablePerGameProfile = true;
        var clone = second.Clone();
        Require(clone.ProfileId != second.ProfileId && (int)clone.Values["Spring Strength"]["DefaultValue"] == 800,
            "Native profile cloning lost the parameter values.");
        var metadata = first.Clone();
        metadata.Name = "Edited";
        first.CopyProfilePropertiesFrom(metadata);
        Require(first.Name == "Edited" && !first.MigrationNeedsReview &&
            (int)first.Values["Spring Strength"]["DefaultValue"] == 222,
            "Editing profile metadata changed its parameters or retained its migration warning.");
        var application = new System.Windows.Application();
        application.Resources["MetroComboBox"] = new System.Windows.Style(typeof(System.Windows.Controls.ComboBox));
        var ui = new ProfilesManager<BdhNativeProfile, BdhNativeProfileSettings>(settings);
        Require(ui.Settings == settings, "Native profile manager did not bind to the plugin settings.");
        var selector = new ProfileCombobox { ProfileSettings = settings, DataContext = settings };
        Require(selector.ProfileSettings == settings, "Native profile selector did not bind to the plugin settings.");
        var editor = new ProfileProperties(first);
        Require(editor.ProfileContent == first.ProfileContentControl,
            "Native profile editor did not accept the migrated profile.");
        var choices = ((System.Windows.Controls.Grid)selector.Content).Children
            .OfType<System.Windows.Controls.ComboBox>().Single();
        Require(choices.Items.Count == 2, "Native selector did not display the profiles.");
        choices.SelectedItem = first;
        Require(ReferenceEquals(settings.CurrentProfile, first) &&
            state.Values["Spring Strength"].DefaultValue == 222,
            "The native selector did not activate the chosen profile.");
        choices.SelectedItem = second;
        Require(ReferenceEquals(settings.CurrentProfile, second) &&
            state.Values["Spring Strength"].DefaultValue == 800,
            "The native selector did not reactivate the second profile.");

        var targeted = new BdhNativeProfile
        {
            Name = "Targeted",
            GameCode = "AssettoCorsa",
            Values = (JObject)second.Values.DeepClone()
        };
        targeted.Values["Spring Strength"]["DefaultValue"] = 950;
        targeted.CarChoices.Add(new CarChoice { GameCode = "AssettoCorsa", CarId = "car1", CarModel = "Car One" });
        settings.AddProfile(targeted, false);
        typeof(PluginManager).GetProperty("LastCarId").GetSetMethod(true).Invoke(manager, new object[] { "car1" });
        typeof(BdhNativeProfileSettings).BaseType.GetMethod("GameLoaded", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(settings, new object[] { null, EventArgs.Empty });
        Require(ReferenceEquals(settings.CurrentProfile, targeted) &&
            state.Values["Spring Strength"].DefaultValue == 950,
            "The native best-match selection did not activate the matching car profile.");
        Require((int)second.Values["Spring Strength"]["DefaultValue"] == 800,
            "Automatic switching did not preserve the previous profile.");

        var restarted = new BDHEnhancedControlsPlugin { PluginManager = manager };
        typeof(BDHEnhancedControlsPlugin).GetMethod("InitializeNativeProfiles", flags).Invoke(restarted, null);
        var reloaded = (BdhNativeProfileSettings)typeof(BDHEnhancedControlsPlugin)
            .GetField("_nativeProfiles", flags).GetValue(restarted);
        Require(reloaded.LegacyMigrationComplete && reloaded.Profiles.Count == 3,
            "Restarting lost profiles or repeated the legacy migration.");
        var restartedState = (DynamicSettings)typeof(BDHEnhancedControlsPlugin)
            .GetField("_dynamicSettings", flags).GetValue(restarted);
        Require(restartedState.Values["Spring Strength"].DefaultValue == 950,
            "Restarting did not restore the active native profile.");

        var invalid = new BdhNativeProfile { Name = "Invalid", Values = new JObject() };
        settings.AddProfile(invalid, false);
        settings.CurrentProfile = invalid;
        Require(ReferenceEquals(settings.CurrentProfile, targeted) &&
            state.Values["Spring Strength"].DefaultValue == 950,
            "An invalid profile replaced the previously active profile.");
        settings.RemoveProfile(invalid);

        settings.RemoveProfile(targeted);
        var remaining = settings.CurrentProfile;
        var loaded = (BdhNativeProfile)typeof(BDHEnhancedControlsPlugin)
            .GetField("_loadedNativeProfile", flags).GetValue(plugin);
        Require(ReferenceEquals(remaining, loaded) && remaining != null &&
            state.Values["Spring Strength"].DefaultValue == (int)remaining.Values["Spring Strength"]["DefaultValue"],
            "Deleting the active profile did not activate a remaining profile.");

        var currentProfiles = new BdhNativeProfileSettings { LegacyMigrationComplete = true };
        currentProfiles.Init();
        var currentProfile = new BdhNativeProfile
        {
            Name = "Collision",
            Values = JObject.FromObject(new System.Collections.Generic.Dictionary<string, ConditionalValue>
                { ["Spring Strength"] = new ConditionalValue { DefaultValue = 321 } })
        };
        currentProfiles.AddProfile(currentProfile, false);
        var legacyProfiles = new BdhNativeProfileSettings();
        legacyProfiles.Init();
        var legacyProfile = new BdhNativeProfile
        {
            Name = "Collision",
            Values = JObject.FromObject(new System.Collections.Generic.Dictionary<string, ConditionalValue>
                { ["Spring Strength"] = new ConditionalValue { DefaultValue = 654 } })
        };
        legacyProfiles.AddProfile(legacyProfile, false);
        string oldNative = manager.GetCommonStoragePath("BdhExternalControlsPlugin.NativeProfiles.json");
        string newNative = manager.GetCommonStoragePath("BDHEnhancedControlsPlugin.NativeProfiles.json");
        File.WriteAllText(oldNative, JsonConvert.SerializeObject(legacyProfiles));
        File.WriteAllText(newNative, JsonConvert.SerializeObject(currentProfiles));
        var migrationPlugin = new BDHEnhancedControlsPlugin { PluginManager = manager };
        typeof(BDHEnhancedControlsPlugin).GetMethod("InitializeNativeProfiles", flags).Invoke(migrationPlugin, null);
        var migrated = (BdhNativeProfileSettings)typeof(BDHEnhancedControlsPlugin)
            .GetField("_nativeProfiles", flags).GetValue(migrationPlugin);
        Require(migrated.Profiles.Any(p => p.Name == "Collision" && (int)p.Values["Spring Strength"]["DefaultValue"] == 321) &&
            migrated.Profiles.Any(p => p.Name == "Collision (imported 1)" && (int)p.Values["Spring Strength"]["DefaultValue"] == 654),
            "Conflicting old and new profiles were not preserved under separate names.");
        var migratedRestart = new BDHEnhancedControlsPlugin { PluginManager = manager };
        typeof(BDHEnhancedControlsPlugin).GetMethod("InitializeNativeProfiles", flags).Invoke(migratedRestart, null);
        var migratedAgain = (BdhNativeProfileSettings)typeof(BDHEnhancedControlsPlugin)
            .GetField("_nativeProfiles", flags).GetValue(migratedRestart);
        Require(migratedAgain.Profiles.Count == migrated.Profiles.Count,
            "Restarting imported legacy profiles more than once.");

        var propertyManager = new PluginManager();
        typeof(PluginManager).GetField("_manager", flags)
            .SetValue(propertyManager, new GameManagerProxy().GetTransparentProxy());
        typeof(PluginManager).GetField("Instance", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
            .SetValue(null, propertyManager);
        new BDHEnhancedControlsPlugin().Init(propertyManager);
        string[] parameters = {
            "ClutchBitingPoint", "GrindingStrength", "RetentionStrength",
            "UnengagedRevolutionsStrength", "EngagedRevolutionsStrength", "SpringStrength", "Haptics"
        };
        var expectedProperties = parameters.SelectMany(name =>
            new[] { "", ".Dynamic", ".Fallback" }
                .Select(suffix => "BDHEnhancedControlsPlugin." + name + suffix))
            .Concat(new[] { "BDHEnhancedControlsPlugin.BdhPluginAvailable", "BDHEnhancedControlsPlugin.ShifterConnected" })
            .OrderBy(name => name, StringComparer.Ordinal);
        var actualProperties = propertyManager.GetAllPropertiesNames()
            .Where(name => name.StartsWith("BDHEnhancedControlsPlugin.", StringComparison.Ordinal) ||
                           name.StartsWith("BdhExternalControlsPlugin.", StringComparison.Ordinal))
            .OrderBy(name => name, StringComparer.Ordinal);
        Require(expectedProperties.SequenceEqual(actualProperties),
            "Plugin initialization did not register exactly the current property names.");
        Console.WriteLine("Native profile tests passed.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
