using GameReaderCommon;
using SimHub.Plugins;
using SimHub.Plugins.UI;
using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using User.ActiveShifter;
using WoteverLocalization;

namespace User.BDHExternalControls
{
    [PluginName("BDH External Controls 0.5.5.5 (test)")]
    [PluginDescription("External SimHub actions for BDH Active Shifter settings.")]
    [PluginAuthor("Local prototype")]
    public sealed class BdhExternalControlsPlugin : IPlugin, IDataPlugin, IWPFSettingsV2
    {
        private const int MinimumSetting = 0;
        private const int MaximumSetting = 1000;
        private const int AdjustmentStep = 10;
        private const string TemporaryHapticsInput = "Temporary Disable Haptics";

        private readonly object _hapticsLock = new object();
        private bool _temporaryHapticsDisableHeld;
        private bool _hapticsRestorePending;
        private bool _savedHapticsEnabled;
        private PresetSettings _presets = new PresetSettings();

        public PluginManager PluginManager { get; set; }

        public ImageSource PictureIcon
        {
            get
            {
                var drawing = new GeometryDrawing(
                    Brushes.White,
                    null,
                    Geometry.Parse("M 2,10 L 5,10 L 5,14 L 2,14 Z M 7,7 L 10,7 L 10,17 L 7,17 Z M 12,4 L 15,4 L 15,20 L 12,20 Z M 17,7 L 20,7 L 20,17 L 17,17 Z M 22,10 L 24,10 L 24,14 L 22,14 Z"));
                drawing.Freeze();
                var image = new DrawingImage(drawing);
                image.Freeze();
                return image;
            }
        }

        public string LeftMenuTitle => "BDH External Controls";

        public Control GetWPFSettingsControl(PluginManager pluginManager)
        {
            var content = new StackPanel { Margin = new Thickness(24) };
            content.Children.Add(new TextBlock
            {
                Text = SLoc.GetValue("BDHExternalControls_Title", "Temporary haptics control"),
                FontSize = 20,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 12)
            });
            content.Children.Add(new TextBlock
            {
                Text = SLoc.GetValue(
                    "BDHExternalControls_Description",
                    "Assign an input that remains pressed while the clutch is held. Haptics are restored to their previous state when the input is released."),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 16)
            });
            content.Children.Add(new ControlsEditor
            {
                ActionName = nameof(BdhExternalControlsPlugin) + "." + TemporaryHapticsInput,
                FriendlyName = SLoc.GetValue("BDHExternalControls_Input", "Temporary Disable Haptics")
            });
            content.Children.Add(new TextBlock
            {
                Text = SLoc.GetValue(
                    "BDHExternalControls_InputHint",
                    "The control must provide pressed and released events. An analog pedal axis may need a button-style input or an axis-to-button binding."),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 16, 0, 0)
            });

            AddNumericSection(content, "Clutch Biting Point", "ClutchBitingPoint",
                presets => presets.ClutchBitingPoint, (presets, value) => presets.ClutchBitingPoint = value);
            AddNumericSection(content, "Grinding Strength", "GrindingStrength",
                presets => presets.GrindingStrength, (presets, value) => presets.GrindingStrength = value);
            AddNumericSection(content, "Retention Strength", "RetentionStrength",
                presets => presets.RetentionStrength, (presets, value) => presets.RetentionStrength = value);
            AddNumericSection(content, "Unengaged RPM Strength", "UnengagedRpmStrength",
                presets => presets.UnengagedRpmStrength, (presets, value) => presets.UnengagedRpmStrength = value);
            AddNumericSection(content, "Engaged RPM Strength", "EngagedRpmStrength",
                presets => presets.EngagedRpmStrength, (presets, value) => presets.EngagedRpmStrength = value);
            AddNumericSection(content, "Spring Strength", "SpringStrength",
                presets => presets.SpringStrength, (presets, value) => presets.SpringStrength = value);

            AddBooleanSection(content, "Haptics", "Haptics");
            AddBooleanSection(content, "Invert Orientation", "InvertOrientation");
            AddBooleanSection(content, "Speed Plot", "SpeedPlot");
            AddBooleanSection(content, "RPM Plot", "RpmPlot");
            AddBooleanSection(content, "Clutch Plot", "ClutchPlot");
            AddBooleanSection(content, "Gear Plot", "GearPlot");

            return new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Content = content
            };
        }

        public void Init(PluginManager pluginManager)
        {
            PluginManager = pluginManager;
            _presets = this.ReadCommonSettings("PresetSettings", () => new PresetSettings());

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
            this.AttachDelegate(
                name: "TemporaryHapticsDisableActive",
                valueProvider: () => _temporaryHapticsDisableHeld);

            RegisterNumeric(
                "Clutch Biting Point",
                settings => settings.ClutchBitingPoint,
                (settings, value) => settings.ClutchBitingPoint = value,
                presets => presets.ClutchBitingPoint);
            RegisterNumeric(
                "Grinding Strength",
                settings => settings.GrindingStrength,
                (settings, value) => settings.GrindingStrength = value,
                presets => presets.GrindingStrength);
            RegisterNumeric(
                "Retention Strength",
                settings => settings.RetentionStrength,
                (settings, value) => settings.RetentionStrength = value,
                presets => presets.RetentionStrength);
            RegisterNumeric(
                "Unengaged RPM Strength",
                settings => settings.UnengagedRevolutionsStrength,
                (settings, value) => settings.UnengagedRevolutionsStrength = value,
                presets => presets.UnengagedRpmStrength);
            RegisterNumeric(
                "Engaged RPM Strength",
                settings => settings.EngagedRevolutionsStrength,
                (settings, value) => settings.EngagedRevolutionsStrength = value,
                presets => presets.EngagedRpmStrength);
            RegisterNumeric(
                "Spring Strength",
                settings => settings.SpringStrength,
                (settings, value) => settings.SpringStrength = value,
                presets => presets.SpringStrength);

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

            this.AddInputMapping(
                inputName: TemporaryHapticsInput,
                inputPressed: (manager, inputName) => BeginTemporaryHapticsDisable(manager),
                inputReleased: (manager, inputName) => EndTemporaryHapticsDisable(manager));

            SimHub.Logging.Current.Info("BDH External Controls prototype started.");
        }

        public void DataUpdate(PluginManager pluginManager, ref GameData data)
        {
            lock (_hapticsLock)
            {
                DevicePlugin bdhPlugin = pluginManager.GetPlugin<DevicePlugin>();
                if (bdhPlugin == null || bdhPlugin.Settings == null)
                {
                    return;
                }

                if (_temporaryHapticsDisableHeld)
                {
                    if (bdhPlugin.Settings.IsEnabled)
                    {
                        bdhPlugin.Settings.IsEnabled = false;
                        SendSettings(bdhPlugin, "temporary haptics disable");
                    }
                }
                else if (_hapticsRestorePending)
                {
                    bdhPlugin.Settings.IsEnabled = _savedHapticsEnabled;
                    _hapticsRestorePending = false;
                    SendSettings(bdhPlugin, "restored haptics setting");
                }
            }
        }

        public void End(PluginManager pluginManager)
        {
            lock (_hapticsLock)
            {
                if (_temporaryHapticsDisableHeld || _hapticsRestorePending)
                {
                    DevicePlugin bdhPlugin = pluginManager.GetPlugin<DevicePlugin>();
                    if (bdhPlugin != null && bdhPlugin.Settings != null)
                    {
                        bdhPlugin.Settings.IsEnabled = _savedHapticsEnabled;
                        SendSettings(bdhPlugin, "restored haptics setting during shutdown");
                    }
                    else
                    {
                        SimHub.Logging.Current.Error(
                            "BDH External Controls: cannot restore the haptics setting because the BDH plugin is unavailable.");
                    }
                }

                _temporaryHapticsDisableHeld = false;
                _hapticsRestorePending = false;
            }

            this.SaveCommonSettings("PresetSettings", _presets);
            PluginManager = null;
        }

        private void AddNumericSection(
            Panel parent,
            string actionName,
            string localizationKey,
            Func<PresetSettings, int> readPreset,
            Action<PresetSettings, int> writePreset)
        {
            string title = SLoc.GetValue("BDHExternalControls_" + localizationKey, actionName);
            var panel = new StackPanel();
            var valueLabel = new TextBlock { Margin = new Thickness(0, 8, 0, 0) };
            string presetLabel = SLoc.GetValue("BDHExternalControls_TargetValue", "Target value for Set");
            var slider = new Slider
            {
                Minimum = MinimumSetting,
                Maximum = MaximumSetting,
                TickFrequency = 1,
                IsSnapToTickEnabled = true,
                Value = Clamp(readPreset(_presets)),
                Margin = new Thickness(0, 4, 0, 12)
            };
            valueLabel.Text = presetLabel + ": " + ((int)slider.Value).ToString(CultureInfo.InvariantCulture);
            slider.ValueChanged += (sender, args) =>
            {
                int value = (int)Math.Round(slider.Value);
                writePreset(_presets, value);
                valueLabel.Text = presetLabel + ": " + value.ToString(CultureInfo.InvariantCulture);
            };
            panel.Children.Add(valueLabel);
            panel.Children.Add(slider);
            AddEditor(panel, "Set " + actionName,
                string.Format(SLoc.GetValue("BDHExternalControls_Set", "Set {0}"), title));
            AddEditor(panel, "Increase " + actionName,
                string.Format(SLoc.GetValue("BDHExternalControls_Increase", "Increase {0}"), title));
            AddEditor(panel, "Decrease " + actionName,
                string.Format(SLoc.GetValue("BDHExternalControls_Decrease", "Decrease {0}"), title));
            AddSection(parent, title, panel);
        }

        private static void AddBooleanSection(Panel parent, string actionName, string localizationKey)
        {
            string title = SLoc.GetValue("BDHExternalControls_" + localizationKey, actionName);
            var panel = new StackPanel();
            AddEditor(panel, "Enable " + actionName,
                string.Format(SLoc.GetValue("BDHExternalControls_Enable", "Enable {0}"), title));
            AddEditor(panel, "Disable " + actionName,
                string.Format(SLoc.GetValue("BDHExternalControls_Disable", "Disable {0}"), title));
            AddEditor(panel, "Toggle " + actionName,
                string.Format(SLoc.GetValue("BDHExternalControls_Toggle", "Toggle {0}"), title));
            AddSection(parent, title, panel);
        }

        private static void AddSection(Panel parent, string title, Panel content)
        {
            parent.Children.Add(new Expander
            {
                Header = title,
                Content = content,
                Margin = new Thickness(0, 12, 0, 0)
            });
        }

        private static void AddEditor(Panel parent, string actionName, string friendlyName)
        {
            parent.Children.Add(new ControlsEditor
            {
                ActionName = nameof(BdhExternalControlsPlugin) + "." + actionName,
                FriendlyName = friendlyName
            });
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
            Action<DeviceSettings, int> write,
            Func<PresetSettings, int> readPreset)
        {
            this.AddAction(
                actionName: "Set " + name,
                actionStart: (manager, argument) =>
                {
                    int value;
                    if (!int.TryParse(argument, NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
                    {
                        value = readPreset(_presets);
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

        private void Apply(
            PluginManager manager,
            string settingName,
            Action<DeviceSettings> update)
        {
            lock (_hapticsLock)
            {
                DevicePlugin bdhPlugin = manager.GetPlugin<DevicePlugin>();
                if (bdhPlugin == null || bdhPlugin.Settings == null || bdhPlugin.DeviceController == null)
                {
                    SimHub.Logging.Current.Error(
                        "BDH External Controls: the BDH Active Shifter plugin is not available.");
                    return;
                }

                update(bdhPlugin.Settings);
                if (_temporaryHapticsDisableHeld)
                {
                    bdhPlugin.Settings.IsEnabled = false;
                }

                SendSettings(bdhPlugin, settingName);
            }
        }

        private void BeginTemporaryHapticsDisable(PluginManager manager)
        {
            lock (_hapticsLock)
            {
                if (_temporaryHapticsDisableHeld)
                {
                    return;
                }

                DevicePlugin bdhPlugin = manager.GetPlugin<DevicePlugin>();
                if (bdhPlugin == null || bdhPlugin.Settings == null || bdhPlugin.DeviceController == null)
                {
                    SimHub.Logging.Current.Error(
                        "BDH External Controls: cannot temporarily disable haptics because the BDH plugin is unavailable.");
                    return;
                }

                if (!_hapticsRestorePending)
                {
                    _savedHapticsEnabled = bdhPlugin.Settings.IsEnabled;
                }

                _hapticsRestorePending = false;
                _temporaryHapticsDisableHeld = true;
                bdhPlugin.Settings.IsEnabled = false;
                SendSettings(bdhPlugin, "temporary haptics disable");
            }
        }

        private void EndTemporaryHapticsDisable(PluginManager manager)
        {
            lock (_hapticsLock)
            {
                if (!_temporaryHapticsDisableHeld)
                {
                    return;
                }

                _temporaryHapticsDisableHeld = false;
                _hapticsRestorePending = true;

                DevicePlugin bdhPlugin = manager.GetPlugin<DevicePlugin>();
                if (bdhPlugin == null || bdhPlugin.Settings == null || bdhPlugin.DeviceController == null)
                {
                    SimHub.Logging.Current.Warn(
                        "BDH External Controls: haptics restoration will be retried when the BDH plugin is available.");
                    return;
                }

                bdhPlugin.Settings.IsEnabled = _savedHapticsEnabled;
                _hapticsRestorePending = false;
                SendSettings(bdhPlugin, "restored haptics setting");
            }
        }

        private static void SendSettings(DevicePlugin bdhPlugin, string settingName)
        {
            if (bdhPlugin.DeviceController == null)
            {
                SimHub.Logging.Current.Error(
                    "BDH External Controls: cannot send " + settingName + " because the BDH device controller is unavailable.");
                return;
            }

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

    public sealed class PresetSettings
    {
        public int ClutchBitingPoint { get; set; } = 500;
        public int GrindingStrength { get; set; } = 500;
        public int RetentionStrength { get; set; } = 500;
        public int UnengagedRpmStrength { get; set; } = 500;
        public int EngagedRpmStrength { get; set; } = 500;
        public int SpringStrength { get; set; } = 500;
    }
}
