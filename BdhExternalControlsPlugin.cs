using GameReaderCommon;
using SimHub.Plugins;
using SimHub.Plugins.OutputPlugins.Dash.GLCDTemplating;
using SimHub.Plugins.OutputPlugins.Dash.TemplatingCommon;
using SimHub.Plugins.OutputPlugins.Dash.WPFUI;
using SimHub.Plugins.Styles;
using SimHub.Plugins.UI;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Net;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using System.Windows.Data;
using User.ActiveShifter;
using WoteverLocalization;

namespace User.BDHExternalControls
{
    [PluginName("BDH Enhanced Controls 0.5.5.11")]
    [PluginDescription("Unofficial BDH H-Pattern Active Shifter enhanced integration into SimHub")]
    [PluginAuthor("Hugues <hugues+simhub@hiegel.fr>")]
    public sealed class BdhExternalControlsPlugin : IPlugin, IDataPlugin, IWPFSettingsV2
    {
        private const int MinimumSetting = 0;
        private const int MaximumSetting = 1000;
        private const int AdjustmentStep = 10;
        private const string TemporaryHapticsInput = "Temporary Disable Haptics";
        private const string ConditionDragFormat = "BDHExternalControls.ConditionRow";
        private const string PluginVersion = "0.5.5.11";
        private const string CompatibleVersionPattern = "0.5.x";
        private const string GitHubApiUrl = "https://api.github.com/repos/hugues/Unofficial-BDH-Controller";
        private const string GitHubRepoUrl = "https://github.com/hugues/Unofficial-BDH-Controller";
        private const string OfficialBdhPluginName = "BDH H-Pattern Active Shifter";
        private static readonly Brush ActiveConditionBackground =
            new SolidColorBrush(Color.FromArgb(110, 30, 144, 255));

        private readonly object _hapticsLock = new object();
        private bool _temporaryHapticsDisableHeld;
        private bool _hapticsRestorePending;
        private bool _savedHapticsEnabled;
        private bool _globalHapticsEnabled = true;
        private AutomaticSettings _automaticSettings = new AutomaticSettings();
        private NCalcEngineBase _formulaEngine;
        private bool _automaticSendPending;
        private DateTime _nextAutomaticSendAttempt;
        private bool _activeShifterAssemblyAvailable;

        static BdhExternalControlsPlugin()
        {
            ActiveConditionBackground.Freeze();
        }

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

        public string LeftMenuTitle => "BDH Enhanced Controls";

        private Panel CreateInformationsPanel(PluginManager pluginManager)
        {
            var panel = new StackPanel { Margin = new Thickness(24), MinWidth = 760 };

            // Titre
            var titleBlock = new TextBlock
            {
                Text = SLoc.GetValue("BDHExternalControls_InformationsTitle", "BDH Enhanced Controls - Information"),
                FontSize = 18,
                FontWeight = System.Windows.FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 20)
            };
            panel.Children.Add(titleBlock);

            // Version locale du plugin
            var localVersionSection = new StackPanel { Margin = new Thickness(0, 0, 0, 20) };
            var localVersionLabel = new TextBlock
            {
                Text = SLoc.GetValue("BDHExternalControls_LocalVersion", "Local Plugin Version:"),
                FontWeight = System.Windows.FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 5)
            };
            var localVersionValue = new TextBlock
            {
                Text = PluginVersion,
                Foreground = new SolidColorBrush(Colors.Green),
                FontSize = 14
            };
            localVersionSection.Children.Add(localVersionLabel);
            localVersionSection.Children.Add(localVersionValue);
            panel.Children.Add(localVersionSection);

            // Dernière version sur GitHub
            var latestVersionSection = new StackPanel { Margin = new Thickness(0, 0, 0, 20) };
            var latestVersionLabel = new TextBlock
            {
                Text = SLoc.GetValue("BDHExternalControls_LatestVersion", "Latest Available Version:"),
                FontWeight = System.Windows.FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 5)
            };
            var latestVersionValue = new TextBlock
            {
                Text = SLoc.GetValue("BDHExternalControls_Loading", "Loading..."),
                Foreground = new SolidColorBrush(Colors.Orange),
                FontSize = 14
            };
            latestVersionSection.Children.Add(latestVersionLabel);
            latestVersionSection.Children.Add(latestVersionValue);
            var downloadButton = new Button
            {
                Content = SLoc.GetValue("BDHExternalControls_DownloadUpdate", "Download update installer"),
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 10, 0, 0),
                Visibility = Visibility.Collapsed
            };
            latestVersionSection.Children.Add(downloadButton);
            panel.Children.Add(latestVersionSection);

            // Plugin officiel BDH
            var officialPluginSection = new StackPanel { Margin = new Thickness(0, 0, 0, 20) };
            var officialPluginLabel = new TextBlock
            {
                Text = SLoc.GetValue("BDHExternalControls_OfficialPlugin", "Official BDH Plugin:"),
                FontWeight = System.Windows.FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 5)
            };
            var officialPluginValue = new TextBlock
            {
                Text = SLoc.GetValue("BDHExternalControls_Checking", "Checking..."),
                FontSize = 14
            };
            officialPluginSection.Children.Add(officialPluginLabel);
            officialPluginSection.Children.Add(officialPluginValue);
            panel.Children.Add(officialPluginSection);

            // Compatibilité de version
            var compatibilitySection = new StackPanel { Margin = new Thickness(0, 0, 0, 20) };
            var compatibilityLabel = new TextBlock
            {
                Text = SLoc.GetValue("BDHExternalControls_CompatibleVersions", "Compatible Versions:"),
                FontWeight = System.Windows.FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 5)
            };
            var compatibilityValue = new TextBlock
            {
                Text = CompatibleVersionPattern,
                FontSize = 14
            };
            compatibilitySection.Children.Add(compatibilityLabel);
            compatibilitySection.Children.Add(compatibilityValue);
            panel.Children.Add(compatibilitySection);

            // Lien GitHub
            var linkSection = new StackPanel { Margin = new Thickness(0, 20, 0, 0) };
            var linkLabel = new TextBlock
            {
                Text = SLoc.GetValue("BDHExternalControls_Repository", "Repository:"),
                FontWeight = System.Windows.FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 5)
            };
            var linkText = new TextBlock
            {
                Text = GitHubRepoUrl,
                Foreground = new SolidColorBrush(Colors.Blue),
                TextDecorations = TextDecorations.Underline,
                Cursor = Cursors.Hand,
                FontSize = 12
            };
            linkText.MouseLeftButtonDown += (s, e) =>
            {
                try
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = GitHubRepoUrl,
                        UseShellExecute = true
                    });
                }
                catch { }
            };
            linkSection.Children.Add(linkLabel);
            linkSection.Children.Add(linkText);
            panel.Children.Add(linkSection);

            // Charger les informations GitHub de manière asynchrone
            Task.Run(() => LoadGitHubInformations(latestVersionValue, downloadButton, officialPluginValue, pluginManager));

            return panel;
        }

        private async Task LoadGitHubInformations(TextBlock latestVersionBlock, Button downloadButton, TextBlock officialPluginBlock, PluginManager pluginManager)
        {
            try
            {
                // Récupérer la dernière version depuis GitHub
                try
                {
                    var latestReleaseUrl = $"{GitHubApiUrl}/releases/latest";
                    using (WebClient client = new WebClient())
                    {
                        client.Headers.Add("User-Agent", "BDH-Enhanced-Controls");
                        var json = await Task.Run(() => client.DownloadString(latestReleaseUrl));

                        var release = ReleaseInfo.Parse(json);
                        Version latestVersion;
                        Version localVersion;
                        if (release == null || !ReleaseInfo.TryParseVersion(release.TagName, out latestVersion) ||
                            !ReleaseInfo.TryParseVersion(PluginVersion, out localVersion))
                            throw new FormatException("Invalid release version.");

                        var installerUrl = release.NewerInstallerUrl(PluginVersion);
                        Application.Current?.Dispatcher.Invoke(() =>
                        {
                            latestVersionBlock.Text = release.TagName.TrimStart('v', 'V');
                            latestVersionBlock.Foreground = new SolidColorBrush(
                                latestVersion.Major == 0 && latestVersion.Minor == 5 ? Colors.Green : Colors.Red);
                            if (latestVersion > localVersion && installerUrl != null)
                            {
                                downloadButton.Click += (s, e) =>
                                {
                                    try
                                    {
                                        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                                        {
                                            FileName = installerUrl,
                                            UseShellExecute = true
                                        });
                                    }
                                    catch (Exception ex)
                                    {
                                        SimHub.Logging.Current.Error($"BDH Enhanced Controls: Unable to open installer download: {ex.Message}");
                                        MessageBox.Show(SLoc.GetValue("BDHExternalControls_DownloadError",
                                            "Unable to open the installer download."), "BDH Enhanced Controls");
                                    }
                                };
                                downloadButton.Visibility = Visibility.Visible;
                            }
                            else if (latestVersion > localVersion)
                            {
                                latestVersionBlock.Text += " - " + SLoc.GetValue("BDHExternalControls_InstallerUnavailable",
                                    "Installer unavailable for this release");
                            }
                        });
                    }
                }
                catch (Exception ex)
                {
                    SimHub.Logging.Current.Warn($"BDH Enhanced Controls: Unable to fetch latest release: {ex.Message}");
                    Application.Current?.Dispatcher.Invoke(() =>
                    {
                        latestVersionBlock.Text = SLoc.GetValue("BDHExternalControls_FetchError", "Unable to fetch");
                        latestVersionBlock.Foreground = new SolidColorBrush(Colors.Orange);
                    });
                }

                // Vérifier la présence du plugin officiel BDH
                try
                {
                    DevicePlugin bdhPlugin = pluginManager?.GetPlugin<DevicePlugin>();
                    if (bdhPlugin != null)
                    {
                        var officialVersion = bdhPlugin.GetType()?.Assembly?.GetName()?.Version?.ToString() ?? "Unknown";
                        var status = $"Installed - Version: {officialVersion}";
                        var statusColor = Colors.Green;

                        Application.Current?.Dispatcher.Invoke(() =>
                        {
                            officialPluginBlock.Text = status;
                            officialPluginBlock.Foreground = new SolidColorBrush(statusColor);
                        });
                    }
                    else
                    {
                        Application.Current?.Dispatcher.Invoke(() =>
                        {
                            officialPluginBlock.Text = "Not installed";
                            officialPluginBlock.Foreground = new SolidColorBrush(Colors.Red);
                        });
                    }
                }
                catch
                {
                    Application.Current?.Dispatcher.Invoke(() =>
                    {
                        officialPluginBlock.Text = "Unable to verify";
                        officialPluginBlock.Foreground = new SolidColorBrush(Colors.Orange);
                    });
                }
            }
            catch
            {
                Application.Current?.Dispatcher.Invoke(() =>
                {
                    latestVersionBlock.Text = "Unable to fetch";
                    latestVersionBlock.Foreground = new SolidColorBrush(Colors.Orange);
                });
            }
        }

        public Control GetWPFSettingsControl(PluginManager pluginManager)
        {
            if (!_activeShifterAssemblyAvailable)
            {
                return new ContentControl
                {
                    Content = new TextBlock
                    {
                        Margin = new Thickness(24),
                        TextWrapping = TextWrapping.Wrap,
                        Text = SLoc.GetValue(
                            "BDHExternalControls_ActiveShifterMissing",
                            "The official BDH Active Shifter plugin could not be loaded. Install it and restart SimHub. See the SimHub log for details.")
                    }
                };
            }

            return CreateSettingsControl(pluginManager);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private Control CreateSettingsControl(PluginManager pluginManager)
        {
            var content = new StackPanel { Margin = new Thickness(24), MinWidth = 760 };
            var refreshValues = new List<Action<DeviceSettings>>();
            var temporaryHapticsBindings = new StackPanel();
            temporaryHapticsBindings.Children.Add(new TextBlock
            {
                Text = SLoc.GetValue(
                    "BDHExternalControls_Description",
                    "Assign an input that remains pressed while the clutch is held. Haptics are restored to their previous state when the input is released."),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 16)
            });
            temporaryHapticsBindings.Children.Add(new ControlsEditor
            {
                ActionName = nameof(BdhExternalControlsPlugin) + "." + TemporaryHapticsInput,
                FriendlyName = SLoc.GetValue("BDHExternalControls_Input", "Temporary Disable Haptics")
            });
            temporaryHapticsBindings.Children.Add(new TextBlock
            {
                Text = SLoc.GetValue(
                    "BDHExternalControls_InputHint",
                    "The control must provide pressed and released events. An analog pedal axis may need a button-style input or an axis-to-button binding."),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 16, 0, 0)
            });
            AddNumericSection(content, refreshValues, "Clutch Biting Point", "ClutchBitingPoint", settings => settings.ClutchBitingPoint);
            AddNumericSection(content, refreshValues, "Grinding Strength", "GrindingStrength", settings => settings.GrindingStrength);
            AddNumericSection(content, refreshValues, "Retention Strength", "RetentionStrength", settings => settings.RetentionStrength);
            AddNumericSection(content, refreshValues, "Unengaged RPM Strength", "UnengagedRpmStrength", settings => settings.UnengagedRevolutionsStrength);
            AddNumericSection(content, refreshValues, "Engaged RPM Strength", "EngagedRpmStrength", settings => settings.EngagedRevolutionsStrength);
            AddNumericSection(content, refreshValues, "Spring Strength", "SpringStrength", settings => settings.SpringStrength);

            AddHapticsSection(content, refreshValues, temporaryHapticsBindings);
            var properties = CreatePropertiesPanel(pluginManager, refreshValues);

            var tabs = new SHTabControl();
            tabs.Items.Add(new SHTabItem
            {
                Header = SLoc.GetValue("BDHExternalControls_InformationsTab", "Informations"),
                Content = new ScrollViewer
                {
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                    Content = CreateInformationsPanel(pluginManager)
                }
            });
            tabs.Items.Add(new SHTabItem
            {
                Header = SLoc.GetValue("BDHExternalControls_SettingsTab", "Settings"),
                Content = new ScrollViewer
                {
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                    Content = content
                }
            });
            tabs.Items.Add(new SHTabItem
            {
                Header = SLoc.GetValue("BDHExternalControls_PropertiesTab", "Properties"),
                Content = new ScrollViewer
                {
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                    Content = properties
                }
            });

            var refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            EventHandler refresh = (sender, args) =>
            {
                lock (_hapticsLock)
                {
                    DeviceSettings settings = pluginManager?.GetPlugin<DevicePlugin>()?.Settings;
                    foreach (Action<DeviceSettings> update in refreshValues)
                    {
                        update(settings);
                    }
                }
            };
            refreshTimer.Tick += refresh;
            tabs.Loaded += (sender, args) =>
            {
                refresh(sender, args);
                refreshTimer.Start();
            };
            tabs.Unloaded += (sender, args) => refreshTimer.Stop();
            return tabs;
        }

        private Panel CreatePropertiesPanel(PluginManager pluginManager, List<Action<DeviceSettings>> refreshValues)
        {
            var columns = new Grid { Margin = new Thickness(24), MinWidth = 760 };
            columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var official = new StackPanel { Margin = new Thickness(0, 0, 12, 0) };
            var companion = new StackPanel { Margin = new Thickness(12, 0, 0, 0) };
            official.Children.Add(CreateSectionHeading(
                SLoc.GetValue("BDHExternalControls_OfficialProperties", "Official BDH settings")));
            companion.Children.Add(CreateSectionHeading(
                SLoc.GetValue("BDHExternalControls_PluginProperties", "Plugin properties")));
            Grid.SetColumn(companion, 1);
            columns.Children.Add(official);
            columns.Children.Add(companion);

            AddPropertyRow(official, "IsEnabled", settings => settings.IsEnabled, refreshValues);
            AddPropertyRow(official, "ClutchBitingPoint", settings => settings.ClutchBitingPoint, refreshValues);
            AddPropertyRow(official, "ClutchBitingPointFraction", settings => settings.ClutchBitingPointFraction, refreshValues);
            AddPropertyRow(official, "GrindingStrength", settings => settings.GrindingStrength, refreshValues);
            AddPropertyRow(official, "GrindingStrengthFraction", settings => settings.GrindingStrengthFraction, refreshValues);
            AddPropertyRow(official, "RetentionStrength", settings => settings.RetentionStrength, refreshValues);
            AddPropertyRow(official, "RetentionStrengthFraction", settings => settings.RetentionStrengthFraction, refreshValues);
            AddPropertyRow(official, "UnengagedRevolutionsStrength", settings => settings.UnengagedRevolutionsStrength, refreshValues);
            AddPropertyRow(official, "UnengagedRevolutionsStrengthFraction", settings => settings.UnengagedRevolutionsStrengthFraction, refreshValues);
            AddPropertyRow(official, "EngagedRevolutionsStrength", settings => settings.EngagedRevolutionsStrength, refreshValues);
            AddPropertyRow(official, "EngagedRevolutionsStrengthFraction", settings => settings.EngagedRevolutionsStrengthFraction, refreshValues);
            AddPropertyRow(official, "SpringStrength", settings => settings.SpringStrength, refreshValues);
            AddPropertyRow(official, "SpringStrengthFraction", settings => settings.SpringStrengthFraction, refreshValues);
            AddPropertyRow(official, "UpgradeRequestHost", settings => settings.UpgradeRequestHost, refreshValues);
            AddPropertyRow(official, "UpgradeRequestDevice", settings => settings.UpgradeRequestDevice, refreshValues);

            var rows = new Dictionary<string, TextBlock>();
            var unavailable = new TextBlock
            {
                Text = SLoc.GetValue("BDHExternalControls_Unavailable", "Unavailable"),
                TextWrapping = TextWrapping.Wrap
            };
            companion.Children.Add(unavailable);
            refreshValues.Add(settings =>
            {
                if (pluginManager == null)
                {
                    unavailable.Visibility = Visibility.Visible;
                    return;
                }

                string prefix = nameof(BdhExternalControlsPlugin) + ".";
                var names = pluginManager.GetAllPropertiesNames()
                    .FindAll(propertyName => propertyName.StartsWith(prefix, StringComparison.Ordinal));
                names.Sort(StringComparer.Ordinal);
                bool changed = names.Count != rows.Count;
                if (!changed)
                {
                    foreach (string propertyName in names)
                    {
                        if (!rows.ContainsKey(propertyName))
                        {
                            changed = true;
                            break;
                        }
                    }
                }
                if (changed)
                {
                    companion.Children.Clear();
                    companion.Children.Add(CreateSectionHeading(
                        SLoc.GetValue("BDHExternalControls_PluginProperties", "Plugin properties")));
                    companion.Children.Add(unavailable);
                    rows.Clear();
                    foreach (string propertyName in names)
                    {
                        rows.Add(propertyName, CreatePropertyRow(companion, propertyName));
                    }
                }

                unavailable.Visibility = names.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
                foreach (string propertyName in names)
                {
                    object value = pluginManager.GetPropertyValue(propertyName);
                    rows[propertyName].Text = value == null
                        ? SLoc.GetValue("BDHExternalControls_Unavailable", "Unavailable")
                        : Convert.ToString(value, CultureInfo.CurrentCulture);
                }
            });
            return columns;
        }

        private static void AddPropertyRow(
            Panel parent, string name, Func<DeviceSettings, object> read, List<Action<DeviceSettings>> refreshValues)
        {
            TextBlock value = CreatePropertyRow(parent, name);
            refreshValues.Add(settings => value.Text = settings == null
                ? SLoc.GetValue("BDHExternalControls_Unavailable", "Unavailable")
                : Convert.ToString(read(settings), CultureInfo.CurrentCulture));
        }

        private static TextBlock CreatePropertyRow(Panel parent, string name)
        {
            var row = new Grid { Margin = new Thickness(0, 0, 0, 4) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
            row.Children.Add(new TextBlock { Text = name, TextWrapping = TextWrapping.Wrap });
            var value = new TextBlock { TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Right };
            Grid.SetColumn(value, 1);
            row.Children.Add(value);
            parent.Children.Add(row);
            return value;
        }

        public void Init(PluginManager pluginManager)
        {
            PluginManager = pluginManager;
            try
            {
                _activeShifterAssemblyAvailable =
                    Type.GetType("User.ActiveShifter.DevicePlugin, User.ActiveShifter", false) != null;
            }
            catch (Exception ex) when (ex is FileNotFoundException || ex is FileLoadException ||
                                       ex is BadImageFormatException || ex is TypeLoadException)
            {
                SimHub.Logging.Current.Error(
                    "BDH Enhanced Controls: unable to load the official BDH Active Shifter plugin: " + ex.Message);
                _activeShifterAssemblyAvailable = false;
            }

            if (!_activeShifterAssemblyAvailable)
            {
                SimHub.Logging.Current.Warn(
                    "BDH Enhanced Controls: the official BDH Active Shifter plugin is unavailable. Install it and restart SimHub.");
                this.AttachDelegate(name: "BdhPluginAvailable", valueProvider: () => false);
                return;
            }

            InitActiveShifter(pluginManager);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void InitActiveShifter(PluginManager pluginManager)
        {
            _automaticSettings = this.ReadCommonSettings("AutomaticSettings", () => new AutomaticSettings());
            _automaticSettings.EnsureDefaults();
            _formulaEngine = new NCalcEngineBase { UseCache = false };

            RegisterSettingProperty("BdhPluginAvailable", _ => true, false);
            RegisterSettingProperty("ShifterConnected", _ =>
            {
                DevicePlugin bdhPlugin = pluginManager.GetPlugin<DevicePlugin>();
                return bdhPlugin != null &&
                    bdhPlugin.DeviceController != null &&
                    bdhPlugin.DeviceController.IsConnected;
            }, false);
            RegisterSettingProperty("HapticsEnabled", settings => settings.IsEnabled, false);
            RegisterSettingProperty("ClutchBitingPoint", settings => settings.ClutchBitingPoint, -1);
            RegisterSettingProperty("GrindingStrength", settings => settings.GrindingStrength, -1);
            RegisterSettingProperty("RetentionStrength", settings => settings.RetentionStrength, -1);
            RegisterSettingProperty("UnengagedRevolutionsStrength", settings => settings.UnengagedRevolutionsStrength, -1);
            RegisterSettingProperty("EngagedRevolutionsStrength", settings => settings.EngagedRevolutionsStrength, -1);
            RegisterSettingProperty("SpringStrength", settings => settings.SpringStrength, -1);
            this.AttachDelegate(
                name: "TemporaryHapticsDisableActive",
                valueProvider: () => _temporaryHapticsDisableHeld);
            this.AttachDelegate(
                name: "GlobalHapticsEnable",
                valueProvider: () => _globalHapticsEnabled);

            RegisterDefaultsProperty("ClutchBitingPoint", () => _automaticSettings.Values["Clutch Biting Point"].DefaultValue, -1);
            RegisterDefaultsProperty("GrindingStrength", () => _automaticSettings.Values["Grinding Strength"].DefaultValue, -1);
            RegisterDefaultsProperty("RetentionStrength", () => _automaticSettings.Values["Retention Strength"].DefaultValue, -1);
            RegisterDefaultsProperty("UnengagedRevolutionsStrength", () => _automaticSettings.Values["Unengaged RPM Strength"].DefaultValue, -1);
            RegisterDefaultsProperty("EngagedRevolutionsStrength", () => _automaticSettings.Values["Engaged RPM Strength"].DefaultValue, -1);
            RegisterDefaultsProperty("SpringStrength", () => _automaticSettings.Values["Spring Strength"].DefaultValue, -1);
            RegisterDefaultsProperty("Haptics", () => _automaticSettings.Values["Haptics"].DefaultBoolean, false);
            RegisterDefaultsProperty("GlobalHapticsEnable", () => _automaticSettings.Values["Global Haptics Enable"].DefaultBoolean, false);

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

            RegisterGlobalBoolean(
                "Global Haptics Enable",
                () => _globalHapticsEnabled,
                value => _globalHapticsEnabled = value);

            RegisterToggleActions("Clutch Biting Point");
            RegisterToggleActions("Grinding Strength");
            RegisterToggleActions("Retention Strength");
            RegisterToggleActions("Unengaged RPM Strength");
            RegisterToggleActions("Engaged RPM Strength");
            RegisterToggleActions("Spring Strength");
            RegisterToggleActions("Haptics");
            RegisterToggleActions("Global Haptics Enable");

            this.AddInputMapping(
                inputName: TemporaryHapticsInput,
                inputPressed: (manager, inputName) => BeginTemporaryHapticsDisable(manager),
                inputReleased: (manager, inputName) => EndTemporaryHapticsDisable(manager));

            SimHub.Logging.Current.Info("BDH Enhanced Controls prototype started.");
        }

        public void DataUpdate(PluginManager pluginManager, ref GameData data)
        {
            if (_activeShifterAssemblyAvailable)
            {
                UpdateActiveShifter(pluginManager);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void UpdateActiveShifter(PluginManager pluginManager)
        {
            lock (_hapticsLock)
            {
                DevicePlugin bdhPlugin = pluginManager.GetPlugin<DevicePlugin>();
                if (bdhPlugin == null || bdhPlugin.Settings == null)
                {
                    foreach (ConditionalValue setting in _automaticSettings.Values.Values)
                    {
                        if (setting != null)
                        {
                            setting.ActiveCondition = null;
                        }
                    }
                    return;
                }

                bool changed = UpdateAutomaticSettings(bdhPlugin.Settings);
                if (_temporaryHapticsDisableHeld)
                {
                    if (bdhPlugin.Settings.IsEnabled)
                    {
                        bdhPlugin.Settings.IsEnabled = false;
                        changed = true;
                    }
                }
                else if (_hapticsRestorePending)
                {
                    bool effectiveHaptics = _savedHapticsEnabled && _globalHapticsEnabled;
                    if (bdhPlugin.Settings.IsEnabled != effectiveHaptics)
                    {
                        bdhPlugin.Settings.IsEnabled = effectiveHaptics;
                        changed = true;
                    }
                    _hapticsRestorePending = false;
                }

                _automaticSendPending |= changed;
                if (_automaticSendPending && DateTime.UtcNow >= _nextAutomaticSendAttempt)
                {
                    if (SendSettings(bdhPlugin, "automatic settings"))
                    {
                        _automaticSendPending = false;
                    }
                    else
                    {
                        _nextAutomaticSendAttempt = DateTime.UtcNow.AddSeconds(1);
                    }
                }
            }
        }

        public void End(PluginManager pluginManager)
        {
            if (_activeShifterAssemblyAvailable)
            {
                EndActiveShifter(pluginManager);
            }

            PluginManager = null;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void EndActiveShifter(PluginManager pluginManager)
        {
            lock (_hapticsLock)
            {
                if (_temporaryHapticsDisableHeld || _hapticsRestorePending)
                {
                    DevicePlugin bdhPlugin = pluginManager.GetPlugin<DevicePlugin>();
                    if (bdhPlugin != null && bdhPlugin.Settings != null)
                    {
                        RefreshAutomaticHaptics();
                        bool effectiveHaptics = _savedHapticsEnabled && _globalHapticsEnabled;
                        bdhPlugin.Settings.IsEnabled = effectiveHaptics;
                        SendSettings(bdhPlugin, "restored haptics setting during shutdown");
                    }
                    else
                    {
                        SimHub.Logging.Current.Error(
                            "BDH Enhanced Controls: cannot restore the haptics setting because the BDH plugin is unavailable.");
                    }
                }

                _temporaryHapticsDisableHeld = false;
                _hapticsRestorePending = false;
            }

            this.SaveCommonSettings("AutomaticSettings", _automaticSettings);
        }

        private void AddNumericSection(
            Panel parent,
            List<Action<DeviceSettings>> refreshValues,
            string actionName,
            string localizationKey,
            Func<DeviceSettings, int> readCurrent)
        {
            string title = SLoc.GetValue("BDHExternalControls_" + localizationKey, actionName);
            var bindingPanel = new StackPanel();
            AddEditor(bindingPanel, "Increase " + actionName,
                string.Format(SLoc.GetValue("BDHExternalControls_Increase", "Increase {0}"), title));
            AddEditor(bindingPanel, "Decrease " + actionName,
                string.Format(SLoc.GetValue("BDHExternalControls_Decrease", "Decrease {0}"), title));
            AddAutoUpdateBindings(bindingPanel, actionName);
            AddAutomaticEditor(parent, actionName, title, false, settings => readCurrent(settings), true, refreshValues, bindingPanel);
        }

        private void AddBooleanGlobalSection(Panel parent, string displayName, string settingKey)
        {
            string title = SLoc.GetValue("BDHExternalControls_" + settingKey, displayName);
            var panel = new StackPanel();
            var checkBox = new CheckBox
            {
                Content = title,
                IsChecked = _globalHapticsEnabled,
                Margin = new Thickness(0, 8, 0, 8)
            };
            checkBox.Checked += (sender, args) => _globalHapticsEnabled = true;
            checkBox.Unchecked += (sender, args) => _globalHapticsEnabled = false;
            panel.Children.Add(checkBox);
            AddSection(parent, title, panel);
        }

        private void AddHapticsSection(Panel parent, List<Action<DeviceSettings>> refreshValues, Panel temporaryHapticsBindings)
        {
            string globalTitle = SLoc.GetValue("BDHExternalControls_GlobalHapticsLabel", "Global Haptics Enable");
            string hapticsTitle = SLoc.GetValue("BDHExternalControls_HapticsLabel", "Haptics");
            var globalBindings = new StackPanel();
            var hapticsBindings = new StackPanel();

            AddEditor(globalBindings, "Enable Global Haptics Enable",
                SLoc.GetValue("BDHExternalControls_EnableGlobalHaptics", "Enable global haptics"));
            AddEditor(globalBindings, "Disable Global Haptics Enable",
                SLoc.GetValue("BDHExternalControls_DisableGlobalHaptics", "Disable global haptics"));
            AddEditor(globalBindings, "Toggle Global Haptics Enable",
                SLoc.GetValue("BDHExternalControls_ToggleGlobalHaptics", "Toggle global haptics"));
            
            AddEditor(hapticsBindings, "Enable Haptics",
                SLoc.GetValue("BDHExternalControls_EnableHaptics", "Enable haptics"));
            AddEditor(hapticsBindings, "Disable Haptics",
                SLoc.GetValue("BDHExternalControls_DisableHaptics", "Disable haptics"));
            AddEditor(hapticsBindings, "Toggle Haptics",
                SLoc.GetValue("BDHExternalControls_ToggleHaptics", "Toggle haptics"));
            
            AddAutoUpdateBindings(globalBindings, "Global Haptics Enable");
            AddAutoUpdateBindings(hapticsBindings, "Haptics");
            AddSection(hapticsBindings,
                SLoc.GetValue("BDHExternalControls_Title", "Temporary haptics control"),
                temporaryHapticsBindings);
            AddAutomaticEditor(parent, "Global Haptics Enable", globalTitle,
                true, settings => _globalHapticsEnabled, false, refreshValues, globalBindings);
            AddAutomaticEditor(parent, "Haptics", hapticsTitle,
                true, settings => settings.IsEnabled, true, refreshValues, hapticsBindings);
        }

        private static void AddAutoUpdateBindings(Panel parent, string name)
        {
            AddEditor(parent, "Toggle Auto-Update " + name,
                SLoc.GetValue("BDHExternalControls_ToggleAutoUpdate", "Toggle auto-update"));
            AddEditor(parent, "Enable Auto-Update " + name,
                SLoc.GetValue("BDHExternalControls_EnableAutoUpdate", "Enable auto-update"));
            AddEditor(parent, "Disable Auto-Update " + name,
                SLoc.GetValue("BDHExternalControls_DisableAutoUpdate", "Disable auto-update"));
        }

        private FrameworkElement CreateToggleSwitch(
            Func<bool> readState,
            Action onToggle,
            out Action<bool> refreshState)
        {
            bool isChecked = readState();
            var container = new Border
            {
                Width = 54,
                Height = 28,
                Background = new SolidColorBrush(isChecked ? Color.FromArgb(255, 76, 175, 80) : Color.FromArgb(255, 189, 189, 189)),
                Cursor = Cursors.Hand,
                CornerRadius = new CornerRadius(14)
            };

            var canvas = new Canvas { ClipToBounds = true };
            container.Child = canvas;

            var toggle = new System.Windows.Shapes.Ellipse
            {
                Width = 24,
                Height = 24,
                Fill = new SolidColorBrush(Colors.White)
            };
            
            Canvas.SetLeft(toggle, isChecked ? 28 : 2);
            Canvas.SetTop(toggle, 2);
            canvas.Children.Add(toggle);

            bool currentState = isChecked;

            refreshState = state =>
            {
                if (currentState == state)
                {
                    return;
                }

                currentState = state;
                double previousPosition = Canvas.GetLeft(toggle);
                var background = (SolidColorBrush)container.Background;
                Color previousColor = background.Color;
                toggle.BeginAnimation(Canvas.LeftProperty, null);
                background.BeginAnimation(SolidColorBrush.ColorProperty, null);
                Canvas.SetLeft(toggle, currentState ? 28 : 2);
                var newBg = currentState ? Color.FromArgb(255, 76, 175, 80) : Color.FromArgb(255, 189, 189, 189);
                background.Color = newBg;

                var marginAnimation = new DoubleAnimation
                {
                    From = previousPosition,
                    To = currentState ? 28 : 2,
                    Duration = TimeSpan.FromMilliseconds(300),
                    FillBehavior = FillBehavior.Stop,
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }
                };
                var bgAnimation = new ColorAnimation
                {
                    From = previousColor,
                    To = newBg,
                    Duration = TimeSpan.FromMilliseconds(300),
                    FillBehavior = FillBehavior.Stop,
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }
                };
                toggle.BeginAnimation(Canvas.LeftProperty, marginAnimation);
                background.BeginAnimation(SolidColorBrush.ColorProperty, bgAnimation);
            };

            Action<bool> updateVisual = refreshState;
            container.MouseLeftButtonDown += (sender, args) =>
            {
                onToggle();
                updateVisual(readState());
            };

            return container;
        }

        private static ControlTemplate CreateRoundToggleTemplate()
        {
            var border = new FrameworkElementFactory(typeof(Border));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(14));
            border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            var content = new FrameworkElementFactory(typeof(ContentPresenter));
            content.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            content.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            border.AppendChild(content);
            return new ControlTemplate(typeof(System.Windows.Controls.Primitives.ToggleButton))
            {
                VisualTree = border
            };
        }

        private void AddAutomaticEditor(
            Panel parent,
            string name,
            string title,
            bool isBoolean,
            Func<DeviceSettings, object> readCurrent,
            bool requiresDevice,
            List<Action<DeviceSettings>> refreshValues,
            Panel bindings)
        {
            ConditionalValue setting = _automaticSettings.Values[name];

            var layout = new Grid();
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var heading = CreateSectionHeading(title);
            var header = new Grid();
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(140) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(66) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });
            var expand = new System.Windows.Controls.Primitives.ToggleButton
            {
                Content = "\u25bc",
                Width = 28,
                Height = 28,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Background = new SolidColorBrush(Color.FromRgb(85, 85, 85)),
                Foreground = Brushes.White,
                FontSize = 12,
                Template = CreateRoundToggleTemplate(),
                ToolTip = SLoc.GetValue("BDHExternalControls_ExpandBlock", "Expand or collapse")
            };
            System.Windows.Automation.AutomationProperties.SetName(expand, title + " - " +
                SLoc.GetValue("BDHExternalControls_ExpandBlock", "Expand or collapse"));
            expand.Checked += (sender, args) => expand.Content = "\u25b2";
            expand.Unchecked += (sender, args) => expand.Content = "\u25bc";
            Grid.SetColumn(expand, 4);
            header.Children.Add(expand);
            heading.Margin = new Thickness(0, 0, 12, 0);
            heading.VerticalAlignment = VerticalAlignment.Center;
            header.Children.Add(heading);
            layout.Children.Add(header);

            var details = new Grid { Margin = new Thickness(0, 12, 0, 0) };
            details.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
            details.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3, GridUnitType.Star) });
            details.SetBinding(UIElement.VisibilityProperty, new Binding("IsChecked")
            {
                Source = expand,
                Converter = new BooleanToVisibilityConverter()
            });
            Grid.SetRow(details, 1);
            layout.Children.Add(details);
            var automaticDetails = new StackPanel();
            Grid.SetColumn(automaticDetails, 1);
            details.Children.Add(automaticDetails);
            var bindingSection = new StackPanel { Margin = new Thickness(0, 0, 16, 0) };
            bindingSection.Children.Add(CreateSectionHeading(
                SLoc.GetValue("BDHExternalControls_BindingsTab", "Bindings")));
            bindingSection.Children.Add(bindings);
            details.Children.Add(bindingSection);

            var defaultSection = new StackPanel();
            automaticDetails.Children.Add(defaultSection);
            
            var autoUpdatePanel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
            var toggleSwitch = CreateToggleSwitch(
                readState: () =>
                {
                    lock (_hapticsLock)
                    {
                        return setting.AutoUpdateEnabled;
                    }
                },
                onToggle: () =>
                {
                    lock (_hapticsLock)
                    {
                        bool isEnabled = !setting.AutoUpdateEnabled;
                        setting.AutoUpdateEnabled = isEnabled;
                        if (isEnabled)
                        {
                            setting.OverrideValue = null;
                            setting.OverrideBoolean = null;
                        }
                        else
                        {
                            if (isBoolean)
                            {
                                setting.OverrideBoolean = EvaluateConditionalBoolean(name, setting);
                            }
                            else
                            {
                                setting.OverrideValue = EvaluateConditionalNumeric(name, setting);
                            }
                        }
                    }
                },
                refreshState: out Action<bool> refreshToggle);
            refreshValues.Add(settings => refreshToggle(setting.AutoUpdateEnabled));
            
            toggleSwitch.ToolTip = SLoc.GetValue("BDHExternalControls_AutoUpdate", "Auto-Update");
            System.Windows.Automation.AutomationProperties.SetName(toggleSwitch,
                title + " - " + SLoc.GetValue("BDHExternalControls_AutoUpdate", "Auto-Update"));
            autoUpdatePanel.Children.Add(toggleSwitch);
            autoUpdatePanel.Margin = new Thickness(12, 0, 0, 0);
            autoUpdatePanel.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(autoUpdatePanel, 3);
            header.Children.Add(autoUpdatePanel);
            
            defaultSection.Children.Add(new TextBlock
            {
                Text = SLoc.GetValue("BDHExternalControls_FallbackValue", "Fallback value"),
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 0, 0, 4)
            });
            
            if (isBoolean)
            {
                var defaultCheckBox = new CheckBox
                {
                    Content = SLoc.GetValue("BDHExternalControls_EnableByDefault", "Enable by default"),
                    IsChecked = setting.DefaultBoolean,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Margin = new Thickness(0, 0, 0, 4)
                };
                defaultCheckBox.Checked += (sender, args) =>
                {
                    lock (_hapticsLock)
                    {
                        setting.DefaultBoolean = true;
                    }
                };
                defaultCheckBox.Unchecked += (sender, args) =>
                {
                    lock (_hapticsLock)
                    {
                        setting.DefaultBoolean = false;
                    }
                };
                defaultSection.Children.Add(defaultCheckBox);
                refreshValues.Add(settings =>
                {
                    if (defaultCheckBox.IsChecked != setting.DefaultBoolean)
                    {
                        defaultCheckBox.IsChecked = setting.DefaultBoolean;
                    }
                });
            }
            else
            {
                var defaultValuePanel = new StackPanel
                {
                    Orientation = Orientation.Vertical,
                    Width = 140,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Margin = new Thickness(0, 0, 0, 8)
                };
                
                var buttonPanel = new Grid { Margin = new Thickness(0, 0, 0, 4) };
                buttonPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                buttonPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                buttonPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                
                var decreaseButton = new Button
                {
                    Content = "-",
                    Width = 30,
                    Height = 30,
                    Margin = new Thickness(0, 0, 4, 0)
                };
                
                var inputTextBox = new TextBox
                {
                    Text = setting.DefaultValue.ToString(),
                    MinWidth = 35,
                    Height = 30,
                    VerticalContentAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 4, 0),
                    Padding = new Thickness(4)
                };
                Grid.SetColumn(inputTextBox, 1);
                
                var increaseButton = new Button
                {
                    Content = "+",
                    Width = 30,
                    Height = 30
                };
                Grid.SetColumn(increaseButton, 2);
                
                decreaseButton.Click += (sender, args) =>
                {
                    lock (_hapticsLock)
                    {
                        setting.DefaultValue = Clamp(setting.DefaultValue - AdjustmentStep);
                        inputTextBox.Text = setting.DefaultValue.ToString();
                    }
                };
                
                increaseButton.Click += (sender, args) =>
                {
                    lock (_hapticsLock)
                    {
                        setting.DefaultValue = Clamp(setting.DefaultValue + AdjustmentStep);
                        inputTextBox.Text = setting.DefaultValue.ToString();
                    }
                };
                
                inputTextBox.TextChanged += (sender, args) =>
                {
                    if (int.TryParse(inputTextBox.Text, out int value))
                    {
                        lock (_hapticsLock)
                        {
                            setting.DefaultValue = Clamp(value);
                        }
                    }
                };
                refreshValues.Add(settings =>
                {
                    if (!inputTextBox.IsKeyboardFocusWithin)
                    {
                        string value = setting.DefaultValue.ToString(CultureInfo.CurrentCulture);
                        if (inputTextBox.Text != value)
                        {
                            inputTextBox.Text = value;
                        }
                    }
                });
                
                buttonPanel.Children.Add(decreaseButton);
                buttonPanel.Children.Add(inputTextBox);
                buttonPanel.Children.Add(increaseButton);
                
                defaultValuePanel.Children.Add(buttonPanel);
                
                defaultSection.Children.Add(defaultValuePanel);
            }
            
            if (isBoolean)
            {
                var currentValue = new TextBlock
                {
                    Text = SLoc.GetValue("BDHExternalControls_Unavailable", "Unavailable"),
                    TextWrapping = TextWrapping.Wrap,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(currentValue, 2);
                header.Children.Add(currentValue);
                refreshValues.Add(settings =>
                {
                    if (requiresDevice && settings == null)
                    {
                        currentValue.Text = SLoc.GetValue("BDHExternalControls_Unavailable", "Unavailable");
                        return;
                    }

                    object value = readCurrent(settings);
                    currentValue.Text = ((bool)value
                        ? SLoc.GetValue("BDHExternalControls_Enabled", "Enabled")
                        : SLoc.GetValue("BDHExternalControls_Disabled", "Disabled"));
                });
            }
            else
            {
                var slider = new Slider
                {
                    Minimum = MinimumSetting,
                    Maximum = MaximumSetting,
                    TickFrequency = 1,
                    IsSnapToTickEnabled = true,
                    IsEnabled = !setting.AutoUpdateEnabled,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 12, 0),
                    ToolTip = SLoc.GetValue("BDHExternalControls_CurrentValue", "Current value")
                };
                System.Windows.Automation.AutomationProperties.SetName(slider,
                    title + " - " + SLoc.GetValue("BDHExternalControls_CurrentValue", "Current value"));
                Grid.SetColumn(slider, 1);
                header.Children.Add(slider);

                var currentButtonPanel = new Grid { VerticalAlignment = VerticalAlignment.Center };
                currentButtonPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                currentButtonPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                currentButtonPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                
                var decreaseCurrentButton = new Button
                {
                    Content = "-",
                    Width = 30,
                    Height = 30,
                    Margin = new Thickness(0, 0, 4, 0),
                    IsEnabled = !setting.AutoUpdateEnabled
                };
                
                var currentTextBox = new TextBox
                {
                    Text = "0",
                    MinWidth = 35,
                    Height = 30,
                    VerticalContentAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 4, 0),
                    Padding = new Thickness(4),
                    IsReadOnly = setting.AutoUpdateEnabled
                };
                System.Windows.Automation.AutomationProperties.SetName(currentTextBox,
                    title + " - " + SLoc.GetValue("BDHExternalControls_CurrentValue", "Current value"));
                Grid.SetColumn(currentTextBox, 1);
                
                var increaseCurrentButton = new Button
                {
                    Content = "+",
                    Width = 30,
                    Height = 30,
                    IsEnabled = !setting.AutoUpdateEnabled
                };
                Grid.SetColumn(increaseCurrentButton, 2);

                bool updatingCurrentControls = false;
                Action<int> setManualValue = value =>
                {
                    lock (_hapticsLock)
                    {
                        if (setting.AutoUpdateEnabled)
                        {
                            return;
                        }

                        int clampedValue = Clamp(value);
                        setting.OverrideValue = clampedValue;
                        updatingCurrentControls = true;
                        try
                        {
                            currentTextBox.Text = clampedValue.ToString(CultureInfo.CurrentCulture);
                            slider.Value = clampedValue;
                        }
                        finally
                        {
                            updatingCurrentControls = false;
                        }
                        SendSettingToOfficialPlugin(name, clampedValue);
                    }
                };

                decreaseCurrentButton.Click += (sender, args) =>
                {
                    if (int.TryParse(currentTextBox.Text, out int value))
                    {
                        setManualValue(value - AdjustmentStep);
                    }
                };

                increaseCurrentButton.Click += (sender, args) =>
                {
                    if (int.TryParse(currentTextBox.Text, out int value))
                    {
                        setManualValue(value + AdjustmentStep);
                    }
                };

                currentTextBox.TextChanged += (sender, args) =>
                {
                    if (!updatingCurrentControls && int.TryParse(currentTextBox.Text, out int value))
                    {
                        setManualValue(value);
                    }
                };
                slider.ValueChanged += (sender, args) =>
                {
                    if (!updatingCurrentControls)
                    {
                        setManualValue((int)Math.Round(slider.Value, MidpointRounding.AwayFromZero));
                    }
                };

                refreshValues.Add(settings =>
                {
                    decreaseCurrentButton.IsEnabled = !setting.AutoUpdateEnabled;
                    increaseCurrentButton.IsEnabled = !setting.AutoUpdateEnabled;
                    currentTextBox.IsReadOnly = setting.AutoUpdateEnabled;
                    slider.IsEnabled = !setting.AutoUpdateEnabled;

                    updatingCurrentControls = true;
                    try
                    {
                        if (requiresDevice && settings == null)
                        {
                            currentTextBox.Text = "0";
                            slider.Value = 0;
                            return;
                        }

                        int value = Convert.ToInt32(readCurrent(settings), CultureInfo.CurrentCulture);
                        string valueStr = value.ToString(CultureInfo.CurrentCulture);
                        if (!currentTextBox.IsKeyboardFocusWithin && currentTextBox.Text != valueStr)
                        {
                            currentTextBox.Text = valueStr;
                        }
                        if (!slider.IsMouseCaptureWithin)
                        {
                            slider.Value = Clamp(value);
                        }
                    }
                    finally
                    {
                        updatingCurrentControls = false;
                    }
                });
                
                currentButtonPanel.Children.Add(decreaseCurrentButton);
                currentButtonPanel.Children.Add(currentTextBox);
                currentButtonPanel.Children.Add(increaseCurrentButton);
                
                Grid.SetColumn(currentButtonPanel, 2);
                header.Children.Add(currentButtonPanel);
            }

            var conditionsSection = new StackPanel();
            automaticDetails.Children.Add(conditionsSection);
            parent.Children.Add(new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(48, 48, 48)),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(12),
                Margin = new Thickness(0, 0, 0, 12),
                Child = layout
            });

            conditionsSection.Children.Add(new TextBlock
            {
                Text = SLoc.GetValue("BDHExternalControls_Conditions", "Conditions"),
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 8)
            });

            var conditionHeaders = CreateConditionRow();
            var activeHeader = new TextBlock
            {
                Text = SLoc.GetValue("BDHExternalControls_ConditionActiveColumn", "Active"),
                FontWeight = FontWeights.SemiBold
            };
            Grid.SetColumn(activeHeader, 1);
            conditionHeaders.Children.Add(activeHeader);
            var testHeader = new TextBlock
            {
                Text = SLoc.GetValue("BDHExternalControls_ConditionColumn", "Condition"),
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 8, 0)
            };
            Grid.SetColumn(testHeader, 2);
            conditionHeaders.Children.Add(testHeader);
            var valueHeader = new TextBlock
            {
                Text = SLoc.GetValue("BDHExternalControls_ValueColumn", "Value formula"),
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 8, 0)
            };
            Grid.SetColumn(valueHeader, 3);
            conditionHeaders.Children.Add(valueHeader);
            conditionsSection.Children.Add(conditionHeaders);

            var conditionsPanel = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
            refreshValues.Add(settings =>
            {
                foreach (Grid row in conditionsPanel.Children)
                {
                    var condition = (Condition)row.Tag;
                    row.Background = settings != null && condition.Enabled &&
                        ReferenceEquals(setting.ActiveCondition, condition)
                        ? ActiveConditionBackground
                        : null;
                }
            });

            foreach (var condition in setting.Conditions)
            {
                AddConditionEditor(conditionsPanel, name, setting, condition, isBoolean);
            }
            
            var addConditionButton = new Button
            {
                Content = SLoc.GetValue("BDHExternalControls_AddCondition", "Add condition"),
                Margin = new Thickness(0, 4, 0, 0),
                Padding = new Thickness(8, 4, 8, 4)
            };
            addConditionButton.Click += (sender, args) =>
            {
                lock (_hapticsLock)
                {
                    var newCondition = new Condition();
                    setting.Conditions.Add(newCondition);
                    setting.ActiveCondition = null;
                    AddConditionEditor(conditionsPanel, name, setting, newCondition, isBoolean);
                }
            };
            
            conditionsSection.Children.Add(conditionsPanel);
            conditionsSection.Children.Add(addConditionButton);
        }

        private static Grid CreateConditionRow()
        {
            var row = new Grid { Margin = new Thickness(0, 4, 0, 4) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(32) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(70) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(80) });
            return row;
        }

        private void AddConditionEditor(StackPanel parent, string settingName, ConditionalValue setting, Condition condition, bool isBoolean)
        {
            var conditionRow = CreateConditionRow();
            conditionRow.Tag = condition;
            conditionRow.AllowDrop = true;

            var dragHandle = new TextBlock
            {
                Text = "↕",
                FontSize = 20,
                Cursor = Cursors.SizeAll,
                Background = Brushes.Transparent,
                TextAlignment = TextAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                ToolTip = SLoc.GetValue("BDHExternalControls_ReorderCondition", "Drag to reorder this condition")
            };
            System.Windows.Automation.AutomationProperties.SetName(dragHandle,
                SLoc.GetValue("BDHExternalControls_ReorderCondition", "Drag to reorder this condition"));
            Point dragStart = new Point();
            dragHandle.PreviewMouseLeftButtonDown += (sender, args) =>
            {
                dragStart = args.GetPosition(dragHandle);
                dragHandle.CaptureMouse();
                args.Handled = true;
            };
            dragHandle.PreviewMouseMove += (sender, args) =>
            {
                if (!dragHandle.IsMouseCaptured || args.LeftButton != MouseButtonState.Pressed)
                {
                    return;
                }

                Point position = args.GetPosition(dragHandle);
                if (Math.Abs(position.X - dragStart.X) < SystemParameters.MinimumHorizontalDragDistance &&
                    Math.Abs(position.Y - dragStart.Y) < SystemParameters.MinimumVerticalDragDistance)
                {
                    return;
                }

                dragHandle.ReleaseMouseCapture();
                DragDrop.DoDragDrop(dragHandle, new DataObject(ConditionDragFormat, conditionRow), DragDropEffects.Move);
                args.Handled = true;
            };
            dragHandle.PreviewMouseLeftButtonUp += (sender, args) => dragHandle.ReleaseMouseCapture();
            conditionRow.Children.Add(dragHandle);

            var dropIndicator = new Border
            {
                Background = Brushes.DodgerBlue,
                Height = 3,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false
            };
            Grid.SetColumnSpan(dropIndicator, 5);
            Panel.SetZIndex(dropIndicator, 1);
            conditionRow.PreviewDragOver += (sender, args) =>
            {
                var source = args.Data.GetData(ConditionDragFormat, false) as Grid;
                if (source == null || !parent.Children.Contains(source))
                {
                    dropIndicator.Visibility = Visibility.Collapsed;
                    args.Effects = DragDropEffects.None;
                }
                else
                {
                    dropIndicator.VerticalAlignment = args.GetPosition(conditionRow).Y < conditionRow.ActualHeight / 2
                        ? VerticalAlignment.Top
                        : VerticalAlignment.Bottom;
                    dropIndicator.Visibility = Visibility.Visible;
                    args.Effects = DragDropEffects.Move;
                }
                args.Handled = true;
            };
            conditionRow.DragLeave += (sender, args) => dropIndicator.Visibility = Visibility.Collapsed;
            conditionRow.PreviewDrop += (sender, args) =>
            {
                dropIndicator.Visibility = Visibility.Collapsed;
                var source = args.Data.GetData(ConditionDragFormat, false) as Grid;
                bool afterTarget = args.GetPosition(conditionRow).Y >= conditionRow.ActualHeight / 2;
                lock (_hapticsLock)
                {
                    args.Effects = MoveCondition(parent, setting, source, conditionRow, afterTarget)
                        ? DragDropEffects.Move
                        : DragDropEffects.None;
                }
                args.Handled = true;
            };
            
            var enableCheckBox = new CheckBox
            {
                IsChecked = condition.Enabled,
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = SLoc.GetValue("BDHExternalControls_ConditionEnabled", "Condition enabled")
            };
            Grid.SetColumn(enableCheckBox, 1);
            System.Windows.Automation.AutomationProperties.SetName(enableCheckBox,
                SLoc.GetValue("BDHExternalControls_ConditionEnabled", "Condition enabled"));
            enableCheckBox.Checked += (sender, args) =>
            {
                lock (_hapticsLock)
                {
                    condition.Enabled = true;
                    setting.ActiveCondition = null;
                }
            };
            enableCheckBox.Unchecked += (sender, args) =>
            {
                lock (_hapticsLock)
                {
                    condition.Enabled = false;
                    setting.ActiveCondition = null;
                }
            };
            conditionRow.Children.Add(enableCheckBox);
            
            var conditionPicker = new FormulaPicker
            {
                Expression = condition.ConditionFormula,
                NCalcEngine = _formulaEngine,
                EditPropertyName = settingName + "_Condition",
                Margin = new Thickness(0, 0, 8, 0),
                ToolTip = SLoc.GetValue("BDHExternalControls_ConditionTest", "Condition test (must return true/false)")
            };
            Grid.SetColumn(conditionPicker, 2);
            DependencyPropertyDescriptor.FromProperty(FormulaPickerBase.ExpressionProperty, typeof(FormulaPicker))
                .AddValueChanged(conditionPicker, (sender, args) =>
                {
                    lock (_hapticsLock)
                    {
                        condition.ConditionFormula = conditionPicker.Expression;
                        setting.ActiveCondition = null;
                    }
                });
            conditionRow.Children.Add(conditionPicker);
            
            var valuePicker = new FormulaPicker
            {
                Expression = condition.ValueFormula,
                NCalcEngine = _formulaEngine,
                EditPropertyName = settingName + "_Value",
                Margin = new Thickness(0, 0, 8, 0),
                ToolTip = isBoolean
                    ? SLoc.GetValue("BDHExternalControls_ValueFormulaBool", "Value if condition is true (true/false or 1/0)")
                    : SLoc.GetValue("BDHExternalControls_ValueFormula", "Value if condition is true (0-1000)")
            };
            Grid.SetColumn(valuePicker, 3);
            DependencyPropertyDescriptor.FromProperty(FormulaPickerBase.ExpressionProperty, typeof(FormulaPicker))
                .AddValueChanged(valuePicker, (sender, args) =>
                {
                    lock (_hapticsLock)
                    {
                        condition.ValueFormula = valuePicker.Expression;
                        setting.ActiveCondition = null;
                    }
                });
            conditionRow.Children.Add(valuePicker);
            
            var deleteButton = new Button
            {
                Content = SLoc.GetValue("BDHExternalControls_Delete", "Delete"),
                Width = 80,
                Margin = new Thickness(0, 0, 0, 0),
                Padding = new Thickness(8, 4, 8, 4)
            };
            Grid.SetColumn(deleteButton, 4);
            deleteButton.Click += (sender, args) =>
            {
                lock (_hapticsLock)
                {
                    setting.Conditions.Remove(condition);
                    setting.ActiveCondition = null;
                    parent.Children.Remove(conditionRow);
                }
            };
            conditionRow.Children.Add(deleteButton);
            conditionRow.Children.Add(dropIndicator);
            parent.Children.Add(conditionRow);
        }

        private static bool MoveCondition(StackPanel parent, ConditionalValue setting, Grid source, Grid target, bool afterTarget)
        {
            if (source == null || target == null)
            {
                return false;
            }

            int oldIndex = parent.Children.IndexOf(source);
            int targetIndex = parent.Children.IndexOf(target);
            if (oldIndex < 0 || targetIndex < 0 ||
                oldIndex >= setting.Conditions.Count || targetIndex >= setting.Conditions.Count ||
                !ReferenceEquals(setting.Conditions[oldIndex], source.Tag) ||
                !ReferenceEquals(setting.Conditions[targetIndex], target.Tag))
            {
                return false;
            }

            int newIndex = targetIndex + (afterTarget ? 1 : 0);
            if (oldIndex < newIndex)
            {
                newIndex--;
            }
            if (newIndex == oldIndex)
            {
                return false;
            }

            Condition condition = setting.Conditions[oldIndex];
            setting.Conditions.RemoveAt(oldIndex);
            setting.Conditions.Insert(newIndex, condition);
            parent.Children.RemoveAt(oldIndex);
            parent.Children.Insert(newIndex, source);
            setting.ActiveCondition = null;
            return true;
        }

        private bool UpdateAutomaticSettings(DeviceSettings settings)
        {
            bool changed = false;
            changed |= UpdateAutomaticNumeric("Clutch Biting Point",
                settings.ClutchBitingPoint, value => settings.ClutchBitingPoint = value);
            changed |= UpdateAutomaticNumeric("Grinding Strength",
                settings.GrindingStrength, value => settings.GrindingStrength = value);
            changed |= UpdateAutomaticNumeric("Retention Strength",
                settings.RetentionStrength, value => settings.RetentionStrength = value);
            changed |= UpdateAutomaticNumeric("Unengaged RPM Strength",
                settings.UnengagedRevolutionsStrength, value => settings.UnengagedRevolutionsStrength = value);
            changed |= UpdateAutomaticNumeric("Engaged RPM Strength",
                settings.EngagedRevolutionsStrength, value => settings.EngagedRevolutionsStrength = value);
            changed |= UpdateAutomaticNumeric("Spring Strength",
                settings.SpringStrength, value => settings.SpringStrength = value);

            ConditionalValue globalHapticsValue = _automaticSettings.Values["Global Haptics Enable"];
            if (globalHapticsValue.AutoUpdateEnabled && TryAutomaticBoolean("Global Haptics Enable", out bool globalHaptics))
            {
                _globalHapticsEnabled = globalHaptics;
            }

            ConditionalValue hapticsValue = _automaticSettings.Values["Haptics"];
            if (hapticsValue.AutoUpdateEnabled && TryAutomaticBoolean("Haptics", out bool haptics))
            {
                bool effectiveHaptics = haptics && _globalHapticsEnabled;
                if (_temporaryHapticsDisableHeld || _hapticsRestorePending)
                {
                    _savedHapticsEnabled = effectiveHaptics;
                }
                else if (settings.IsEnabled != effectiveHaptics)
                {
                    settings.IsEnabled = effectiveHaptics;
                    changed = true;
                }
            }

            return changed;
        }

        private bool UpdateAutomaticNumeric(string name, int current, Action<int> write)
        {
            ConditionalValue setting = _automaticSettings.Values[name];
            
            if (!setting.AutoUpdateEnabled)
            {
                return false;
            }
            
            int value = EvaluateConditionalNumeric(name, setting);
            if (value == current)
            {
                return false;
            }

            write(value);
            return true;
        }

        private bool TryAutomaticBoolean(string name, out bool value)
        {
            value = false;
            ConditionalValue setting = _automaticSettings.Values[name];
            
            value = EvaluateConditionalBoolean(name, setting);
            return true;
        }

        private int EvaluateConditionalNumeric(string name, ConditionalValue setting)
        {
            if (!setting.AutoUpdateEnabled && setting.OverrideValue.HasValue)
            {
                return setting.OverrideValue.Value;
            }

            setting.ActiveCondition = null;
            foreach (var condition in setting.Conditions)
            {
                if (!condition.Enabled)
                    continue;

                if (EvaluateConditionTest(name, condition))
                {
                    object result = EvaluateFormula(name, condition.ValueFormula);
                    if (TryNumericValue(result, out double number))
                    {
                        setting.ActiveCondition = condition;
                        setting.ErrorReported = false;
                        return (int)Math.Round(Math.Max(MinimumSetting, Math.Min(MaximumSetting, number)),
                            MidpointRounding.AwayFromZero);
                    }
                    else
                    {
                        ReportFormulaError(name, condition, "value formula expected a finite number");
                    }
                }
            }

            return setting.DefaultValue;
        }

        private bool EvaluateConditionalBoolean(string name, ConditionalValue setting)
        {
            if (!setting.AutoUpdateEnabled && setting.OverrideBoolean.HasValue)
            {
                return setting.OverrideBoolean.Value;
            }

            setting.ActiveCondition = null;
            foreach (var condition in setting.Conditions)
            {
                if (!condition.Enabled)
                    continue;

                if (EvaluateConditionTest(name, condition))
                {
                    object result = EvaluateFormula(name, condition.ValueFormula);
                    if (result is bool boolean)
                    {
                        setting.ActiveCondition = condition;
                        setting.ErrorReported = false;
                        return boolean;
                    }
                    else if (TryNumericValue(result, out double number) && (number == 0 || number == 1))
                    {
                        setting.ActiveCondition = condition;
                        setting.ErrorReported = false;
                        return number == 1;
                    }
                    else
                    {
                        ReportFormulaError(name, condition, "value formula expected true, false, 1 or 0");
                    }
                }
            }

            return setting.DefaultBoolean;
        }

        private bool EvaluateConditionTest(string name, Condition condition)
        {
            object result = EvaluateFormula(name, condition.ConditionFormula);
            if (result is bool boolean)
            {
                return boolean;
            }
            else if (TryNumericValue(result, out double number) && (number == 0 || number == 1))
            {
                return number == 1;
            }
            else
            {
                ReportFormulaError(name, condition, "condition test expected true, false, 1 or 0");
                return false;
            }
        }

        private object EvaluateFormula(string name, ExpressionValue formula)
        {
            if (formula == null || formula.ExpressionIsNullOrWhiteSpace)
            {
                return null;
            }

            return _formulaEngine.ParseValue(formula, () => "BDH Enhanced Controls: " + name);
        }

        private static bool TryNumericValue(object value, out double number)
        {
            number = 0;
            if (value == null)
            {
                return false;
            }

            switch (Type.GetTypeCode(value.GetType()))
            {
                case TypeCode.Byte:
                case TypeCode.SByte:
                case TypeCode.Int16:
                case TypeCode.UInt16:
                case TypeCode.Int32:
                case TypeCode.UInt32:
                case TypeCode.Int64:
                case TypeCode.UInt64:
                case TypeCode.Single:
                case TypeCode.Double:
                case TypeCode.Decimal:
                    number = Convert.ToDouble(value, CultureInfo.InvariantCulture);
                    return !double.IsNaN(number) && !double.IsInfinity(number);
                default:
                    return false;
            }
        }

        private static void ReportFormulaError(string name, Condition condition, string reason)
        {
            if (!condition.ErrorReported)
            {
                SimHub.Logging.Current.Error(
                    "BDH Enhanced Controls: invalid condition for " + name + ": " + reason + ".");
                condition.ErrorReported = true;
            }
        }

        private static void ReportFormulaError(string name, AutomaticValue setting, string reason)
        {
            if (!setting.ErrorReported)
            {
                SimHub.Logging.Current.Error(
                    "BDH Enhanced Controls: invalid automatic value for " + name + ": " + reason + ".");
                setting.ErrorReported = true;
            }
        }

        private void RefreshAutomaticHaptics()
        {
            if (TryAutomaticBoolean("Haptics", out bool haptics))
            {
                _savedHapticsEnabled = haptics;
            }
        }

        private static void AddSection(Panel parent, string title, Panel content)
        {
            var section = new StackPanel { Margin = new Thickness(0, 12, 0, 12) };
            section.Children.Add(CreateSectionHeading(title));
            section.Children.Add(CreateSectionSeparator());
            section.Children.Add(content);
            parent.Children.Add(section);
        }

        private static TextBlock CreateSectionHeading(string title)
        {
            return new TextBlock
            {
                Text = title,
                FontSize = 16,
                FontWeight = FontWeights.SemiBold,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 8)
            };
        }

        private static Separator CreateSectionSeparator()
        {
            return new Separator { Margin = new Thickness(0, 0, 0, 12) };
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

        private void RegisterDefaultsProperty<T>(
            string name,
            Func<T> read,
            T unavailableValue)
        {
            this.AttachDelegate(
                name: "Defaults." + name,
                valueProvider: () =>
                {
                    try
                    {
                        lock (_hapticsLock)
                        {
                            return read();
                        }
                    }
                    catch
                    {
                        return unavailableValue;
                    }
                });
        }

        private void RegisterToggleActions(string name)
        {
            this.AddAction(
                actionName: "Toggle Auto-Update " + name,
                actionStart: (manager, argument) =>
                {
                    lock (_hapticsLock)
                    {
                        ConditionalValue setting = _automaticSettings.Values[name];
                        setting.AutoUpdateEnabled = !setting.AutoUpdateEnabled;
                        
                        if (!setting.AutoUpdateEnabled)
                        {
                            if (name == "Haptics" || name == "Global Haptics Enable")
                            {
                                setting.OverrideBoolean = EvaluateConditionalBoolean(name, setting);
                            }
                            else
                            {
                                setting.OverrideValue = EvaluateConditionalNumeric(name, setting);
                            }
                        }
                        else
                        {
                            setting.OverrideValue = null;
                            setting.OverrideBoolean = null;
                        }
                    }
                });

            this.AddAction(
                actionName: "Enable Auto-Update " + name,
                actionStart: (manager, argument) =>
                {
                    lock (_hapticsLock)
                    {
                        ConditionalValue setting = _automaticSettings.Values[name];
                        setting.AutoUpdateEnabled = true;
                        setting.OverrideValue = null;
                        setting.OverrideBoolean = null;
                    }
                });

            this.AddAction(
                actionName: "Disable Auto-Update " + name,
                actionStart: (manager, argument) =>
                {
                    lock (_hapticsLock)
                    {
                        ConditionalValue setting = _automaticSettings.Values[name];
                        setting.AutoUpdateEnabled = false;
                        
                        if (name == "Haptics" || name == "Global Haptics Enable")
                        {
                            setting.OverrideBoolean = EvaluateConditionalBoolean(name, setting);
                        }
                        else
                        {
                            setting.OverrideValue = EvaluateConditionalNumeric(name, setting);
                        }
                    }
                });

            this.AttachDelegate(
                name: "AutoUpdateEnabled." + name,
                valueProvider: () =>
                {
                    lock (_hapticsLock)
                    {
                        return _automaticSettings.Values[name].AutoUpdateEnabled;
                    }
                });
        }

        private void RegisterNumeric(
            string name,
            Func<DeviceSettings, int> read,
            Action<DeviceSettings, int> write)
        {
            this.AddAction(
                actionName: "Increase " + name,
                actionStart: (manager, argument) =>
                    AdjustDefaultValue(name, +AdjustmentStep));

            this.AddAction(
                actionName: "Decrease " + name,
                actionStart: (manager, argument) =>
                    AdjustDefaultValue(name, -AdjustmentStep));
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

        private void RegisterGlobalBoolean(
            string name,
            Func<bool> read,
            Action<bool> write)
        {
            this.AddAction(
                actionName: "Enable " + name,
                actionStart: (manager, argument) =>
                {
                    lock (_hapticsLock)
                    {
                        ConditionalValue setting = _automaticSettings.Values[name];
                        setting.DefaultBoolean = true;
                        write(true);
                    }
                });

            this.AddAction(
                actionName: "Disable " + name,
                actionStart: (manager, argument) =>
                {
                    lock (_hapticsLock)
                    {
                        ConditionalValue setting = _automaticSettings.Values[name];
                        setting.DefaultBoolean = false;
                        write(false);
                    }
                });

            this.AddAction(
                actionName: "Toggle " + name,
                actionStart: (manager, argument) =>
                {
                    lock (_hapticsLock)
                    {
                        ConditionalValue setting = _automaticSettings.Values[name];
                        bool newValue = !read();
                        setting.DefaultBoolean = newValue;
                        write(newValue);
                    }
                });
        }

        private void AdjustDefaultValue(string name, int delta)
        {
            lock (_hapticsLock)
            {
                ConditionalValue setting = _automaticSettings.Values[name];
                if (!setting.AutoUpdateEnabled)
                {
                    int currentOverride = setting.OverrideValue ?? setting.DefaultValue;
                    int newValue = Clamp(currentOverride + delta);
                    setting.OverrideValue = newValue;
                    
                    SendSettingToOfficialPlugin(name, newValue);
                }
                else
                {
                    setting.DefaultValue = Clamp(setting.DefaultValue + delta);
                }
            }
        }

        private void SendSettingToOfficialPlugin(string name, int value)
        {
            if (PluginManager == null)
            {
                return;
            }

            try
            {
                DevicePlugin plugin = PluginManager.GetPlugin<DevicePlugin>();
                if (plugin?.Settings != null && plugin.DeviceController != null)
                {
                    switch (name)
                    {
                        case "Clutch Biting Point":
                            plugin.Settings.ClutchBitingPoint = value;
                            break;
                        case "Grinding Strength":
                            plugin.Settings.GrindingStrength = value;
                            break;
                        case "Retention Strength":
                            plugin.Settings.RetentionStrength = value;
                            break;
                        case "Unengaged RPM Strength":
                            plugin.Settings.UnengagedRevolutionsStrength = value;
                            break;
                        case "Engaged RPM Strength":
                            plugin.Settings.EngagedRevolutionsStrength = value;
                            break;
                        case "Spring Strength":
                            plugin.Settings.SpringStrength = value;
                            break;
                    }
                    SendSettings(plugin, $"manual override {name}");
                }
            }
            catch (Exception ex)
            {
                SimHub.Logging.Current.Error($"BDH Enhanced Controls: Failed to update official plugin setting {name}: {ex.Message}");
            }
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
                        "BDH Enhanced Controls: the BDH Active Shifter plugin is not available.");
                    return;
                }

                update(bdhPlugin.Settings);
                
                if (settingName == "Haptics")
                {
                    if (!_globalHapticsEnabled)
                    {
                        bdhPlugin.Settings.IsEnabled = false;
                    }
                }
                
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
                        "BDH Enhanced Controls: cannot temporarily disable haptics because the BDH plugin is unavailable.");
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
                        "BDH Enhanced Controls: haptics restoration will be retried when the BDH plugin is available.");
                    return;
                }

                RefreshAutomaticHaptics();
                bool effectiveHaptics = _savedHapticsEnabled && _globalHapticsEnabled;
                bdhPlugin.Settings.IsEnabled = effectiveHaptics;
                _hapticsRestorePending = false;
                SendSettings(bdhPlugin, "restored haptics setting");
            }
        }

        private static bool SendSettings(DevicePlugin bdhPlugin, string settingName)
        {
            if (bdhPlugin.DeviceController == null)
            {
                SimHub.Logging.Current.Error(
                    "BDH Enhanced Controls: cannot send " + settingName + " because the BDH device controller is unavailable.");
                return false;
            }

            if (!bdhPlugin.DeviceController.IsConnected)
            {
                SimHub.Logging.Current.Warn(
                    "BDH Enhanced Controls: " + settingName + " changed, but the shifter is not connected.");
                return false;
            }

            if (!bdhPlugin.DeviceController.SendSettings())
            {
                SimHub.Logging.Current.Error(
                    "BDH Enhanced Controls: failed to send " + settingName + " to the shifter.");
                return false;
            }

            return true;
        }

        private static int Clamp(int value)
        {
            return Math.Max(MinimumSetting, Math.Min(MaximumSetting, value));
        }
    }

    public sealed class AutomaticSettings
    {
        public Dictionary<string, ConditionalValue> Values { get; set; } =
            new Dictionary<string, ConditionalValue>();

        public AutomaticSettings()
        {
            EnsureDefaults();
        }

        public void EnsureDefaults()
        {
            if (Values == null)
            {
                Values = new Dictionary<string, ConditionalValue>();
            }

            foreach (string name in new[]
            {
                "Clutch Biting Point", "Grinding Strength", "Retention Strength",
                "Unengaged RPM Strength", "Engaged RPM Strength", "Spring Strength",
                "Haptics", "Global Haptics Enable"
            })
            {
                if (!Values.ContainsKey(name))
                {
                    Values.Add(name, new ConditionalValue());
                }
            }
        }
    }

    public sealed class ConditionalValue
    {
        public int DefaultValue { get; set; } = 0;
        public bool DefaultBoolean { get; set; } = false;
        public List<Condition> Conditions { get; set; } = new List<Condition>();
        public bool AutoUpdateEnabled { get; set; } = true;
        public int? OverrideValue { get; set; }
        public bool? OverrideBoolean { get; set; }
        internal Condition ActiveCondition;
        internal bool ErrorReported;
    }

    public sealed class Condition
    {
        public bool Enabled { get; set; } = true;
        public ExpressionValue ConditionFormula { get; set; } = new ExpressionValue("", Interpreter.NCalc);
        public ExpressionValue ValueFormula { get; set; } = new ExpressionValue("", Interpreter.NCalc);
        internal bool ErrorReported;
    }

    // Legacy class for backwards compatibility with saved settings
    public sealed class AutomaticValue
    {
        public bool Automatic { get; set; }
        public ExpressionValue Formula { get; set; } = new ExpressionValue("", Interpreter.NCalc);
        internal bool ErrorReported;
    }
}
