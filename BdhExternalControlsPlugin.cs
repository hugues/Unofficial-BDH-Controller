using GameReaderCommon;
using SimHub.Plugins;
using System;
using System.Globalization;
using User.ActiveShifter;

namespace User.BDHExternalControls
{
    [PluginName("BDH External Controls 0.5.5.2 (test)")]
    [PluginDescription("External SimHub actions for BDH Active Shifter settings.")]
    [PluginAuthor("Local prototype")]
    public sealed class BdhExternalControlsPlugin : IPlugin, IDataPlugin
    {
        private const int MinimumSetting = 0;
        private const int MaximumSetting = 1000;
        private const int AdjustmentStep = 10;

        public PluginManager PluginManager { get; set; }

        public void Init(PluginManager pluginManager)
        {
            PluginManager = pluginManager;

            RegisterSettingProperty("BdhPluginAvailable", _ => true, false);
            RegisterSettingProperty("ShifterConnected", _ =>
            {
                DevicePlugin bdhPlugin = pluginManager.GetPlugin<DevicePlugin>();
                return bdhPlugin != null &&
                    bdhPlugin.DeviceController != null &&
                    bdhPlugin.DeviceController.IsConnected;
            }, false);
            RegisterSettingProperty("HapticsEnabled", settings => settings.IsEnabled, false);
            RegisterSettingProperty("IsInverted", settings => settings.IsInverted, false);
            RegisterSettingProperty("ClutchBitingPoint", settings => settings.ClutchBitingPoint, -1);
            RegisterSettingProperty("GrindingStrength", settings => settings.GrindingStrength, -1);
            RegisterSettingProperty("RetentionStrength", settings => settings.RetentionStrength, -1);
            RegisterSettingProperty("UnengagedRevolutionsStrength", settings => settings.UnengagedRevolutionsStrength, -1);
            RegisterSettingProperty("EngagedRevolutionsStrength", settings => settings.EngagedRevolutionsStrength, -1);
            RegisterSettingProperty("SpringStrength", settings => settings.SpringStrength, -1);
            RegisterSettingProperty("ShowSpeedPlot", settings => settings.ShowSpeedPlot, false);
            RegisterSettingProperty("ShowRpmPlot", settings => settings.ShowRpmPlot, false);
            RegisterSettingProperty("ShowClutchPlot", settings => settings.ShowClutchPlot, false);
            RegisterSettingProperty("ShowGearPlot", settings => settings.ShowGearPlot, false);

            RegisterNumeric(
                "Clutch Biting Point",
                settings => settings.ClutchBitingPoint,
                (settings, value) => settings.ClutchBitingPoint = value);
            RegisterNumeric(
                "Grinding Strength",
                settings => settings.GrindingStrength,
                (settings, value) => settings.GrindingStrength = value);
            RegisterNumeric(
                "Retention Strength",
                settings => settings.RetentionStrength,
                (settings, value) => settings.RetentionStrength = value);
            RegisterNumeric(
                "Unengaged RPM Strength",
                settings => settings.UnengagedRevolutionsStrength,
                (settings, value) => settings.UnengagedRevolutionsStrength = value);
            RegisterNumeric(
                "Engaged RPM Strength",
                settings => settings.EngagedRevolutionsStrength,
                (settings, value) => settings.EngagedRevolutionsStrength = value);
            RegisterNumeric(
                "Spring Strength",
                settings => settings.SpringStrength,
                (settings, value) => settings.SpringStrength = value);

            RegisterBoolean(
                "Haptics",
                settings => settings.IsEnabled,
                (settings, value) => settings.IsEnabled = value);
            RegisterBoolean(
                "Invert Orientation",
                settings => settings.IsInverted,
                (settings, value) => settings.IsInverted = value);
            RegisterBoolean(
                "Speed Plot",
                settings => settings.ShowSpeedPlot,
                (settings, value) => settings.ShowSpeedPlot = value);
            RegisterBoolean(
                "RPM Plot",
                settings => settings.ShowRpmPlot,
                (settings, value) => settings.ShowRpmPlot = value);
            RegisterBoolean(
                "Clutch Plot",
                settings => settings.ShowClutchPlot,
                (settings, value) => settings.ShowClutchPlot = value);
            RegisterBoolean(
                "Gear Plot",
                settings => settings.ShowGearPlot,
                (settings, value) => settings.ShowGearPlot = value);

            SimHub.Logging.Current.Info("BDH External Controls prototype started.");
        }

        public void DataUpdate(PluginManager pluginManager, ref GameData data)
        {
        }

        public void End(PluginManager pluginManager)
        {
            PluginManager = null;
        }

        private void RegisterSettingProperty<T>(
            string name,
            Func<DeviceSettings, T> read,
            T unavailableValue)
        {
            this.AttachDelegate(
                name: name,
                valueProvider: () =>
                {
                    DevicePlugin bdhPlugin = PluginManager?.GetPlugin<DevicePlugin>();
                    if (bdhPlugin == null || bdhPlugin.Settings == null)
                    {
                        return unavailableValue;
                    }

                    return read(bdhPlugin.Settings);
                });
        }

        private void RegisterNumeric(
            string name,
            Func<DeviceSettings, int> read,
            Action<DeviceSettings, int> write)
        {
            this.AddAction(
                actionName: "Set " + name,
                actionStart: (manager, argument) =>
                {
                    int value;
                    if (!int.TryParse(argument, NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
                    {
                        SimHub.Logging.Current.Error(
                            "BDH External Controls: Set " + name + " requires an integer from 0 to 1000.");
                        return;
                    }

                    Apply(manager, name, settings => write(settings, Clamp(value)));
                });

            this.AddAction(
                actionName: "Increase " + name,
                actionStart: (manager, argument) =>
                    Apply(manager, name, settings => write(settings, Clamp(read(settings) + AdjustmentStep))));

            this.AddAction(
                actionName: "Decrease " + name,
                actionStart: (manager, argument) =>
                    Apply(manager, name, settings => write(settings, Clamp(read(settings) - AdjustmentStep))));
        }

        private void RegisterBoolean(
            string name,
            Func<DeviceSettings, bool> read,
            Action<DeviceSettings, bool> write)
        {
            this.AddAction(
                actionName: "Enable " + name,
                actionStart: (manager, argument) => Apply(manager, name, settings => write(settings, true)));

            this.AddAction(
                actionName: "Disable " + name,
                actionStart: (manager, argument) => Apply(manager, name, settings => write(settings, false)));

            this.AddAction(
                actionName: "Toggle " + name,
                actionStart: (manager, argument) =>
                    Apply(manager, name, settings => write(settings, !read(settings))));
        }

        private static void Apply(
            PluginManager manager,
            string settingName,
            Action<DeviceSettings> update)
        {
            DevicePlugin bdhPlugin = manager.GetPlugin<DevicePlugin>();
            if (bdhPlugin == null || bdhPlugin.Settings == null || bdhPlugin.DeviceController == null)
            {
                SimHub.Logging.Current.Error(
                    "BDH External Controls: the BDH Active Shifter plugin is not available.");
                return;
            }

            update(bdhPlugin.Settings);

            if (!bdhPlugin.DeviceController.IsConnected)
            {
                SimHub.Logging.Current.Warn(
                    "BDH External Controls: " + settingName + " changed, but the shifter is not connected.");
                return;
            }

            if (!bdhPlugin.DeviceController.SendSettings())
            {
                SimHub.Logging.Current.Error(
                    "BDH External Controls: failed to send " + settingName + " to the shifter.");
            }
        }

        private static int Clamp(int value)
        {
            return Math.Max(MinimumSetting, Math.Min(MaximumSetting, value));
        }
    }
}
