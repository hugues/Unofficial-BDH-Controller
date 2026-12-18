using GameReaderCommon;
using SimHub.Plugins;
using SimHub.Plugins.OutputPlugins.Dash.GLCDTemplating;
using SimHub.Plugins.OutputPlugins.Dash.TemplatingCommon;
using SimHub.Plugins.OutputPlugins.Dash.WPFUI;
using SimHub.Plugins.ProfilesCommon;
using SimHub.Plugins.Styles;
using SimHub.Plugins.UI;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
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
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using User.ActiveShifter;
using WoteverLocalization;
using MahApps.Metro.Controls;
using MahApps.Metro.IconPacks;

namespace User.BDHEnhancedControls
{
    [PluginName("BDH Active Shifter Enhanced Controls")]
    [PluginDescription("Adds extra controls over your BDH Active Shifter")]
    [PluginAuthor("Hugues <hugues+simhub@hiegel.fr>")]
    public sealed class BDHEnhancedControlsPlugin : IPlugin, IDataPlugin, IWPFSettingsV2
    {
        private const int MinimumSetting = 0;
        private const int MaximumSetting = 1000;
        private const int AdjustmentStep = 10;
        private const string ConditionDragFormat = "BDHEnhancedControls.ConditionRow";
        private const string ConditionBlockFormat = "BDHEnhancedControls.ConditionBlock";
        private static readonly object ConditionBlockDragLock = new object();
        private static readonly object ConditionAddButtonTag = new object();
        private static readonly Dictionary<string, ConditionBlockDragPayload> ConditionBlockDragPayloads =
            new Dictionary<string, ConditionBlockDragPayload>();
        private const string PluginVersion = "0.7.3";
        private const string CompatibleVersionPattern = "0.5";
        private const string GitHubApiUrl = "https://api.github.com/repos/hugues/bdh-activeshifter-enhancedcontrols";
        private const string GitHubRepoUrl = "https://github.com/hugues/bdh-activeshifter-enhancedcontrols";
        private const string OfficialBdhPluginName = "BDH H-Pattern Active Shifter";
        private static readonly Brush ActiveConditionBackground =
            new SolidColorBrush(Color.FromArgb(55, 30, 144, 255));

        private readonly object _hapticsLock = new object();
        private readonly object _deviceSendLock = new object();
        private DynamicSettings _dynamicSettings = new DynamicSettings();
        private NCalcEngineBase _formulaEngine;
        private bool _dynamicSendPending;
        private long _dynamicSendVersion;
        private readonly HashSet<string> _pendingManualValues = new HashSet<string>();
        private DateTime _nextDynamicSendAttempt;
        private bool _activeShifterAssemblyAvailable;
        private BdhNativeProfileSettings _nativeProfiles;
        private BdhNativeProfile _loadedNativeProfile;
        private ConditionBlock _selectedBlock;
        private ConditionalValue _selectedBlockSetting;
        private List<ConditionBlock> _selectedBlockSiblings;
        private Panel _selectedBlockPanel;
        private Border _selectedBlockBorder;
        private Brush _selectedBlockBackground;
        private Panel _conditionInsertionPanel;
        private Border _conditionInsertionMarker;
        private readonly Dictionary<ConditionBlock, Panel> _blockChildrenPanels =
            new Dictionary<ConditionBlock, Panel>();

        private static Brush GetSimHubAccentBrush()
        {
            var application = Application.Current;
            string[] keys = { "AccentColorBrush", "AccentBrush", "HighlightBrush", "PrimaryBrush", "MahApps.Brushes.Accent" };
            if (application != null)
            {
                foreach (string key in keys)
                {
                    object resource = application.TryFindResource(key);
                    if (resource is Brush brush)
                    {
                        return brush;
                    }
                    if (resource is Color color)
                    {
                        return new SolidColorBrush(color);
                    }
                }
            }
            return SystemParameters.WindowGlassBrush;
        }

        static BDHEnhancedControlsPlugin()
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

        public string LeftMenuTitle => "BDH Active Shifter Enhanced Controls";

        private Panel CreateInformationsPanel(PluginManager pluginManager, Func<Task<string>> fetchLatestRelease)
        {
            var panel = new StackPanel { Margin = new Thickness(24), MinWidth = 760 };

            // Version locale du plugin
            var localVersionSection = new StackPanel { Margin = new Thickness(0, 0, 0, 20) };
            var localVersionLabel = new TextBlock
            {
                Text = SLoc.GetValue("BDHEnhancedControls_LocalVersion", "Local Plugin Version:"),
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
                Text = SLoc.GetValue("BDHEnhancedControls_LatestVersion", "Latest Available Version:"),
                FontWeight = System.Windows.FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 5)
            };
            var latestVersionValue = new TextBlock
            {
                Text = SLoc.GetValue("BDHEnhancedControls_Loading", "Loading..."),
                Foreground = new SolidColorBrush(Colors.Orange),
                FontSize = 14
            };
            latestVersionSection.Children.Add(latestVersionLabel);
            latestVersionSection.Children.Add(latestVersionValue);
            var checkUpdatesButton = new Button
            {
                Content = SLoc.GetValue("BDHEnhancedControls_CheckUpdates", "Check for updates"),
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 10, 0, 0)
            };
            latestVersionSection.Children.Add(checkUpdatesButton);
            var downloadButton = new Button
            {
                Content = SLoc.GetValue("BDHEnhancedControls_DownloadUpdate", "Download update installer"),
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 10, 0, 0),
                Visibility = Visibility.Collapsed
            };
            downloadButton.Click += (sender, args) =>
            {
                var installerUrl = downloadButton.Tag as string;
                if (installerUrl == null)
                {
                    return;
                }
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
                    SimHub.Logging.Current.Error($"BDH Active Shifter – Enhanced Controls: Unable to open installer download: {ex.Message}");
                    MessageBox.Show(SLoc.GetValue("BDHEnhancedControls_DownloadError",
                        "Unable to open the installer download."), "BDH Active Shifter – Enhanced Controls");
                }
            };
            checkUpdatesButton.Click += async (sender, args) =>
                await CheckForUpdates(latestVersionValue, checkUpdatesButton, downloadButton, fetchLatestRelease);
            latestVersionSection.Children.Add(downloadButton);
            panel.Children.Add(latestVersionSection);

            // Plugin officiel BDH
            var officialPluginSection = new StackPanel { Margin = new Thickness(0, 0, 0, 20) };
            var officialPluginLabel = new TextBlock
            {
                Text = SLoc.GetValue("BDHEnhancedControls_OfficialPlugin", "Official BDH Plugin:"),
                FontWeight = System.Windows.FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 5)
            };
            var officialPluginValue = new TextBlock
            {
                Text = SLoc.GetValue("BDHEnhancedControls_Checking", "Checking..."),
                FontSize = 14
            };
            officialPluginSection.Children.Add(officialPluginLabel);
            officialPluginSection.Children.Add(officialPluginValue);
            panel.Children.Add(officialPluginSection);

            // Compatibilité de version
            var compatibilitySection = new StackPanel { Margin = new Thickness(0, 0, 0, 20) };
            var compatibilityLabel = new TextBlock
            {
                Text = SLoc.GetValue("BDHEnhancedControls_CompatibleVersions", "Compatible Versions:"),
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
                Text = SLoc.GetValue("BDHEnhancedControls_Repository", "Repository:"),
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

            _ = CheckForUpdates(latestVersionValue, checkUpdatesButton, downloadButton, fetchLatestRelease);
            LoadOfficialPluginInformation(officialPluginValue, pluginManager);

            return panel;
        }

        private static async Task<string> FetchLatestRelease()
        {
            using (var client = new WebClient())
            {
                client.Headers.Add("User-Agent", "BDH-Enhanced-Controls");
                return await client.DownloadStringTaskAsync(new Uri($"{GitHubApiUrl}/releases/latest"));
            }
        }

        private async Task CheckForUpdates(
            TextBlock latestVersionBlock, Button checkButton, Button downloadButton,
            Func<Task<string>> fetchLatestRelease)
        {
            if (!checkButton.IsEnabled)
            {
                return;
            }
            checkButton.IsEnabled = false;
            downloadButton.Visibility = Visibility.Collapsed;
            downloadButton.Tag = null;
            latestVersionBlock.Text = SLoc.GetValue("BDHEnhancedControls_Loading", "Loading...");
            latestVersionBlock.Foreground = new SolidColorBrush(Colors.Orange);
            try
            {
                var release = ReleaseInfo.Parse(await fetchLatestRelease());
                Version latestVersion;
                Version localVersion;
                if (release == null || !ReleaseInfo.TryParseVersion(release.TagName, out latestVersion) ||
                    !ReleaseInfo.TryParseVersion(PluginVersion, out localVersion))
                    throw new FormatException("Invalid release version.");

                var installerUrl = release.NewerInstallerUrl(PluginVersion);
                latestVersionBlock.Dispatcher.Invoke(() =>
                {
                    latestVersionBlock.Text = release.TagName.TrimStart('v', 'V');
                    latestVersionBlock.Foreground = new SolidColorBrush(
                        latestVersion.Major == 0 && latestVersion.Minor == 5 ? Colors.Green : Colors.Red);
                    if (latestVersion > localVersion && installerUrl != null)
                    {
                        downloadButton.Tag = installerUrl;
                        downloadButton.Visibility = Visibility.Visible;
                    }
                    else if (latestVersion > localVersion)
                    {
                        latestVersionBlock.Text += " - " + SLoc.GetValue("BDHEnhancedControls_InstallerUnavailable",
                            "Installer unavailable for this release");
                    }
                });
            }
            catch (Exception ex)
            {
                SimHub.Logging.Current.Warn($"BDH Active Shifter – Enhanced Controls: Unable to fetch latest release: {ex.Message}");
                latestVersionBlock.Dispatcher.Invoke(() =>
                {
                    latestVersionBlock.Text = SLoc.GetValue("BDHEnhancedControls_FetchError", "Unable to fetch");
                    latestVersionBlock.Foreground = new SolidColorBrush(Colors.Orange);
                });
            }
            finally
            {
                checkButton.Dispatcher.Invoke(() => checkButton.IsEnabled = true);
            }
        }

        private void LoadOfficialPluginInformation(TextBlock officialPluginBlock, PluginManager pluginManager)
        {
            try
            {
                DevicePlugin bdhPlugin = pluginManager?.GetPlugin<DevicePlugin>();
                if (bdhPlugin != null)
                {
                    var officialVersion = bdhPlugin.GetType()?.Assembly?.GetName()?.Version?.ToString() ?? "Unknown";
                    officialPluginBlock.Text = $"Installed - Version: {officialVersion}";
                    officialPluginBlock.Foreground = new SolidColorBrush(Colors.Green);
                }
                else
                {
                    officialPluginBlock.Text = "Not installed";
                    officialPluginBlock.Foreground = new SolidColorBrush(Colors.Red);
                }
            }
            catch (Exception ex)
            {
                SimHub.Logging.Current.Warn($"BDH Active Shifter – Enhanced Controls: Unable to verify official plugin: {ex.Message}");
                officialPluginBlock.Text = "Unable to verify";
                officialPluginBlock.Foreground = new SolidColorBrush(Colors.Orange);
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
                            "BDHEnhancedControls_ActiveShifterMissing",
                            "The official BDH Active Shifter plugin could not be loaded. Install it and restart SimHub. See the SimHub log for details.")
                    }
                };
            }

            return CreateSettingsControl(pluginManager);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private Control CreateSettingsControl(PluginManager pluginManager)
        {
            var content = new StackPanel { Margin = new Thickness(24), MinWidth = 600 };
            var refreshValues = new List<Action<DeviceSettings>>();
            var settingsRefresh = new List<Action<DeviceSettings>>();
            int seenProfileVersion = _profileVersion;
            Action<string> buildSettings = null;
            buildSettings = status =>
            {
                lock (_hapticsLock)
                {
                    ClearConditionBlockSelection();
                    seenProfileVersion = _profileVersion;
                    content.Children.Clear();
                    settingsRefresh.Clear();
                    content.Children.Add(CreateProfileBar(status));
                    AddNumericSection(content, settingsRefresh, "Clutch Biting Point", "ClutchBitingPoint", settings => settings.ClutchBitingPoint);
                    AddNumericSection(content, settingsRefresh, "Grinding Strength", "GrindingStrength", settings => settings.GrindingStrength);
                    AddNumericSection(content, settingsRefresh, "Retention Strength", "RetentionStrength", settings => settings.RetentionStrength);
                    AddNumericSection(content, settingsRefresh, "Unengaged RPM Strength", "UnengagedRpmStrength", settings => settings.UnengagedRevolutionsStrength);
                    AddNumericSection(content, settingsRefresh, "Engaged RPM Strength", "EngagedRpmStrength", settings => settings.EngagedRevolutionsStrength);
                    AddNumericSection(content, settingsRefresh, "Spring Strength", "SpringStrength", settings => settings.SpringStrength);
                    AddHapticsSection(content, settingsRefresh);
                    ApplyBlockOrder(content);
                }
            };
            buildSettings(null);
            var properties = CreatePropertiesPanel(pluginManager, refreshValues);

            var tabs = new SHTabControl();
            AttachConditionSelectionDismissal(tabs);
            tabs.Items.Add(new SHTabItem
            {
                Header = SLoc.GetValue("BDHEnhancedControls_InformationsTab", "Informations"),
                Content = new ScrollViewer
                {
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                    Content = CreateInformationsPanel(pluginManager, FetchLatestRelease)
                }
            });
            tabs.Items.Add(new SHTabItem
            {
                Header = SLoc.GetValue("BDHEnhancedControls_SettingsTab", "Settings"),
                Content = new ScrollViewer
                {
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                    Content = content
                }
            });
            tabs.Items.Add(new SHTabItem
            {
                Header = SLoc.GetValue("BDHEnhancedControls_PropertiesTab", "Properties"),
                Content = new ScrollViewer
                {
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                    Content = properties
                }
            });

            tabs.SelectedIndex = Math.Max(0, Math.Min(tabs.Items.Count - 1, _dynamicSettings.SelectedTabIndex));
            tabs.SelectionChanged += (sender, args) =>
            {
                if (args.OriginalSource == tabs && tabs.SelectedIndex >= 0)
                {
                    _dynamicSettings.SelectedTabIndex = tabs.SelectedIndex;
                    this.SaveCommonSettings("DynamicSettings", _dynamicSettings);
                }
            };

            var refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            EventHandler refresh = (sender, args) =>
            {
                lock (_hapticsLock)
                {
                    if (seenProfileVersion != _profileVersion)
                    {
                        buildSettings(null);
                    }

                    DeviceSettings settings = pluginManager?.GetPlugin<DevicePlugin>()?.Settings;
                    foreach (Action<DeviceSettings> update in settingsRefresh)
                    {
                        update(settings);
                    }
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
                SLoc.GetValue("BDHEnhancedControls_OfficialProperties", "Official BDH settings")));
            companion.Children.Add(CreateSectionHeading(
                SLoc.GetValue("BDHEnhancedControls_PluginProperties", "Plugin properties")));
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
                Text = SLoc.GetValue("BDHEnhancedControls_Unavailable", "Unavailable"),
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

                string prefix = nameof(BDHEnhancedControlsPlugin) + ".";
                var names = GetDisplayedPropertyNames(pluginManager.GetAllPropertiesNames(), prefix);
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
                        SLoc.GetValue("BDHEnhancedControls_PluginProperties", "Plugin properties")));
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
                        ? SLoc.GetValue("BDHEnhancedControls_Unavailable", "Unavailable")
                        : Convert.ToString(value, CultureInfo.CurrentCulture);
                }
            });
            return columns;
        }

        private static List<string> GetDisplayedPropertyNames(IEnumerable<string> propertyNames, string prefix)
        {
            var names = propertyNames.Where(name => name.StartsWith(prefix, StringComparison.Ordinal)).ToList();
            names.Sort(StringComparer.Ordinal);
            return names;
        }

        private static void AddPropertyRow(
            Panel parent, string name, Func<DeviceSettings, object> read, List<Action<DeviceSettings>> refreshValues)
        {
            TextBlock value = CreatePropertyRow(parent, name);
            refreshValues.Add(settings => value.Text = settings == null
                ? SLoc.GetValue("BDHEnhancedControls_Unavailable", "Unavailable")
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
                    "BDH Active Shifter – Enhanced Controls: unable to load the official BDH Active Shifter plugin: " + ex.Message);
                _activeShifterAssemblyAvailable = false;
            }

            if (!_activeShifterAssemblyAvailable)
            {
                SimHub.Logging.Current.Warn(
                    "BDH Active Shifter – Enhanced Controls: the official BDH Active Shifter plugin is unavailable. Install it and restart SimHub.");
                this.AttachDelegate(name: "BdhPluginAvailable", valueProvider: () => false);
                return;
            }

            InitActiveShifter(pluginManager);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void InitActiveShifter(PluginManager pluginManager)
        {
            MigrateLegacyCommonSettings();
            _dynamicSettings = this.ReadCommonSettings("DynamicSettings", () => new DynamicSettings());
            _dynamicSettings.EnsureDefaults();
            _formulaEngine = new NCalcEngineBase { UseCache = false };
            InitializeNativeProfiles();

            RegisterSettingProperty("BdhPluginAvailable", _ => true, false);
            RegisterSettingProperty("ShifterConnected", _ =>
            {
                DevicePlugin bdhPlugin = pluginManager.GetPlugin<DevicePlugin>();
                return bdhPlugin != null &&
                    bdhPlugin.DeviceController != null &&
                    bdhPlugin.DeviceController.IsConnected;
            }, false);
            RegisterParameterProperties("ClutchBitingPoint", "Clutch Biting Point",
                settings => settings.ClutchBitingPoint, setting => setting.DefaultValue, -1);
            RegisterParameterProperties("GrindingStrength", "Grinding Strength",
                settings => settings.GrindingStrength, setting => setting.DefaultValue, -1);
            RegisterParameterProperties("RetentionStrength", "Retention Strength",
                settings => settings.RetentionStrength, setting => setting.DefaultValue, -1);
            RegisterParameterProperties("UnengagedRevolutionsStrength", "Unengaged RPM Strength",
                settings => settings.UnengagedRevolutionsStrength, setting => setting.DefaultValue, -1);
            RegisterParameterProperties("EngagedRevolutionsStrength", "Engaged RPM Strength",
                settings => settings.EngagedRevolutionsStrength, setting => setting.DefaultValue, -1);
            RegisterParameterProperties("SpringStrength", "Spring Strength",
                settings => settings.SpringStrength, setting => setting.DefaultValue, -1);
            RegisterParameterProperties("Haptics", "Haptics",
                settings => settings.IsEnabled, setting => setting.DefaultBoolean, false);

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

            RegisterHapticsActions();

            RegisterAutoUpdateAction("Clutch Biting Point");
            RegisterAutoUpdateAction("Grinding Strength");
            RegisterAutoUpdateAction("Retention Strength");
            RegisterAutoUpdateAction("Unengaged RPM Strength");
            RegisterAutoUpdateAction("Engaged RPM Strength");
            RegisterAutoUpdateAction("Spring Strength");
            SimHub.Logging.Current.Info("BDH Active Shifter – Enhanced Controls prototype started.");
        }

        private int _profileVersion;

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
            DevicePlugin bdhPlugin = pluginManager.GetPlugin<DevicePlugin>();
            if (bdhPlugin == null || bdhPlugin.Settings == null)
            {
                lock (_hapticsLock)
                {
                    foreach (ConditionalValue setting in _dynamicSettings.Values.Values)
                    {
                        if (setting != null)
                        {
                            setting.ActiveCondition = null;
                        }
                    }
                }
                return;
            }

            bool shouldSend = false;
            long sendVersion = 0;
            lock (_hapticsLock)
            {
                bool changed = UpdateDynamicSettings(bdhPlugin.Settings);
                if (changed)
                {
                    _dynamicSendPending = true;
                    _dynamicSendVersion++;
                }
                if (_dynamicSendPending && DateTime.UtcNow >= _nextDynamicSendAttempt)
                {
                    shouldSend = true;
                    sendVersion = _dynamicSendVersion;
                    _nextDynamicSendAttempt = DateTime.UtcNow.AddSeconds(1);
                }
            }

            if (!shouldSend)
            {
                return;
            }

            bool sent = SendSettings(bdhPlugin, "dynamic settings");
            lock (_hapticsLock)
            {
                if (sent)
                {
                    if (_dynamicSendVersion == sendVersion)
                    {
                        _dynamicSendPending = false;
                    }
                }
                else
                {
                    _nextDynamicSendAttempt = DateTime.UtcNow.AddSeconds(1);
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
            SaveNativeProfiles();
            if (_nativeProfiles != null)
            {
                _nativeProfiles.CurrentProfileChanged -= NativeProfileChanged;
                _nativeProfiles.SettingsChanged -= NativeProfileSettingsChanged;
            }
            this.SaveCommonSettings("DynamicSettings", _dynamicSettings);
        }

        private void AddNumericSection(
            Panel parent,
            List<Action<DeviceSettings>> refreshValues,
            string actionName,
            string localizationKey,
            Func<DeviceSettings, int> readCurrent)
        {
            string title = SLoc.GetValue("BDHEnhancedControls_" + localizationKey, actionName);
            var bindingPanel = new StackPanel();
            AddEditor(bindingPanel, "Increase " + actionName,
                string.Format(SLoc.GetValue("BDHEnhancedControls_Increase", "Increase {0}"), title));
            AddEditor(bindingPanel, "Decrease " + actionName,
                string.Format(SLoc.GetValue("BDHEnhancedControls_Decrease", "Decrease {0}"), title));
            AddEditor(bindingPanel, "Toggle Dynamic " + actionName,
                string.Format(SLoc.GetValue("BDHEnhancedControls_ToggleDynamic", "Toggle dynamic mode for {0}"), title));
            AddDynamicEditor(parent, actionName, title, false, settings => readCurrent(settings), true, refreshValues, bindingPanel);
        }

        private const string BlockDragFormat = "BDHEnhancedControls.Block";

        private void AttachBlockDragDrop(Panel parent, Border block, FrameworkElement handle)
        {
            Point dragStart = new Point();
            handle.PreviewMouseLeftButtonDown += (sender, args) =>
            {
                dragStart = args.GetPosition(handle);
                handle.CaptureMouse();
                args.Handled = true;
            };
            handle.PreviewMouseMove += (sender, args) =>
            {
                if (!handle.IsMouseCaptured || args.LeftButton != MouseButtonState.Pressed)
                {
                    return;
                }

                Point position = args.GetPosition(handle);
                if (Math.Abs(position.X - dragStart.X) < SystemParameters.MinimumHorizontalDragDistance &&
                    Math.Abs(position.Y - dragStart.Y) < SystemParameters.MinimumVerticalDragDistance)
                {
                    return;
                }

                handle.ReleaseMouseCapture();
                DragDrop.DoDragDrop(handle, new DataObject(BlockDragFormat, block), DragDropEffects.Move);
                args.Handled = true;
            };
            handle.PreviewMouseLeftButtonUp += (sender, args) => handle.ReleaseMouseCapture();

            block.PreviewDragOver += (sender, args) =>
            {
                if (!args.Data.GetDataPresent(BlockDragFormat))
                {
                    return;
                }

                var source = args.Data.GetData(BlockDragFormat, false) as Border;
                bool valid = source != null && parent.Children.Contains(source) && source != block;
                args.Effects = valid ? DragDropEffects.Move : DragDropEffects.None;
                block.BorderBrush = valid ? Brushes.DodgerBlue : null;
                block.BorderThickness = valid ? new Thickness(0, 3, 0, 0) : new Thickness(0);
                if (valid && args.GetPosition(block).Y >= block.ActualHeight / 2)
                {
                    block.BorderThickness = new Thickness(0, 0, 0, 3);
                }
                args.Handled = true;
            };
            block.DragLeave += (sender, args) => block.BorderThickness = new Thickness(0);
            block.PreviewDrop += (sender, args) =>
            {
                if (!args.Data.GetDataPresent(BlockDragFormat))
                {
                    return;
                }

                block.BorderThickness = new Thickness(0);
                var source = args.Data.GetData(BlockDragFormat, false) as Border;
                args.Handled = true;
                if (source == null || source == block || !parent.Children.Contains(source))
                {
                    args.Effects = DragDropEffects.None;
                    return;
                }

                bool after = args.GetPosition(block).Y >= block.ActualHeight / 2;
                parent.Children.Remove(source);
                int index = parent.Children.IndexOf(block) + (after ? 1 : 0);
                parent.Children.Insert(index, source);
                lock (_hapticsLock)
                {
                    _dynamicSettings.BlockOrder = parent.Children.OfType<Border>()
                        .Select(child => child.Tag as string)
                        .Where(tag => tag != null)
                        .ToList();
                }
                this.SaveCommonSettings("DynamicSettings", _dynamicSettings);
                args.Effects = DragDropEffects.Move;
            };
        }

        private void ApplyBlockOrder(Panel parent)
        {
            List<string> order = _dynamicSettings.BlockOrder;
            if (order == null || order.Count == 0)
            {
                return;
            }

            var blocks = parent.Children.OfType<Border>().Where(child => child.Tag is string).ToList();
            var ordered = blocks.OrderBy(child =>
            {
                int index = order.IndexOf((string)child.Tag);
                return index < 0 ? int.MaxValue : index;
            }).ToList();
            foreach (Border child in blocks)
            {
                parent.Children.Remove(child);
            }
            foreach (Border child in ordered)
            {
                parent.Children.Add(child);
            }
        }

        private void AddHapticsSection(Panel parent, List<Action<DeviceSettings>> refreshValues)
        {
            string hapticsTitle = SLoc.GetValue("BDHEnhancedControls_HapticsLabel", "Haptics");
            var hapticsBindings = new StackPanel();

            AddEditor(hapticsBindings, "Enable Haptics",
                string.Format(SLoc.GetValue("BDHEnhancedControls_Enable", "Enable {0}"),
                    SLoc.GetValue("BDHEnhancedControls_HapticsLabel", "Haptics")));
            AddEditor(hapticsBindings, "Disable Haptics",
                string.Format(SLoc.GetValue("BDHEnhancedControls_Disable", "Disable {0}"),
                    SLoc.GetValue("BDHEnhancedControls_HapticsLabel", "Haptics")));
            AddEditor(hapticsBindings, "Toggle Haptics",
                string.Format(SLoc.GetValue("BDHEnhancedControls_Toggle", "Toggle {0}"),
                    SLoc.GetValue("BDHEnhancedControls_HapticsLabel", "Haptics")));
            AddEditor(hapticsBindings, "Toggle Dynamic Haptics",
                string.Format(SLoc.GetValue("BDHEnhancedControls_ToggleDynamic", "Toggle dynamic {0}"),
                    SLoc.GetValue("BDHEnhancedControls_HapticsLabel", "Haptics")));
            
            AddDynamicEditor(parent, "Haptics", hapticsTitle,
                true, settings => settings.IsEnabled, true, refreshValues, hapticsBindings);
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

        private void AddDynamicEditor(
            Panel parent,
            string name,
            string title,
            bool isBoolean,
            Func<DeviceSettings, object> readCurrent,
            bool requiresDevice,
            List<Action<DeviceSettings>> refreshValues,
            Panel bindings)
        {
            ConditionalValue setting = _dynamicSettings.Values[name];

            var layout = new Grid();
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var heading = CreateSectionHeading(title);
            var header = new Grid();
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(140) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(66) });
            var expand = new SHExpander
            {
                Header = string.Empty,
                Width = 28,
                Height = 19,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                HeaderPadding = new Thickness(0),
                ToggleButtonMargin = new Thickness(0),
                ExpanderMargin = new Thickness(0),
                ExpandedBottomSpacer = 0,
                ToolTip = SLoc.GetValue("BDHEnhancedControls_ExpandBlock", "Expand or collapse")
            };
            expand.SetBinding(Expander.IsExpandedProperty, new Binding("IsExpanded")
            {
                Source = setting,
                Mode = BindingMode.TwoWay
            });
            System.Windows.Automation.AutomationProperties.SetName(expand, title + " - " +
                SLoc.GetValue("BDHEnhancedControls_ExpandBlock", "Expand or collapse"));
            Grid.SetColumn(expand, 3);
            header.Children.Add(expand);
            heading.Margin = new Thickness(0, 0, 12, 0);
            heading.VerticalAlignment = VerticalAlignment.Center;
            heading.Background = Brushes.Transparent;
            heading.MouseLeftButtonDown += (sender, args) =>
            {
                if (args.ClickCount == 2)
                {
                    expand.IsExpanded = !expand.IsExpanded;
                    args.Handled = true;
                }
            };
            var blockHandle = new TextBlock
            {
                Text = "⠿",
                FontSize = 20,
                Cursor = Cursors.SizeAll,
                Background = Brushes.Transparent,
                Margin = new Thickness(0, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = SLoc.GetValue("BDHEnhancedControls_ReorderBlock", "Drag to reorder this block")
            };
            System.Windows.Automation.AutomationProperties.SetName(blockHandle,
                title + " - " + SLoc.GetValue("BDHEnhancedControls_ReorderBlock", "Drag to reorder this block"));
            var titlePanel = new DockPanel { LastChildFill = true };
            DockPanel.SetDock(blockHandle, Dock.Left);
            titlePanel.Children.Add(blockHandle);
            titlePanel.Children.Add(heading);
            header.Children.Add(titlePanel);
            layout.Children.Add(header);

            var details = new Grid { Margin = new Thickness(0, 12, 0, 0) };
            details.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            details.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3, GridUnitType.Star) });
            details.SetBinding(UIElement.VisibilityProperty, new Binding("IsExpanded")
            {
                Source = expand,
                Converter = new BooleanToVisibilityConverter()
            });
            Grid.SetRow(details, 1);
            layout.Children.Add(details);
            var dynamicDetails = new StackPanel();
            Grid.SetColumn(dynamicDetails, 1);
            details.Children.Add(dynamicDetails);
            var bindingSection = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(40, 40, 40)),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(12),
                Margin = new Thickness(0, 0, 16, 0),
                VerticalAlignment = VerticalAlignment.Top,
                Child = bindings
            };
            details.Children.Add(bindingSection);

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
                        SetAutoUpdate(PluginManager, name, !setting.AutoUpdateEnabled);
                    }
                },
                refreshState: out Action<bool> refreshToggle);
            refreshValues.Add(settings => refreshToggle(setting.AutoUpdateEnabled));
            
            toggleSwitch.ToolTip = SLoc.GetValue("BDHEnhancedControls_AutoUpdate", "Auto-Update");
            System.Windows.Automation.AutomationProperties.SetName(toggleSwitch,
                title + " - " + SLoc.GetValue("BDHEnhancedControls_AutoUpdate", "Auto-Update"));
            autoUpdatePanel.Children.Add(toggleSwitch);
            autoUpdatePanel.Margin = new Thickness(12, 0, 0, 0);
            autoUpdatePanel.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(autoUpdatePanel, 4);
            header.Children.Add(autoUpdatePanel);
            
            var conditionActions = new Grid { Margin = new Thickness(0, 4, 0, 0) };
            conditionActions.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            conditionActions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            conditionActions.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var fallbackLabel = new TextBlock
            {
                Text = SLoc.GetValue("BDHEnhancedControls_FallbackValue", "Fallback value"),
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(12, 0, 8, 0)
            };
            Grid.SetColumn(fallbackLabel, 1);
            conditionActions.Children.Add(fallbackLabel);
            
            if (isBoolean)
            {
                var defaultCheckBox = new CheckBox
                {
                    Content = setting.DefaultBoolean
                        ? SLoc.GetValue("BDHEnhancedControls_Enabled", "Enabled")
                        : SLoc.GetValue("BDHEnhancedControls_Disabled", "Disabled"),
                    IsChecked = setting.DefaultBoolean,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Center
                };
                defaultCheckBox.Checked += (sender, args) =>
                {
                    lock (_hapticsLock)
                    {
                        setting.DefaultBoolean = true;
                        defaultCheckBox.Content = SLoc.GetValue("BDHEnhancedControls_Enabled", "Enabled");
                    }
                };
                defaultCheckBox.Unchecked += (sender, args) =>
                {
                    lock (_hapticsLock)
                    {
                        setting.DefaultBoolean = false;
                        defaultCheckBox.Content = SLoc.GetValue("BDHEnhancedControls_Disabled", "Disabled");
                    }
                };
                Grid.SetColumn(defaultCheckBox, 2);
                conditionActions.Children.Add(defaultCheckBox);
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
                var fallbackInput = new NumericUpDown
                {
                    Width = 140,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Center,
                    Minimum = MinimumSetting,
                    Maximum = MaximumSetting,
                    Interval = 1,
                    StringFormat = "F0",
                    Value = Clamp(setting.DefaultValue)
                };
                System.Windows.Automation.AutomationProperties.SetName(fallbackInput,
                    title + " - " + SLoc.GetValue("BDHEnhancedControls_FallbackValue", "Fallback value"));
                bool updatingFallback = false;
                fallbackInput.ValueChanged += (sender, args) =>
                {
                    if (!updatingFallback && args.NewValue.HasValue)
                    {
                        int value = Clamp((int)Math.Round(args.NewValue.Value, MidpointRounding.AwayFromZero));
                        lock (_hapticsLock) { setting.DefaultValue = value; }
                        if (fallbackInput.Value != value)
                        {
                            updatingFallback = true;
                            try { fallbackInput.Value = value; }
                            finally { updatingFallback = false; }
                        }
                    }
                };
                refreshValues.Add(settings =>
                {
                    if (!fallbackInput.IsKeyboardFocusWithin && fallbackInput.Value != setting.DefaultValue)
                    {
                        updatingFallback = true;
                        try { fallbackInput.Value = Clamp(setting.DefaultValue); }
                        finally { updatingFallback = false; }
                    }
                });
                Grid.SetColumn(fallbackInput, 2);
                conditionActions.Children.Add(fallbackInput);
            }
            
            if (isBoolean)
            {
                Func<DeviceSettings, bool> toggleValue = settings => settings != null && settings.IsEnabled;
                var valueToggle = CreateToggleSwitch(
                    readState: () =>
                    {
                        lock (_hapticsLock)
                        {
                            return toggleValue(PluginManager?.GetPlugin<DevicePlugin>()?.Settings);
                        }
                    },
                    onToggle: () =>
                    {
                        lock (_hapticsLock)
                        {
                            if (!setting.AutoUpdateEnabled)
                            {
                                ToggleHaptics(PluginManager?.GetPlugin<DevicePlugin>()?.Settings);
                            }
                        }
                    },
                    refreshState: out Action<bool> refreshValueToggle);
                valueToggle.ToolTip = string.Format(SLoc.GetValue("BDHEnhancedControls_Toggle", "Toggle {0}"),
                                                    SLoc.GetValue("BDHEnhancedControls_HapticsLabel", "Haptics"));
                valueToggle.IsEnabled = !setting.AutoUpdateEnabled && PluginManager?.GetPlugin<DevicePlugin>()?.Settings != null;
                valueToggle.Opacity = valueToggle.IsEnabled ? 1 : 0.5;
                System.Windows.Automation.AutomationProperties.SetName(valueToggle,
                    title + " - " + string.Format(SLoc.GetValue("BDHEnhancedControls_Toggle", "Toggle {0}"),
                                                  SLoc.GetValue("BDHEnhancedControls_HapticsLabel", "Haptics")));
                Grid.SetColumn(valueToggle, 1);
                valueToggle.HorizontalAlignment = HorizontalAlignment.Right;
                valueToggle.Margin = new Thickness(0, 0, 12, 0);
                header.Children.Add(valueToggle);
                refreshValues.Add(settings =>
                {
                    valueToggle.IsEnabled = !setting.AutoUpdateEnabled && settings != null;
                    valueToggle.Opacity = valueToggle.IsEnabled ? 1 : 0.5;
                    refreshValueToggle(toggleValue(settings));
                });

                var currentValue = new TextBlock
                {
                    Text = SLoc.GetValue("BDHEnhancedControls_Unavailable", "Unavailable"),
                    TextWrapping = TextWrapping.Wrap,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(currentValue, 2);
                header.Children.Add(currentValue);
                refreshValues.Add(settings =>
                {
                    if (requiresDevice && settings == null)
                    {
                        currentValue.Text = SLoc.GetValue("BDHEnhancedControls_Unavailable", "Unavailable");
                        return;
                    }

                    object value = readCurrent(settings);
                    currentValue.Text = ((bool)value
                        ? SLoc.GetValue("BDHEnhancedControls_Enabled", "Enabled")
                        : SLoc.GetValue("BDHEnhancedControls_Disabled", "Disabled"));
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
                    ToolTip = SLoc.GetValue("BDHEnhancedControls_CurrentValue", "Current value")
                };
                System.Windows.Automation.AutomationProperties.SetName(slider,
                    title + " - " + SLoc.GetValue("BDHEnhancedControls_CurrentValue", "Current value"));
                Grid.SetColumn(slider, 1);
                header.Children.Add(slider);

                var currentInput = new NumericUpDown
                {
                    Width = 140,
                    VerticalAlignment = VerticalAlignment.Center,
                    Minimum = MinimumSetting,
                    Maximum = MaximumSetting,
                    Interval = AdjustmentStep,
                    StringFormat = "F0",
                    Value = 0,
                    IsEnabled = !setting.AutoUpdateEnabled
                };
                System.Windows.Automation.AutomationProperties.SetName(currentInput,
                    title + " - " + SLoc.GetValue("BDHEnhancedControls_CurrentValue", "Current value"));

                bool updatingCurrentControls = false;
                Action<int> setManualValue = value =>
                {
                    int clampedValue;
                    lock (_hapticsLock)
                    {
                        if (setting.AutoUpdateEnabled)
                        {
                            return;
                        }

                        clampedValue = Clamp(value);
                        setting.OverrideValue = clampedValue;
                        updatingCurrentControls = true;
                        try
                        {
                            currentInput.Value = clampedValue;
                            slider.Value = clampedValue;
                        }
                        finally
                        {
                            updatingCurrentControls = false;
                        }
                    }
                    SendSettingToOfficialPlugin(name, clampedValue);
                };

                currentInput.ValueChanged += (sender, args) =>
                {
                    if (!updatingCurrentControls && args.NewValue.HasValue)
                    {
                        setManualValue((int)Math.Round(args.NewValue.Value, MidpointRounding.AwayFromZero));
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
                    currentInput.IsEnabled = !setting.AutoUpdateEnabled;
                    slider.IsEnabled = !setting.AutoUpdateEnabled;

                    updatingCurrentControls = true;
                    try
                    {
                        if (requiresDevice && settings == null)
                        {
                            currentInput.Value = 0;
                            slider.Value = 0;
                            return;
                        }

                        int value = Convert.ToInt32(readCurrent(settings), CultureInfo.CurrentCulture);
                        if (!currentInput.IsKeyboardFocusWithin && currentInput.Value != Clamp(value))
                        {
                            currentInput.Value = Clamp(value);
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
                
                Grid.SetColumn(currentInput, 2);
                header.Children.Add(currentInput);
            }

            var conditionsSection = new StackPanel();
            dynamicDetails.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(12),
                Child = conditionsSection
            });
            var block = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(48, 48, 48)),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(12),
                Margin = new Thickness(0, 0, 0, 12),
                Child = layout,
                Tag = name,
                AllowDrop = true
            };
            AttachBlockDragDrop(parent, block, blockHandle);
            parent.Children.Add(block);

            setting.MigrateLegacyConditions();
            var blockToolbar = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 0, 0, 8)
            };
            var addReturnButton = new SHButtonSecondary
            {
                Content = SLoc.GetValue("BDHEnhancedControls_AddReturnValue", "Add return value"),
                Tag = ConditionAddButtonTag,
                Height = 30,
                Margin = new Thickness(0, 0, 8, 0),
                Padding = new Thickness(8, 4, 8, 4)
            };
            var addConditionalButton = new SHButtonSecondary
            {
                Content = SLoc.GetValue("BDHEnhancedControls_AddConditionalBlock", "Add conditional block"),
                Tag = ConditionAddButtonTag,
                Height = 30,
                Padding = new Thickness(8, 4, 8, 4)
            };
            var blocksPanel = new StackPanel
            {
                Background = Brushes.Transparent,
                MinHeight = 32
            };
            foreach (ConditionBlock blockItem in setting.Blocks ?? new List<ConditionBlock>())
            {
                AddConditionBlockEditor(blocksPanel, name, setting, setting.Blocks, blockItem, isBoolean);
            }
            var blocksZone = CreateConditionDropZone(blocksPanel);
            AttachConditionBlockPanelDrop(blocksPanel, blocksZone, setting, setting.Blocks);

            addReturnButton.Click += (sender, args) =>
            {
                var leaf = new ConditionBlock
                {
                    Kind = ConditionBlockKind.ReturnValue,
                    Name = SLoc.GetValue("BDHEnhancedControls_ReturnValue", "Return value"),
                    ReturnMode = ReturnValueMode.Fixed,
                    FixedValue = setting.DefaultValue,
                    FixedBoolean = setting.DefaultBoolean
                };
                AddBlockAtSelection(setting, name, isBoolean, blocksPanel, leaf);
            };
            addConditionalButton.Click += (sender, args) =>
            {
                var group = new ConditionBlock
                {
                    Kind = ConditionBlockKind.Conditional,
                    Name = SLoc.GetValue("BDHEnhancedControls_ConditionalBlock", "Conditional block"),
                    ConditionFormula = new ExpressionValue("", Interpreter.NCalc)
                };
                AddBlockAtSelection(setting, name, isBoolean, blocksPanel, group);
            };
            blockToolbar.Children.Add(addReturnButton);
            blockToolbar.Children.Add(addConditionalButton);

            conditionsSection.Children.Add(blockToolbar);
            conditionsSection.Children.Add(blocksZone);
            conditionsSection.Children.Add(conditionActions);
        }

        private void SelectConditionBlock(ConditionalValue setting, List<ConditionBlock> siblings,
            Panel panel, ConditionBlock block, Border border)
        {
            ClearConditionBlockSelection();
            _selectedBlockSetting = setting;
            _selectedBlockSiblings = siblings;
            _selectedBlockPanel = panel;
            _selectedBlock = block;
            _selectedBlockBorder = border;
            _selectedBlockBackground = border.Background;
            Brush accent = GetSimHubAccentBrush();
            border.BorderBrush = accent;
            Brush selectedBackground = accent.CloneCurrentValue();
            selectedBackground.Opacity = 0.5;
            border.Background = selectedBackground;
        }

        private void ClearConditionBlockSelection()
        {
            if (_selectedBlockBorder != null)
            {
                _selectedBlockBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(82, 82, 82));
                _selectedBlockBorder.Background = _selectedBlockBackground;
            }
            _selectedBlock = null;
            _selectedBlockSetting = null;
            _selectedBlockSiblings = null;
            _selectedBlockPanel = null;
            _selectedBlockBorder = null;
            _selectedBlockBackground = null;
        }

        private void AttachConditionSelectionDismissal(UIElement root)
        {
            root.AddHandler(Mouse.PreviewMouseDownEvent, new MouseButtonEventHandler((sender, args) =>
            {
                if (_selectedBlock == null || args.ChangedButton != MouseButton.Left)
                {
                    return;
                }

                DependencyObject source = args.OriginalSource as DependencyObject;
                while (source != null)
                {
                    if (source is Border card && card.DataContext is ConditionBlockDragPayload)
                    {
                        return;
                    }
                    if (source is FrameworkElement element && ReferenceEquals(element.Tag, ConditionAddButtonTag))
                    {
                        return;
                    }
                    if (source is System.Windows.Media.Visual || source is System.Windows.Media.Media3D.Visual3D)
                    {
                        source = VisualTreeHelper.GetParent(source);
                    }
                    else if (source is FrameworkContentElement content)
                    {
                        source = content.Parent;
                    }
                    else
                    {
                        break;
                    }
                }
                ClearConditionBlockSelection();
            }), true);
        }

        private static ExpressionValue CloneExpression(ExpressionValue expression)
        {
            return expression == null
                ? new ExpressionValue("true", Interpreter.NCalc)
                : new ExpressionValue(expression.Expression, expression.Interpreter);
        }

        private static ConditionBlock CloneConditionBlock(ConditionBlock source)
        {
            if (source == null)
            {
                return new ConditionBlock();
            }
            return new ConditionBlock
            {
                Kind = source.Kind,
                Name = source.Name,
                Enabled = source.Enabled,
                IsExpanded = source.IsExpanded,
                ConditionFormula = CloneExpression(source.ConditionFormula),
                ReturnMode = source.ReturnMode,
                FixedValue = source.FixedValue,
                FixedBoolean = source.FixedBoolean,
                ReturnFormula = CloneExpression(source.ReturnFormula),
                Children = (source.Children ?? new List<ConditionBlock>())
                    .Where(child => child != null).Select(CloneConditionBlock).ToList()
            };
        }

        private void AddBlockAtSelection(ConditionalValue setting, string settingName,
            bool isBoolean, Panel rootPanel, ConditionBlock block)
        {
            Panel targetPanel = rootPanel;
            List<ConditionBlock> targetSiblings = setting.Blocks;
            int insertIndex = targetSiblings.Count;

            if (ReferenceEquals(_selectedBlockSetting, setting) && _selectedBlock != null)
            {
                if (_selectedBlock.Kind == ConditionBlockKind.Conditional)
                {
                    targetSiblings = _selectedBlock.Children;
                    if (_blockChildrenPanels.TryGetValue(_selectedBlock, out Panel childrenPanel))
                    {
                        targetPanel = childrenPanel;
                    }
                    insertIndex = targetSiblings.Count;
                }
                else if (_selectedBlockSiblings != null && _selectedBlockPanel != null)
                {
                    targetPanel = _selectedBlockPanel;
                    targetSiblings = _selectedBlockSiblings;
                    int selectedIndex = targetSiblings.IndexOf(_selectedBlock);
                    insertIndex = selectedIndex < 0 ? targetSiblings.Count : selectedIndex + 1;
                }
            }

            if (targetSiblings == null)
            {
                targetSiblings = new List<ConditionBlock>();
                setting.Blocks = targetSiblings;
            }
            insertIndex = Math.Max(0, Math.Min(insertIndex, targetSiblings.Count));
            targetSiblings.Insert(insertIndex, block);
            AddConditionBlockEditor(targetPanel, settingName, setting, targetSiblings, block, isBoolean);
            if (_selectedBlockBorder != null && !ReferenceEquals(targetSiblings, _selectedBlock.Children))
            {
                MoveLastVisualChildAfter(targetPanel, _selectedBlockBorder);
            }
            RefreshConditionBlockStates(targetPanel, targetSiblings);
        }

        private void AddConditionBlockAtSelection(ConditionalValue setting, string settingName,
            bool isBoolean, Panel rootPanel, ConditionBlock block)
        {
            Panel targetPanel = rootPanel;
            List<ConditionBlock> targetSiblings = setting.Blocks;
            ConditionBlock targetParent = null;
            int insertIndex = targetSiblings.Count;

            if (ReferenceEquals(_selectedBlockSetting, setting) && _selectedBlock != null)
            {
                if (_selectedBlock.Kind == ConditionBlockKind.Conditional)
                {
                    targetParent = _selectedBlock;
                    targetPanel = _blockChildrenPanels.TryGetValue(targetParent, out Panel childPanel)
                        ? childPanel
                        : rootPanel;
                    targetSiblings = targetParent.Children;
                    insertIndex = targetSiblings.Count;
                }
                else if (_selectedBlockSiblings != null && _selectedBlockPanel != null)
                {
                    targetPanel = _selectedBlockPanel;
                    targetSiblings = _selectedBlockSiblings;
                    int selectedIndex = targetSiblings.IndexOf(_selectedBlock);
                    insertIndex = selectedIndex < 0 ? targetSiblings.Count : selectedIndex + 1;
                }
            }

            if (targetSiblings == null)
            {
                targetSiblings = new List<ConditionBlock>();
                if (targetParent != null)
                {
                    targetParent.Children = targetSiblings;
                }
                else
                {
                    setting.Blocks = targetSiblings;
                }
            }

            insertIndex = Math.Max(0, Math.Min(insertIndex, targetSiblings.Count));
            targetSiblings.Insert(insertIndex, block);
            AddConditionBlockEditor(targetPanel, settingName, setting, targetSiblings, block, isBoolean);

            if (_selectedBlockBorder != null && targetParent == null)
            {
                MoveLastVisualChildAfter(targetPanel, _selectedBlockBorder);
            }
            RefreshConditionBlockStates(targetPanel, targetSiblings);
        }

        private static void MoveLastVisualChildAfter(Panel panel, UIElement reference)
        {
            if (panel == null || reference == null || panel.Children.Count < 2)
            {
                return;
            }
            int lastIndex = panel.Children.Count - 1;
            UIElement child = panel.Children[lastIndex];
            panel.Children.RemoveAt(lastIndex);
            int referenceIndex = panel.Children.IndexOf(reference);
            panel.Children.Insert(referenceIndex < 0 ? panel.Children.Count : referenceIndex + 1, child);
        }

        private static void RefreshConditionBlockStates(Panel panel, IList<ConditionBlock> siblings)
        {
            if (panel == null || siblings == null)
            {
                return;
            }

            bool afterReturn = false;
            foreach (ConditionBlock sibling in siblings)
            {
                if (sibling == null)
                {
                    continue;
                }

                Border card = panel.Children.OfType<Border>()
                    .FirstOrDefault(candidate => ReferenceEquals(candidate.Tag, sibling));
                if (card != null)
                {
                    card.Opacity = sibling.Enabled && !afterReturn ? 1.0 : 0.48;
                }

                if (!afterReturn && sibling.Enabled && sibling.Kind == ConditionBlockKind.ReturnValue)
                {
                    afterReturn = true;
                }
            }
        }

        private void AddConditionBlockEditor(Panel parent, string settingName, ConditionalValue setting,
            List<ConditionBlock> siblings, ConditionBlock block, bool isBoolean)
        {
            if (parent == null || siblings == null || block == null)
            {
                return;
            }

            var card = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(46, 46, 46)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(82, 82, 82)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(6),
                Margin = new Thickness(0, 0, 0, 6),
                Tag = block,
                AllowDrop = true
            };
            var dragContext = new ConditionBlockDragPayload(block, siblings, parent, card, setting);
            card.DataContext = dragContext;

            var root = new StackPanel();
            var title = new Grid { MinHeight = 28 };
            title.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
            title.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 72 });
            title.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            title.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(26) });
            title.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var handle = new TextBlock
            {
                Text = "⠿",
                FontSize = 14,
                Cursor = Cursors.SizeAll,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = SLoc.GetValue("BDHEnhancedControls_ReorderBlock", "Drag to reorder this block")
            };
            Point dragStart = new Point();
            handle.PreviewMouseLeftButtonDown += (sender, args) =>
            {
                dragStart = args.GetPosition(handle);
                handle.CaptureMouse();
                args.Handled = true;
            };
            handle.PreviewMouseMove += (sender, args) =>
            {
                if (!handle.IsMouseCaptured || args.LeftButton != MouseButtonState.Pressed)
                {
                    return;
                }
                Point point = args.GetPosition(handle);
                if (Math.Abs(point.X - dragStart.X) < SystemParameters.MinimumHorizontalDragDistance &&
                    Math.Abs(point.Y - dragStart.Y) < SystemParameters.MinimumVerticalDragDistance)
                {
                    return;
                }
                handle.ReleaseMouseCapture();
                string token = RegisterConditionBlockPayload(dragContext);
                var data = new DataObject();
                data.SetData(DataFormats.StringFormat, token, false);
                try
                {
                    DragDrop.DoDragDrop(handle, data, DragDropEffects.Move);
                }
                finally
                {
                    ReleaseConditionBlockPayload(token);
                    ClearConditionDropMarker();
                }
                args.Handled = true;
            };
            handle.PreviewMouseLeftButtonUp += (sender, args) => handle.ReleaseMouseCapture();
            Grid.SetColumn(handle, 0);
            title.Children.Add(handle);

            card.Opacity = block.Enabled ? 1.0 : 0.48;
            var enabled = new SHToggleCheckbox
            {
                IsChecked = block.Enabled,
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = SLoc.GetValue("BDHEnhancedControls_BlockEnabled", "Block enabled")
            };
            enabled.Checked += (sender, args) =>
            {
                block.Enabled = true;
                RefreshConditionBlockStates(dragContext.SourcePanel, dragContext.SourceSiblings);
            };
            enabled.Unchecked += (sender, args) =>
            {
                block.Enabled = false;
                RefreshConditionBlockStates(dragContext.SourcePanel, dragContext.SourceSiblings);
            };
            Grid.SetColumn(enabled, 4);
            title.Children.Add(enabled);

            var titleText = new TextBlock
            {
                Text = block.Name,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            var nameEditor = new TextBox
            {
                Text = block.Name,
                Visibility = Visibility.Collapsed,
                VerticalAlignment = VerticalAlignment.Center
            };
            titleText.FontSize = 12;
            titleText.Margin = new Thickness(2, 0, 4, 0);
            nameEditor.FontSize = 12;
            nameEditor.Height = 24;
            Action beginRename = () =>
            {
                nameEditor.Text = block.Name;
                titleText.Visibility = Visibility.Collapsed;
                nameEditor.Visibility = Visibility.Visible;
                nameEditor.Focus();
                nameEditor.SelectAll();
            };
            Action<bool> endRename = accept =>
            {
                if (nameEditor.Visibility != Visibility.Visible)
                {
                    return;
                }
                if (accept)
                {
                    block.Name = nameEditor.Text;
                    titleText.Text = block.Name;
                }
                else
                {
                    nameEditor.Text = block.Name;
                }
                nameEditor.Visibility = Visibility.Collapsed;
                titleText.Visibility = Visibility.Visible;
            };
            titleText.MouseLeftButtonDown += (sender, args) =>
            {
                if (args.ClickCount == 2)
                {
                    beginRename();
                    args.Handled = true;
                }
            };
            Grid.SetColumn(titleText, 1);
            Grid.SetColumn(nameEditor, 1);
            title.Children.Add(titleText);
            title.Children.Add(nameEditor);

            var actions = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Visibility = Visibility.Collapsed,
                VerticalAlignment = VerticalAlignment.Center
            };
            var rename = new SHButtonChromeless
            {
                Content = new SHMaterialIconContentControl { Kind = PackIconMaterialKind.PencilOutline, IconSize = 14 },
                ToolTip = SLoc.GetValue("BDHEnhancedControls_Rename", "Rename")
            };
            rename.Click += (sender, args) => beginRename();
            nameEditor.PreviewKeyDown += (sender, args) =>
            {
                if (args.Key == Key.Enter || args.Key == Key.Escape)
                {
                    endRename(args.Key == Key.Enter);
                    args.Handled = true;
                }
            };
            nameEditor.LostKeyboardFocus += (sender, args) => endRename(true);

            var duplicate = new SHButtonChromeless
            {
                Content = new SHMaterialIconContentControl { Kind = PackIconMaterialKind.ContentDuplicate, IconSize = 14 },
                ToolTip = SLoc.GetValue("BDHEnhancedControls_Duplicate", "Duplicate")
            };
            duplicate.Click += (sender, args) =>
            {
                Panel currentPanel = dragContext.SourcePanel;
                List<ConditionBlock> currentSiblings = dragContext.SourceSiblings;
                var copy = CloneConditionBlock(block);
                copy.Name = block.Name + " copy";
                int index = currentSiblings.IndexOf(block);
                currentSiblings.Insert(index < 0 ? currentSiblings.Count : index + 1, copy);
                AddConditionBlockEditor(currentPanel, settingName, setting, currentSiblings, copy, isBoolean);
                MoveLastVisualChildAfter(currentPanel, card);
                RefreshConditionBlockStates(currentPanel, currentSiblings);
            };

            var delete = new SHButtonChromeless
            {
                Content = new SHMaterialIconContentControl { Kind = PackIconMaterialKind.DeleteOutline, IconSize = 14 },
                ToolTip = SLoc.GetValue("BDHEnhancedControls_Delete", "Delete")
            };
            delete.Click += (sender, args) =>
            {
                Panel currentPanel = dragContext.SourcePanel;
                List<ConditionBlock> currentSiblings = dragContext.SourceSiblings;
                currentSiblings.Remove(block);
                _blockChildrenPanels.Remove(block);
                currentPanel.Children.Remove(card);
                RefreshConditionBlockStates(currentPanel, currentSiblings);
                if (ReferenceEquals(_selectedBlock, block))
                {
                    ClearConditionBlockSelection();
                }
            };

            actions.Children.Add(rename);
            actions.Children.Add(duplicate);
            actions.Children.Add(delete);
            Grid.SetColumn(actions, 2);
            title.Children.Add(actions);

            SHExpander expander = null;
            if (block.Kind == ConditionBlockKind.Conditional)
            {
                expander = new SHExpander
                {
                    Header = string.Empty,
                    Width = 24,
                    Height = 18,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Center,
                    HeaderPadding = new Thickness(0),
                    ToggleButtonMargin = new Thickness(0),
                    ExpanderMargin = new Thickness(0),
                    ExpandedBottomSpacer = 0
                };
                expander.SetBinding(Expander.IsExpandedProperty, new Binding("IsExpanded")
                {
                    Source = block,
                    Mode = BindingMode.TwoWay
                });
                Grid.SetColumn(expander, 3);
                title.Children.Add(expander);
            }

            title.MouseEnter += (sender, args) => actions.Visibility = Visibility.Visible;
            title.MouseLeave += (sender, args) => actions.Visibility = Visibility.Collapsed;
            root.Children.Add(title);

            var formulaArea = new Grid { Margin = new Thickness(28, 2, 8, 2) };
            formulaArea.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 0 });
            var formula = new FormulaPicker
            {
                Expression = block.Kind == ConditionBlockKind.Conditional ? block.ConditionFormula : block.ReturnFormula,
                NCalcEngine = _formulaEngine,
                EditPropertyName = settingName + (block.Kind == ConditionBlockKind.Conditional ? "_BlockCondition" : "_BlockReturn"),
                MinHeight = 30,
                MaxHeight = 90,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(formula, 0);
            formulaArea.Children.Add(formula);

            if (block.Kind == ConditionBlockKind.Conditional)
            {
                DependencyPropertyDescriptor.FromProperty(FormulaPickerBase.ExpressionProperty, typeof(FormulaPicker))
                    .AddValueChanged(formula, (sender, args) => block.ConditionFormula = formula.Expression);
                root.Children.Add(formulaArea);

                var childrenPanel = new StackPanel
                {
                    Background = Brushes.Transparent,
                    MinHeight = 26
                };
                var childrenZone = CreateConditionDropZone(childrenPanel);
                childrenZone.Margin = new Thickness(20, 4, 0, 0);
                _blockChildrenPanels[block] = childrenPanel;
                childrenZone.SetBinding(UIElement.VisibilityProperty, new Binding("IsExpanded")
                {
                    Source = expander,
                    Converter = new BooleanToVisibilityConverter()
                });
                foreach (ConditionBlock child in block.Children ?? new List<ConditionBlock>())
                {
                    AddConditionBlockEditor(childrenPanel, settingName, setting, block.Children, child, isBoolean);
                }
                AttachConditionBlockPanelDrop(childrenPanel, childrenZone, setting, block.Children, block);
                root.Children.Add(childrenZone);
            }
            else
            {
                var valueType = new ComboBox { MinWidth = 100, Height = 26, Margin = new Thickness(8, 0, 0, 0) };
                valueType.Items.Add(SLoc.GetValue("BDHEnhancedControls_FixedValue", "Fixed value"));
                valueType.Items.Add(SLoc.GetValue("BDHEnhancedControls_ValueFormula", "Formula"));
                valueType.SelectedIndex = (int)block.ReturnMode;
                var leafRow = new Grid { Margin = new Thickness(28, 2, 8, 2) };
                leafRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 0 });
                leafRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                UIElement fixedEditor;
                if (isBoolean)
                {
                    var check = new CheckBox
                    {
                        IsChecked = block.FixedBoolean,
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    check.Checked += (sender, args) => block.FixedBoolean = true;
                    check.Unchecked += (sender, args) => block.FixedBoolean = false;
                    fixedEditor = check;
                }
                else
                {
                    var numeric = new NumericUpDown
                    {
                        Value = block.FixedValue,
                        Minimum = MinimumSetting,
                        Maximum = MaximumSetting,
                        Interval = AdjustmentStep,
                        StringFormat = "F0",
                        MinWidth = 100,
                        Height = 26
                    };
                    numeric.ValueChanged += (sender, args) =>
                    {
                        if (args.NewValue.HasValue)
                        {
                            block.FixedValue = Clamp((int)Math.Round(args.NewValue.Value, MidpointRounding.AwayFromZero));
                        }
                    };
                    fixedEditor = numeric;
                }
                Grid.SetColumn(fixedEditor, 0);
                leafRow.Children.Add(fixedEditor);
                Grid.SetColumn(formulaArea, 0);
                leafRow.Children.Add(formulaArea);
                Grid.SetColumn(valueType, 1);
                leafRow.Children.Add(valueType);

                Action updateMode = () =>
                {
                    bool fixedMode = block.ReturnMode == ReturnValueMode.Fixed;
                    fixedEditor.Visibility = fixedMode ? Visibility.Visible : Visibility.Collapsed;
                    formulaArea.Visibility = fixedMode ? Visibility.Collapsed : Visibility.Visible;
                };
                valueType.SelectionChanged += (sender, args) =>
                {
                    if (valueType.SelectedIndex >= 0)
                    {
                        block.ReturnMode = (ReturnValueMode)valueType.SelectedIndex;
                        updateMode();
                    }
                };
                DependencyPropertyDescriptor.FromProperty(FormulaPickerBase.ExpressionProperty, typeof(FormulaPicker))
                    .AddValueChanged(formula, (sender, args) => block.ReturnFormula = formula.Expression);
                updateMode();
                root.Children.Add(leafRow);
            }

            card.PreviewMouseLeftButtonDown += (sender, args) =>
            {
                SelectConditionBlock(setting, dragContext.SourceSiblings, dragContext.SourcePanel, block, card);
            };
            card.AllowDrop = true;
            card.PreviewDragOver += (sender, args) =>
            {
                if (block.Kind == ConditionBlockKind.Conditional &&
                    IsConditionDropInsideChildren(args.OriginalSource as DependencyObject, block))
                {
                    return;
                }
                ConditionBlockDragPayload payload = ResolveConditionBlockPayload(args.Data);
                if (!IsConditionBlockDropValid(payload, setting, block))
                {
                    ClearConditionDropMarker();
                    args.Effects = DragDropEffects.None;
                }
                else
                {
                    bool into = block.Kind == ConditionBlockKind.Conditional && IsDropInside(card, args.GetPosition(card).Y);
                    args.Effects = DragDropEffects.Move;
                    if (into)
                    {
                        ShowConditionDropMarker(_blockChildrenPanels[block], null, false);
                    }
                    else
                    {
                        ShowConditionDropMarker(dragContext.SourcePanel, card, args.GetPosition(card).Y >= card.ActualHeight / 2);
                    }
                }
                args.Handled = true;
            };
            card.PreviewDrop += (sender, args) =>
            {
                if (block.Kind == ConditionBlockKind.Conditional &&
                    IsConditionDropInsideChildren(args.OriginalSource as DependencyObject, block))
                {
                    return;
                }
                ClearConditionDropMarker();
                ConditionBlockDragPayload payload = ResolveConditionBlockPayload(args.Data);
                if (!IsConditionBlockDropValid(payload, setting, block))
                {
                    args.Effects = DragDropEffects.None;
                }
                else if (block.Kind == ConditionBlockKind.Conditional && IsDropInside(card, args.GetPosition(card).Y))
                {
                    Panel childrenPanel = _blockChildrenPanels[block];
                    args.Effects = MoveConditionBlockTo(payload, setting, childrenPanel, block.Children, null, false, block)
                        ? DragDropEffects.Move : DragDropEffects.None;
                }
                else
                {
                    bool after = args.GetPosition(card).Y >= card.ActualHeight / 2;
                    args.Effects = MoveConditionBlockTo(payload, setting, dragContext.SourcePanel, dragContext.SourceSiblings, card, after)
                        ? DragDropEffects.Move : DragDropEffects.None;
                }
                args.Handled = true;
            };

            card.Child = root;
            parent.Children.Add(card);
            RefreshConditionBlockStates(parent, siblings);
        }

        private static bool IsDropInside(FrameworkElement element, double y)
        {
            return y >= element.ActualHeight * 0.25 && y <= element.ActualHeight * 0.75;
        }

        private bool IsConditionDropInsideChildren(DependencyObject source, ConditionBlock block)
        {
            if (!_blockChildrenPanels.TryGetValue(block, out Panel childrenPanel))
            {
                return false;
            }
            while (source != null)
            {
                if (ReferenceEquals(source, childrenPanel) || ReferenceEquals(source, childrenPanel.Parent))
                {
                    return true;
                }
                if (source is System.Windows.Media.Visual || source is System.Windows.Media.Media3D.Visual3D)
                {
                    source = VisualTreeHelper.GetParent(source);
                }
                else if (source is FrameworkContentElement content)
                {
                    source = content.Parent;
                }
                else
                {
                    break;
                }
            }
            return false;
        }

        private void ShowConditionDropMarker(Panel targetPanel, Border target, bool afterTarget)
        {
            if (targetPanel == null)
            {
                return;
            }

            ClearConditionDropMarker();
            if (_conditionInsertionMarker == null)
            {
                _conditionInsertionMarker = new Border
                {
                    Height = 3,
                    Background = GetSimHubAccentBrush(),
                    Margin = new Thickness(20, 1, 0, 1),
                    IsHitTestVisible = false
                };
            }

            int index = target == null ? targetPanel.Children.Count : targetPanel.Children.IndexOf(target);
            if (target != null && index < 0)
            {
                return;
            }
            if (target != null && afterTarget)
            {
                index++;
            }
            index = Math.Max(0, Math.Min(index, targetPanel.Children.Count));
            targetPanel.Children.Insert(index, _conditionInsertionMarker);
            _conditionInsertionPanel = targetPanel;
        }

        private void ClearConditionDropMarker()
        {
            if (_conditionInsertionPanel != null && _conditionInsertionMarker != null)
            {
                _conditionInsertionPanel.Children.Remove(_conditionInsertionMarker);
            }
            _conditionInsertionPanel = null;
        }

        private static bool ContainsConditionBlock(ConditionBlock ancestor, ConditionBlock candidate)
        {
            if (ancestor == null || candidate == null)
            {
                return false;
            }
            if (ReferenceEquals(ancestor, candidate))
            {
                return true;
            }
            return (ancestor.Children ?? new List<ConditionBlock>())
                .Any(child => ContainsConditionBlock(child, candidate));
        }

        private static string RegisterConditionBlockPayload(ConditionBlockDragPayload payload)
        {
            string token = Guid.NewGuid().ToString("N");
            lock (ConditionBlockDragLock)
            {
                ConditionBlockDragPayloads[token] = payload;
            }
            return token;
        }

        private static void ReleaseConditionBlockPayload(string token)
        {
            if (string.IsNullOrEmpty(token))
            {
                return;
            }
            lock (ConditionBlockDragLock)
            {
                ConditionBlockDragPayloads.Remove(token);
            }
        }

        private static ConditionBlockDragPayload ResolveConditionBlockPayload(IDataObject data)
        {
            if (data == null || !data.GetDataPresent(DataFormats.StringFormat, false))
            {
                return null;
            }
            string token = data.GetData(DataFormats.StringFormat, false) as string;
            if (string.IsNullOrEmpty(token))
            {
                return null;
            }
            lock (ConditionBlockDragLock)
            {
                return ConditionBlockDragPayloads.TryGetValue(token, out ConditionBlockDragPayload payload)
                    ? payload : null;
            }
        }

        private static Border CreateConditionDropZone(Panel panel)
        {
            return new Border
            {
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(5),
                Child = panel
            };
        }

        private void AttachConditionBlockPanelDrop(Panel panel, Border zone, ConditionalValue setting,
            List<ConditionBlock> siblings, ConditionBlock parentBlock = null)
        {
            panel.AllowDrop = true;
            zone.AllowDrop = true;
            var normalBackground = new SolidColorBrush(Color.FromRgb(29, 29, 29));
            var activeBackground = new SolidColorBrush(Color.FromRgb(38, 45, 50));
            panel.Background = normalBackground;
            zone.Background = normalBackground;
            panel.MinHeight = 24;
            DragEventHandler dragOver = (sender, args) =>
            {
                ConditionBlockDragPayload payload = ResolveConditionBlockPayload(args.Data);
                bool valid = IsConditionBlockDropValid(payload, setting, parentBlock);
                args.Effects = valid ? DragDropEffects.Move : DragDropEffects.None;
                panel.Background = valid ? activeBackground : normalBackground;
                zone.Background = panel.Background;
                if (valid)
                {
                    ShowConditionDropMarker(panel, null, false);
                }
                else
                {
                    ClearConditionDropMarker();
                }
                args.Handled = true;
            };
            DragEventHandler dragLeave = (sender, args) =>
            {
                panel.Background = normalBackground;
                zone.Background = normalBackground;
                if (ReferenceEquals(_conditionInsertionPanel, panel))
                {
                    ClearConditionDropMarker();
                }
            };
            DragEventHandler drop = (sender, args) =>
            {
                panel.Background = normalBackground;
                zone.Background = normalBackground;
                ClearConditionDropMarker();
                ConditionBlockDragPayload payload = ResolveConditionBlockPayload(args.Data);
                args.Effects = IsConditionBlockDropValid(payload, setting, parentBlock) &&
                    MoveConditionBlockTo(payload, setting, panel, siblings, null, false, parentBlock)
                    ? DragDropEffects.Move : DragDropEffects.None;
                args.Handled = true;
            };
            panel.DragOver += dragOver;
            zone.DragOver += dragOver;
            panel.DragLeave += dragLeave;
            zone.DragLeave += dragLeave;
            panel.Drop += drop;
            zone.Drop += drop;
        }

        private bool MoveConditionBlockTo(ConditionBlockDragPayload payload, ConditionalValue setting,
            Panel targetPanel, List<ConditionBlock> targetSiblings, Border target, bool afterTarget,
            ConditionBlock destinationParent = null)
        {
            ClearConditionDropMarker();
            if (!IsConditionBlockDropValid(payload, setting, target?.Tag as ConditionBlock) ||
                !IsConditionBlockDropValid(payload, setting, destinationParent) ||
                !MoveConditionBlock(payload, targetPanel, targetSiblings, target, afterTarget))
            {
                return false;
            }

            SelectConditionBlock(setting, targetSiblings, targetPanel, payload.Block, payload.Border);
            RefreshConditionBlockStates(payload.SourcePanel, payload.SourceSiblings);
            if (!ReferenceEquals(payload.SourcePanel, targetPanel))
            {
                RefreshConditionBlockStates(targetPanel, targetSiblings);
            }
            if (payload.Border.DataContext is ConditionBlockDragPayload cardContext)
            {
                cardContext.UpdateSource(targetPanel, targetSiblings);
            }
            return true;
        }

        private static bool IsConditionBlockDropValid(ConditionBlockDragPayload payload,
            ConditionalValue setting, ConditionBlock targetBlock)
        {
            return payload != null && payload.Block != null && ReferenceEquals(payload.Setting, setting) &&
                !ReferenceEquals(payload.Block, targetBlock) &&
                (targetBlock == null || !ContainsConditionBlock(payload.Block, targetBlock));
        }

        private static bool MoveConditionBlock(ConditionBlockDragPayload payload, Panel targetPanel,
            List<ConditionBlock> targetSiblings, Border target, bool afterTarget)
        {
            if (payload == null || payload.Block == null || payload.Border == null ||
                payload.SourceSiblings == null || payload.SourcePanel == null || targetPanel == null ||
                targetSiblings == null || !payload.SourceSiblings.Contains(payload.Block) ||
                ReferenceEquals(payload.Block, target?.Tag))
            {
                return false;
            }

            int sourceIndex = payload.SourceSiblings.IndexOf(payload.Block);
            int sourceVisualIndex = payload.SourcePanel.Children.IndexOf(payload.Border);
            int destinationIndex = target == null
                ? targetSiblings.Count
                : targetSiblings.IndexOf(target.Tag as ConditionBlock);
            int destinationVisualIndex = target == null
                ? targetPanel.Children.Count
                : targetPanel.Children.IndexOf(target);
            if (sourceIndex < 0 || sourceVisualIndex < 0 ||
                (target != null && (destinationIndex < 0 || destinationVisualIndex < 0)))
            {
                return false;
            }

            if (target != null && afterTarget)
            {
                destinationIndex++;
                destinationVisualIndex++;
            }

            bool sameSiblings = ReferenceEquals(payload.SourceSiblings, targetSiblings);
            bool samePanel = ReferenceEquals(payload.SourcePanel, targetPanel);
            if (sameSiblings != samePanel)
            {
                return false;
            }
            if (sameSiblings && sourceIndex < destinationIndex)
            {
                destinationIndex--;
            }
            if (samePanel && sourceVisualIndex < destinationVisualIndex)
            {
                destinationVisualIndex--;
            }
            if (sameSiblings && sourceIndex == destinationIndex &&
                samePanel && sourceVisualIndex == destinationVisualIndex)
            {
                return false;
            }

            payload.SourceSiblings.RemoveAt(sourceIndex);
            destinationIndex = Math.Max(0, Math.Min(destinationIndex, targetSiblings.Count));
            targetSiblings.Insert(destinationIndex, payload.Block);

            payload.SourcePanel.Children.Remove(payload.Border);
            destinationVisualIndex = Math.Max(0, Math.Min(destinationVisualIndex, targetPanel.Children.Count));
            targetPanel.Children.Insert(destinationVisualIndex, payload.Border);
            return true;
        }

        private static Grid CreateConditionRow()
        {
            var row = new Grid { Margin = new Thickness(0, 4, 0, 4) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(32) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(50) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 0 });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star), MinWidth = 0 });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });
            return row;
        }

        private void AddConditionEditor(Panel parent, string settingName, ConditionalValue setting, Condition condition, bool isBoolean)
        {
            var conditionRow = CreateConditionRow();
            conditionRow.Tag = condition;
            conditionRow.AllowDrop = true;

            var dragHandle = new SHMaterialIconContentControl
            {
                Kind = PackIconMaterialKind.DragVertical,
                IconSize = 20,
                Cursor = Cursors.SizeAll,
                Background = Brushes.Transparent,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                ToolTip = SLoc.GetValue("BDHEnhancedControls_ReorderCondition", "Drag to reorder this condition")
            };
            System.Windows.Automation.AutomationProperties.SetName(dragHandle,
                SLoc.GetValue("BDHEnhancedControls_ReorderCondition", "Drag to reorder this condition"));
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
            
            var enableCheckBox = new SHToggleCheckbox
            {
                IsChecked = condition.Enabled,
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = SLoc.GetValue("BDHEnhancedControls_ConditionEnabled", "Condition enabled")
            };
            Grid.SetColumn(enableCheckBox, 1);
            System.Windows.Automation.AutomationProperties.SetName(enableCheckBox,
                SLoc.GetValue("BDHEnhancedControls_ConditionEnabled", "Condition enabled"));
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
                MinHeight = 30,
                MaxHeight = 90,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0),
                ToolTip = SLoc.GetValue("BDHEnhancedControls_ConditionTest", "Condition test (must return true/false)")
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
                MinHeight = 30,
                MaxHeight = 90,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0),
                ToolTip = isBoolean
                    ? SLoc.GetValue("BDHEnhancedControls_ValueFormulaBool", "Value if condition is true (true/false or 1/0)")
                    : SLoc.GetValue("BDHEnhancedControls_ValueFormula", "Value if condition is true (0-1000)")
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
            
            var deleteButton = new SHButtonChromeless
            {
                Content = new SHMaterialIconContentControl
                {
                    Kind = PackIconMaterialKind.DeleteOutline,
                    IconSize = 18
                },
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = SLoc.GetValue("BDHEnhancedControls_Delete", "Delete")
            };
            System.Windows.Automation.AutomationProperties.SetName(deleteButton,
                SLoc.GetValue("BDHEnhancedControls_Delete", "Delete"));
            Grid.SetColumn(deleteButton, 4);
            deleteButton.Click += (sender, args) =>
            {
                lock (_hapticsLock)
                {
                    setting.Conditions.Remove(condition);
                    setting.ActiveCondition = null;
                    if (!HasConditions(setting) && setting.AutoUpdateEnabled)
                    {
                        SetAutoUpdate(PluginManager, settingName, false);
                    }
                    parent.Children.Remove(conditionRow);
                }
            };
            conditionRow.Children.Add(deleteButton);
            conditionRow.Children.Add(dropIndicator);
            parent.Children.Add(conditionRow);
        }

        private static bool MoveCondition(Panel parent, ConditionalValue setting, Grid source, Grid target, bool afterTarget)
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

        private bool UpdateDynamicSettings(DeviceSettings settings)
        {
            bool changed = false;
            changed |= UpdateDynamicNumeric("Clutch Biting Point",
                settings.ClutchBitingPoint, value => settings.ClutchBitingPoint = value);
            changed |= UpdateDynamicNumeric("Grinding Strength",
                settings.GrindingStrength, value => settings.GrindingStrength = value);
            changed |= UpdateDynamicNumeric("Retention Strength",
                settings.RetentionStrength, value => settings.RetentionStrength = value);
            changed |= UpdateDynamicNumeric("Unengaged RPM Strength",
                settings.UnengagedRevolutionsStrength, value => settings.UnengagedRevolutionsStrength = value);
            changed |= UpdateDynamicNumeric("Engaged RPM Strength",
                settings.EngagedRevolutionsStrength, value => settings.EngagedRevolutionsStrength = value);
            changed |= UpdateDynamicNumeric("Spring Strength",
                settings.SpringStrength, value => settings.SpringStrength = value);

            ConditionalValue hapticsValue = _dynamicSettings.Values["Haptics"];
            if (hapticsValue.AutoUpdateEnabled || _pendingManualValues.Remove("Haptics"))
            {
                bool haptics = hapticsValue.AutoUpdateEnabled
                    ? EvaluateConditionalBoolean("Haptics", hapticsValue)
                    : hapticsValue.OverrideBoolean ?? hapticsValue.DefaultBoolean;
                if (settings.IsEnabled != haptics)
                {
                    settings.IsEnabled = haptics;
                    changed = true;
                }
            }

            return changed;
        }

        private bool UpdateDynamicNumeric(string name, int current, Action<int> write)
        {
            ConditionalValue setting = _dynamicSettings.Values[name];
            
            if (!setting.AutoUpdateEnabled)
            {
                if (!_pendingManualValues.Remove(name))
                {
                    return false;
                }

                int manualValue = setting.OverrideValue ?? setting.DefaultValue;
                if (manualValue == current)
                {
                    return false;
                }

                write(manualValue);
                return true;
            }
            
            int value = EvaluateConditionalNumeric(name, setting);
            if (value == current)
            {
                return false;
            }

            write(value);
            return true;
        }

        private int EvaluateConditionalNumeric(string name, ConditionalValue setting)
        {
            if (!setting.AutoUpdateEnabled && setting.OverrideValue.HasValue)
            {
                return setting.OverrideValue.Value;
            }

            setting.ActiveCondition = null;
            setting.ActiveBlock = null;
            setting.MigrateLegacyConditions();
            if (TryEvaluateBlocks(name, setting, setting.Blocks, false, out object result) &&
                TryNumericValue(result, out double number))
            {
                setting.ErrorReported = false;
                return Clamp((int)Math.Round(number, MidpointRounding.AwayFromZero));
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
            setting.ActiveBlock = null;
            setting.MigrateLegacyConditions();
            if (TryEvaluateBlocks(name, setting, setting.Blocks, true, out object result))
            {
                if (result is bool boolean)
                {
                    setting.ErrorReported = false;
                    return boolean;
                }
                if (TryNumericValue(result, out double number) && (number == 0 || number == 1))
                {
                    setting.ErrorReported = false;
                    return number == 1;
                }
            }

            return setting.DefaultBoolean;
        }

        private bool TryEvaluateBlocks(string name, ConditionalValue setting,
            IEnumerable<ConditionBlock> blocks, bool expectsBoolean, out object value)
        {
            value = null;
            foreach (ConditionBlock block in blocks ?? Enumerable.Empty<ConditionBlock>())
            {
                if (block == null || !block.Enabled)
                {
                    continue;
                }

                if (block.Kind == ConditionBlockKind.Conditional)
                {
                    bool matches = block.ConditionFormula == null || block.ConditionFormula.ExpressionIsNullOrWhiteSpace;
                    if (!matches)
                    {
                        object predicate = EvaluateFormula(name, block.ConditionFormula);
                        matches = predicate is bool predicateBoolean
                            ? predicateBoolean
                            : TryNumericValue(predicate, out double predicateNumber) && predicateNumber == 1;
                    }
                    if (!matches)
                    {
                        continue;
                    }

                    if (TryEvaluateBlocks(name, setting, block.Children, expectsBoolean, out value))
                    {
                        return true;
                    }
                    continue;
                }

                if (expectsBoolean && block.ReturnMode == ReturnValueMode.Fixed)
                {
                    value = block.FixedBoolean;
                    setting.ActiveBlock = block;
                    return true;
                }
                if (!expectsBoolean && block.ReturnMode == ReturnValueMode.Fixed)
                {
                    value = Clamp(block.FixedValue);
                    setting.ActiveBlock = block;
                    return true;
                }

                object result = EvaluateFormula(name, block.ReturnFormula);
                if (expectsBoolean)
                {
                    if (result is bool resultBoolean)
                    {
                        value = resultBoolean;
                        setting.ActiveBlock = block;
                        return true;
                    }
                    if (TryNumericValue(result, out double booleanNumber) &&
                        (booleanNumber == 0 || booleanNumber == 1))
                    {
                        value = booleanNumber == 1;
                        setting.ActiveBlock = block;
                        return true;
                    }
                    ReportFormulaError(name, block, "return formula expected true, false, 1 or 0");
                }
                else if (TryNumericValue(result, out double numericValue))
                {
                    value = Clamp((int)Math.Round(numericValue, MidpointRounding.AwayFromZero));
                    setting.ActiveBlock = block;
                    return true;
                }
                else
                {
                    ReportFormulaError(name, block, "return formula expected a finite number");
                }
            }

            return false;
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

            return _formulaEngine.ParseValue(formula, () => "BDH Active Shifter – Enhanced Controls: " + name);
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
                    "BDH Active Shifter – Enhanced Controls: invalid condition for " + name + ": " + reason + ".");
                condition.ErrorReported = true;
            }
        }

        private static void ReportFormulaError(string name, ConditionBlock block, string reason)
        {
            if (!block.ErrorReported)
            {
                SimHub.Logging.Current.Error(
                    "BDH Active Shifter – Enhanced Controls: invalid block formula for " + name +
                    " (" + block.Name + "): " + reason + ".");
                block.ErrorReported = true;
            }
        }

        private static void ReportFormulaError(string name, DynamicValue setting, string reason)
        {
            if (!setting.ErrorReported)
            {
                SimHub.Logging.Current.Error(
                    "BDH Active Shifter – Enhanced Controls: invalid dynamic value for " + name + ": " + reason + ".");
                setting.ErrorReported = true;
            }
        }

        private static bool HasConditions(ConditionalValue setting)
        {
            if (setting == null)
            {
                return false;
            }
            return (setting.Blocks != null && setting.Blocks.Any(HasReturnValue)) ||
                (setting.Conditions != null && setting.Conditions.Count > 0);
        }

        private static bool HasReturnValue(ConditionBlock block)
        {
            if (block == null || !block.Enabled)
            {
                return false;
            }
            if (block.Kind == ConditionBlockKind.ReturnValue)
            {
                return true;
            }
            return block.Children != null && block.Children.Any(HasReturnValue);
        }

        private static List<ConditionBlock> CloneConditionBlocks(IEnumerable<ConditionBlock> blocks)
        {
            return (blocks ?? Enumerable.Empty<ConditionBlock>())
                .Where(block => block != null)
                .Select(block => new ConditionBlock
                {
                    Id = string.IsNullOrEmpty(block.Id) ? Guid.NewGuid().ToString("N") : block.Id,
                    Kind = block.Kind,
                    Name = block.Name,
                    Enabled = block.Enabled,
                    IsExpanded = block.IsExpanded,
                    ConditionFormula = block.ConditionFormula,
                    ReturnMode = block.ReturnMode,
                    FixedValue = block.FixedValue,
                    FixedBoolean = block.FixedBoolean,
                    ReturnFormula = block.ReturnFormula,
                    Children = CloneConditionBlocks(block.Children)
                }).ToList();
        }

        private static string ProfilesDirectory =>
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "PluginsData", "BDHEnhancedControls", "Profiles");

        private static string LegacyProfilesDirectory =>
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "PluginsData", "BDHExternalControls", "Profiles");

        private void MigrateLegacyCommonSettings()
        {
            foreach (string name in new[] { "DynamicSettings", "NativeProfiles" })
            {
                string oldPath = PluginManager.GetCommonStoragePath("BdhExternalControlsPlugin." + name + ".json");
                string newPath = PluginManager.GetCommonStoragePath(nameof(BDHEnhancedControlsPlugin) + "." + name + ".json");
                if (File.Exists(oldPath) && !File.Exists(newPath))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(newPath));
                    File.Copy(oldPath, newPath);
                }
            }
        }

        private void ImportLegacyJsonProfiles(string directory, List<BdhNativeProfile> profiles)
        {
            if (!Directory.Exists(directory))
            {
                return;
            }
            foreach (string path in Directory.GetFiles(directory, "*.json"))
            {
                ParameterProfile legacy = JsonConvert.DeserializeObject<ParameterProfile>(File.ReadAllText(path));
                if (legacy?.Values == null || legacy.Values.Count == 0)
                {
                    throw new InvalidDataException("Cannot migrate profile without parameters: " + path);
                }
                profiles.Add(BdhNativeProfile.FromLegacy(Path.GetFileNameWithoutExtension(path), legacy));
                if (!legacy.AutoLoad || !string.IsNullOrEmpty(legacy.Car))
                {
                    SimHub.Logging.Current.Warn(
                        "BDH Active Shifter – Enhanced Controls: check automatic loading and the car selection of migrated profile \"" +
                        Path.GetFileNameWithoutExtension(path) + "\" in SimHub's profiles manager.");
                }
            }
        }

        private void AddMigratedProfile(BdhNativeProfile profile)
        {
            string originalName = profile.Name;
            int suffix = 1;
            while (_nativeProfiles.Profiles.Any(existing =>
                string.Equals(existing.Name, profile.Name, StringComparison.OrdinalIgnoreCase)))
            {
                profile.Name = originalName + " (imported " + suffix++ + ")";
            }
            _nativeProfiles.AddProfile(profile, false);
        }

        private JObject CaptureNativeProfileValues()
        {
            lock (_hapticsLock)
            {
                return JObject.FromObject(_dynamicSettings.Values);
            }
        }

        private void InitializeNativeProfiles()
        {
            MigrateLegacyCommonSettings();
            _nativeProfiles = this.ReadCommonSettings("NativeProfiles", () => new BdhNativeProfileSettings());
            _nativeProfiles.CaptureValues = CaptureNativeProfileValues;
            _nativeProfiles.Init();

            if (!_nativeProfiles.LegacyRenameMigrationComplete)
            {
                string legacyPath = PluginManager.GetCommonStoragePath("BdhExternalControlsPlugin.NativeProfiles.json");
                if (File.Exists(legacyPath))
                {
                    var legacySettings = JsonConvert.DeserializeObject<BdhNativeProfileSettings>(File.ReadAllText(legacyPath));
                    if (legacySettings == null)
                    {
                        throw new InvalidDataException("Cannot migrate empty native profiles: " + legacyPath);
                    }
                    foreach (BdhNativeProfile profile in legacySettings.Profiles)
                    {
                        BdhNativeProfile existing = _nativeProfiles.Profiles
                            .FirstOrDefault(candidate => candidate.ProfileId == profile.ProfileId);
                        if (existing == null)
                        {
                            AddMigratedProfile(profile);
                        }
                        else if (!JToken.DeepEquals(JObject.FromObject(existing), JObject.FromObject(profile)))
                        {
                            AddMigratedProfile(profile.Clone());
                        }
                    }
                }
                var legacyProfiles = new List<BdhNativeProfile>();
                ImportLegacyJsonProfiles(LegacyProfilesDirectory, legacyProfiles);
                foreach (BdhNativeProfile profile in legacyProfiles)
                {
                    AddMigratedProfile(profile);
                }
                _nativeProfiles.LegacyRenameMigrationComplete = true;
            }

            if (!_nativeProfiles.LegacyMigrationComplete)
            {
                var legacyProfiles = new List<BdhNativeProfile>();
                ImportLegacyJsonProfiles(ProfilesDirectory, legacyProfiles);
                foreach (BdhNativeProfile profile in legacyProfiles)
                {
                    AddMigratedProfile(profile);
                }
                _nativeProfiles.ProfileSwitchingMode = ProfileSwitchingMode.BestMatch;
                _nativeProfiles.LegacyMigrationComplete = true;
            }

            if (_nativeProfiles.Profiles.Count == 0)
            {
                var profile = new BdhNativeProfile
                {
                    Name = SLoc.GetValue("BDHEnhancedControls_ProfileDefault", "Default"),
                    Values = CaptureNativeProfileValues()
                };
                _nativeProfiles.AddProfile(profile, false);
            }
            this.SaveCommonSettings("NativeProfiles", _nativeProfiles);
            _nativeProfiles.CurrentProfileChanged += NativeProfileChanged;
            _nativeProfiles.SettingsChanged += NativeProfileSettingsChanged;
            NativeProfileChanged(_nativeProfiles, EventArgs.Empty);
        }

        private void NativeProfileChanged(object sender, EventArgs args)
        {
            BdhNativeProfile profile = _nativeProfiles.CurrentProfile;
            if (ReferenceEquals(profile, _loadedNativeProfile))
            {
                return;
            }

            ParameterProfile values;
            try
            {
                values = profile?.ToParameterProfile();
            }
            catch (Exception exception) when (exception is JsonException || exception is InvalidOperationException)
            {
                SimHub.Logging.Current.Error("BDH Active Shifter – Enhanced Controls: invalid profile \"" +
                    profile.Name + "\": " + exception);
                if (_loadedNativeProfile == null || !_nativeProfiles.Profiles.Contains(_loadedNativeProfile))
                {
                    throw;
                }
                _nativeProfiles.CurrentProfile = _loadedNativeProfile;
                return;
            }
            lock (_hapticsLock)
            {
                if (_loadedNativeProfile != null && _nativeProfiles.Profiles.Contains(_loadedNativeProfile))
                {
                    _loadedNativeProfile.Values = CaptureNativeProfileValues();
                }
                if (values != null)
                {
                    ApplyProfile(values);
                }
                _loadedNativeProfile = profile;
            }

            this.SaveCommonSettings("DynamicSettings", _dynamicSettings);
            SaveNativeProfiles();
        }

        private void NativeProfileSettingsChanged(object sender, EventArgs args)
        {
            SaveNativeProfiles();
        }

        private void SaveNativeProfiles()
        {
            if (_nativeProfiles == null)
            {
                return;
            }

            lock (_hapticsLock)
            {
                if (_loadedNativeProfile != null && _nativeProfiles.Profiles.Contains(_loadedNativeProfile))
                {
                    _loadedNativeProfile.Values = CaptureNativeProfileValues();
                }
                this.SaveCommonSettings("NativeProfiles", _nativeProfiles);
            }
        }

        private void ApplyProfile(ParameterProfile profile)
        {
            lock (_hapticsLock)
            {
                foreach (string key in _dynamicSettings.Values.Keys.ToList())
                {
                    if (!profile.Values.TryGetValue(key, out ConditionalValue source) || source == null)
                    {
                        continue;
                    }

                    ConditionalValue target = _dynamicSettings.Values[key];
                    target.DefaultValue = Clamp(source.DefaultValue);
                    target.DefaultBoolean = source.DefaultBoolean;
                    target.Conditions = (source.Conditions ?? new List<Condition>())
                        .Where(condition => condition != null).ToList();
                    target.Blocks = CloneConditionBlocks(source.Blocks);
                    target.MigrateLegacyConditions();
                    target.ActiveCondition = null;

                    bool dynamic = source.AutoUpdateEnabled && HasConditions(target);
                    if (key == "Haptics")
                    {
                        bool wasDynamic = target.AutoUpdateEnabled;
                        SetAutoUpdate(PluginManager, key, dynamic);
                        if (!dynamic)
                        {
                            target.OverrideBoolean = wasDynamic ? false : target.DefaultBoolean;
                            _pendingManualValues.Add(key);
                        }
                    }
                    else
                    {
                        target.AutoUpdateEnabled = dynamic;
                        target.OverrideBoolean = null;
                        target.OverrideValue = dynamic
                            ? (int?)null
                            : Clamp(source.OverrideValue ?? target.DefaultValue);
                        if (dynamic)
                        {
                            _pendingManualValues.Remove(key);
                        }
                        else
                        {
                            _pendingManualValues.Add(key);
                        }
                    }
                }

                _dynamicSendPending = true;
                _dynamicSendVersion++;
                _profileVersion++;
            }
        }

        private FrameworkElement CreateProfileBar(string status)
        {
            var statusText = new TextBlock
            {
                Text = status ?? (_nativeProfiles.Profiles.Any(profile => profile.MigrationNeedsReview)
                    ? SLoc.GetValue("BDHEnhancedControls_ProfileMigrationReview",
                        "Review the game, cars and automatic selection of imported profiles in the profiles manager.")
                    : string.Empty),
                Margin = new Thickness(0, 8, 0, 0),
                TextWrapping = TextWrapping.Wrap
            };
            var combo = new ProfileCombobox
            {
                ProfileSettings = _nativeProfiles,
                DataContext = _nativeProfiles,
                MinWidth = 220,
                Height = 40,
                Margin = new Thickness(0, 0, 8, 0)
            };
            var manageButton = new Button
            {
                Content = SLoc.GetValue("BDHEnhancedControls_ProfileManage", "Manage profiles"),
                Height = 40,
                Padding = new Thickness(12, 4, 12, 4)
            };
            manageButton.Click += async (sender, args) =>
            {
                try
                {
                    SaveNativeProfiles();
                    var manager = new ProfilesManager<BdhNativeProfile, BdhNativeProfileSettings>(_nativeProfiles);
                    await manager.ShowDialogAsync(manageButton);
                    SaveNativeProfiles();
                    statusText.Text = _nativeProfiles.Profiles.Any(profile => profile.MigrationNeedsReview)
                        ? SLoc.GetValue("BDHEnhancedControls_ProfileMigrationReview",
                            "Review the game, cars and automatic selection of imported profiles in the profiles manager.")
                        : string.Empty;
                }
                catch (Exception exception)
                {
                    SimHub.Logging.Current.Error("BDH Active Shifter – Enhanced Controls: profile manager failed: " + exception);
                    statusText.Text = SLoc.GetValue("BDHEnhancedControls_ProfileError", "Profile operation failed: ") + exception.Message;
                }
            };

            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(combo);
            row.Children.Add(manageButton);

            var panel = new StackPanel();
            panel.Children.Add(row);
            if (statusText.Text != string.Empty)
            {
                panel.Children.Add(statusText);
            }
            return new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(48, 48, 48)),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(12),
                Margin = new Thickness(0, 0, 0, 12),
                HorizontalAlignment = HorizontalAlignment.Center,
                Child = panel
            };
        }

        private static TextBlock CreateSectionHeading(string title)
        {
            return new TextBlock
            {
                Text = title,
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 6)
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
                ActionName = nameof(BDHEnhancedControlsPlugin) + "." + actionName,
                FriendlyName = friendlyName
            });
        }

        private void AddCompatibleAction(string actionName, Action<PluginManager, string> actionStart)
        {
            this.AddAction(actionName, actionStart);
            PluginManager.AddAction(actionName, typeof(BdhExternalControlsPlugin), actionStart, null, true);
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

        private void RegisterParameterProperties<T>(
            string name,
            string settingName,
            Func<DeviceSettings, T> readCurrent,
            Func<ConditionalValue, T> readFallback,
            T unavailableValue)
        {
            this.AttachDelegate(
                name: name + ".Dynamic",
                valueProvider: () =>
                {
                    lock (_hapticsLock)
                    {
                        return _dynamicSettings.Values[settingName].AutoUpdateEnabled;
                    }
                });
            RegisterSettingProperty(name, readCurrent, unavailableValue);
            this.AttachDelegate(
                name: name + ".Fallback",
                valueProvider: () =>
                {
                    lock (_hapticsLock)
                    {
                        return readFallback(_dynamicSettings.Values[settingName]);
                    }
                });
        }

        private void SetAutoUpdate(PluginManager manager, string name, bool enabled)
        {
            lock (_hapticsLock)
            {
                ConditionalValue setting = _dynamicSettings.Values[name];
                if (setting.AutoUpdateEnabled == enabled || (enabled && !HasConditions(setting)))
                {
                    return;
                }

                setting.AutoUpdateEnabled = enabled;
                if (enabled)
                {
                    _pendingManualValues.Remove(name);
                    setting.OverrideValue = null;
                    setting.OverrideBoolean = null;
                }
                else
                {
                    if (name == "Haptics")
                    {
                        setting.OverrideBoolean = false;
                    }
                    else
                    {
                        setting.OverrideValue = setting.DefaultValue;
                    }
                    setting.ActiveCondition = null;
                    _pendingManualValues.Add(name);
                }
            }
        }

        private void RegisterAutoUpdateAction(string name)
        {
            AddCompatibleAction(
                actionName: "Toggle Dynamic " + name,
                actionStart: (manager, argument) =>
                {
                    lock (_hapticsLock)
                    {
                        SetAutoUpdate(manager, name, !_dynamicSettings.Values[name].AutoUpdateEnabled);
                    }
                });
        }

        private void RegisterNumeric(
            string name,
            Func<DeviceSettings, int> read,
            Action<DeviceSettings, int> write)
        {
            AddCompatibleAction(
                actionName: "Increase " + name,
                actionStart: (manager, argument) =>
                    AdjustDefaultValue(name, +AdjustmentStep));

            AddCompatibleAction(
                actionName: "Decrease " + name,
                actionStart: (manager, argument) =>
                    AdjustDefaultValue(name, -AdjustmentStep));
        }

        private void RegisterHapticsActions()
        {
            AddCompatibleAction(
                actionName: "Enable Haptics",
                actionStart: (manager, argument) => Apply(manager, "Haptics", settings => settings.IsEnabled = true));

            AddCompatibleAction(
                actionName: "Disable Haptics",
                actionStart: (manager, argument) => Apply(manager, "Haptics", settings => settings.IsEnabled = false));

            AddCompatibleAction(
                actionName: "Toggle Haptics",
                actionStart: (manager, argument) => ToggleHaptics(manager?.GetPlugin<DevicePlugin>()?.Settings));

            AddCompatibleAction(
                actionName: "Toggle Dynamic Haptics",
                actionStart: (manager, argument) =>
                {
                    lock (_hapticsLock)
                    {
                        ConditionalValue setting = _dynamicSettings.Values["Haptics"];
                        SetAutoUpdate(manager, "Haptics", !setting.AutoUpdateEnabled);
                    }
                });

            AddCompatibleAction(
                actionName: "Toggle Haptics Value",
                actionStart: (manager, argument) => ToggleHaptics(manager?.GetPlugin<DevicePlugin>()?.Settings));
        }

        private void ToggleHaptics(DeviceSettings settings)
        {
            lock (_hapticsLock)
            {
                ConditionalValue setting = _dynamicSettings.Values["Haptics"];
                if (setting.AutoUpdateEnabled)
                {
                    setting.DefaultBoolean = !setting.DefaultBoolean;
                }
                else if (settings == null)
                {
                    SimHub.Logging.Current.Warn(
                        "BDH Active Shifter – Enhanced Controls: cannot toggle haptics because the BDH plugin is unavailable.");
                }
                else
                {
                    bool current = _pendingManualValues.Contains("Haptics") && setting.OverrideBoolean.HasValue
                        ? setting.OverrideBoolean.Value : settings.IsEnabled;
                    setting.OverrideBoolean = !current;
                    _pendingManualValues.Add("Haptics");
                }
            }
        }

        private void AdjustDefaultValue(string name, int delta)
        {
            int manualValue = 0;
            bool sendManualValue = false;
            lock (_hapticsLock)
            {
                ConditionalValue setting = _dynamicSettings.Values[name];
                if (!setting.AutoUpdateEnabled)
                {
                    int currentOverride = setting.OverrideValue ?? setting.DefaultValue;
                    manualValue = Clamp(currentOverride + delta);
                    setting.OverrideValue = manualValue;
                    sendManualValue = true;
                }
                else
                {
                    setting.DefaultValue = Clamp(setting.DefaultValue + delta);
                }
            }
            if (sendManualValue)
            {
                SendSettingToOfficialPlugin(name, manualValue);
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
                    lock (_hapticsLock)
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
                    }
                    SendSettings(plugin, $"manual override {name}");
                }
            }
            catch (Exception ex)
            {
                SimHub.Logging.Current.Error($"BDH Active Shifter – Enhanced Controls: Failed to update official plugin setting {name}: {ex.Message}");
            }
        }

        private void Apply(
            PluginManager manager,
            string settingName,
            Action<DeviceSettings> update)
        {
            DevicePlugin bdhPlugin;
            lock (_hapticsLock)
            {
                bdhPlugin = manager.GetPlugin<DevicePlugin>();
                if (bdhPlugin == null || bdhPlugin.Settings == null || bdhPlugin.DeviceController == null)
                {
                    SimHub.Logging.Current.Error(
                        "BDH Active Shifter – Enhanced Controls: the BDH Active Shifter plugin is not available.");
                    return;
                }

                update(bdhPlugin.Settings);
                if (settingName == "Haptics" && !_dynamicSettings.Values["Haptics"].AutoUpdateEnabled)
                {
                    _dynamicSettings.Values["Haptics"].OverrideBoolean = bdhPlugin.Settings.IsEnabled;
                    _pendingManualValues.Remove("Haptics");
                }
            }
            SendSettings(bdhPlugin, settingName);
        }

        private bool SendSettings(DevicePlugin bdhPlugin, string settingName)
        {
            lock (_deviceSendLock)
            {
                if (bdhPlugin.DeviceController == null)
                {
                    SimHub.Logging.Current.Error(
                        "BDH Active Shifter – Enhanced Controls: cannot send " + settingName + " because the BDH device controller is unavailable.");
                    return false;
                }

                if (!bdhPlugin.DeviceController.IsConnected)
                {
                    SimHub.Logging.Current.Warn(
                        "BDH Active Shifter – Enhanced Controls: " + settingName + " changed, but the shifter is not connected.");
                    return false;
                }

                if (!bdhPlugin.DeviceController.SendSettings())
                {
                    SimHub.Logging.Current.Error(
                        "BDH Active Shifter – Enhanced Controls: failed to send " + settingName + " to the shifter.");
                    return false;
                }

                return true;
            }
        }

        private static int Clamp(int value)
        {
            return Math.Max(MinimumSetting, Math.Min(MaximumSetting, value));
        }
    }

    internal sealed class BdhExternalControlsPlugin
    {
    }

    public sealed class ParameterProfile
    {
        public int Version { get; set; } = 1;

        public bool AutoLoad { get; set; }

        public string Game { get; set; }

        public string Car { get; set; }

        public Dictionary<string, ConditionalValue> Values { get; set; } =
            new Dictionary<string, ConditionalValue>();

    }

    public sealed class DynamicSettings
    {
        public Dictionary<string, ConditionalValue> Values { get; set; } =
            new Dictionary<string, ConditionalValue>();

        public int SelectedTabIndex { get; set; }

        public List<string> BlockOrder { get; set; } = new List<string>();

        public DynamicSettings()
        {
            EnsureDefaults();
        }

        public void EnsureDefaults()
        {
            if (Values == null)
            {
                Values = new Dictionary<string, ConditionalValue>();
            }

            Values.Remove("Global Haptics Enable");
            foreach (string name in new[]
            {
                "Clutch Biting Point", "Grinding Strength", "Retention Strength",
                "Unengaged RPM Strength", "Engaged RPM Strength", "Spring Strength",
                "Haptics"
            })
            {
                if (!Values.ContainsKey(name))
                {
                    Values.Add(name, new ConditionalValue());
                }
                Values[name].MigrateLegacyConditions();
            }
        }
    }

    public sealed class ConditionalValue
    {
        public int DefaultValue { get; set; } = 0;
        public bool DefaultBoolean { get; set; } = false;
        public List<Condition> Conditions { get; set; } = new List<Condition>();
        public List<ConditionBlock> Blocks { get; set; } = new List<ConditionBlock>();
        public bool AutoUpdateEnabled { get; set; } = true;
        public bool IsExpanded { get; set; }
        public int? OverrideValue { get; set; }
        public bool? OverrideBoolean { get; set; }
        internal Condition ActiveCondition;
        internal ConditionBlock ActiveBlock;
        internal bool ErrorReported;

        public void MigrateLegacyConditions()
        {
            if (Blocks == null)
            {
                Blocks = new List<ConditionBlock>();
            }
            if (Blocks.Count > 0 || Conditions == null || Conditions.Count == 0)
            {
                return;
            }

            int index = 1;
            foreach (Condition legacy in Conditions.Where(condition => condition != null))
            {
                var group = new ConditionBlock
                {
                    Kind = ConditionBlockKind.Conditional,
                    Name = "Condition " + index++,
                    Enabled = legacy.Enabled,
                    ConditionFormula = legacy.ConditionFormula ?? new ExpressionValue("", Interpreter.NCalc)
                };
                group.Children.Add(new ConditionBlock
                {
                    Kind = ConditionBlockKind.ReturnValue,
                    Name = "Return value",
                    ReturnMode = ReturnValueMode.Formula,
                    ReturnFormula = legacy.ValueFormula ?? new ExpressionValue("true", Interpreter.NCalc)
                });
                Blocks.Add(group);
            }
        }

    }

    public enum ConditionBlockKind
    {
        Conditional,
        ReturnValue
    }

    public enum ReturnValueMode
    {
        Fixed,
        Formula
    }

    public sealed class ConditionBlock
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public ConditionBlockKind Kind { get; set; }
        public string Name { get; set; } = "Block";
        public bool Enabled { get; set; } = true;
        public bool IsExpanded { get; set; } = true;
        public ExpressionValue ConditionFormula { get; set; } = new ExpressionValue("", Interpreter.NCalc);
        public ReturnValueMode ReturnMode { get; set; } = ReturnValueMode.Fixed;
        public int FixedValue { get; set; }
        public bool FixedBoolean { get; set; }
        public ExpressionValue ReturnFormula { get; set; } = new ExpressionValue("true", Interpreter.NCalc);
        public List<ConditionBlock> Children { get; set; } = new List<ConditionBlock>();
        internal bool ErrorReported;
    }

    public sealed class ConditionBlockDragPayload
    {
        public ConditionBlockDragPayload(ConditionBlock block, List<ConditionBlock> sourceSiblings,
            Panel sourcePanel, Border border, ConditionalValue setting)
        {
            Block = block;
            SourceSiblings = sourceSiblings;
            SourcePanel = sourcePanel;
            Border = border;
            Setting = setting;
        }

        public ConditionBlock Block { get; private set; }
        public List<ConditionBlock> SourceSiblings { get; private set; }
        public Panel SourcePanel { get; private set; }
        public Border Border { get; private set; }
        public ConditionalValue Setting { get; private set; }

        internal void UpdateSource(Panel panel, List<ConditionBlock> siblings)
        {
            SourcePanel = panel;
            SourceSiblings = siblings;
        }
    }

    public sealed class Condition
    {
        public bool Enabled { get; set; } = true;
        public ExpressionValue ConditionFormula { get; set; } = new ExpressionValue("", Interpreter.NCalc);
        public ExpressionValue ValueFormula { get; set; } = new ExpressionValue("", Interpreter.NCalc);
        internal bool ErrorReported;
    }

    // Legacy class for backwards compatibility with saved settings
    public sealed class DynamicValue
    {
        public bool Dynamic { get; set; }
        public ExpressionValue Formula { get; set; } = new ExpressionValue("", Interpreter.NCalc);
        internal bool ErrorReported;
    }
}
