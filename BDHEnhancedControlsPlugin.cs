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
        private const string ValueBlockDragFormat = "BDHEnhancedControls.ValueBlock";
        private const string ConditionGroupDragFormat = "BDHEnhancedControls.ConditionGroup";
        private static readonly object DragPayloadLock = new object();
        private static readonly Dictionary<string, object> DragPayloads = new Dictionary<string, object>();
        private const string PluginVersion = "0.7.3";
        private const string CompatibleVersionPattern = "0.5";
        private const string GitHubApiUrl = "https://api.github.com/repos/hugues/bdh-activeshifter-enhancedcontrols";
        private const string GitHubRepoUrl = "https://github.com/hugues/bdh-activeshifter-enhancedcontrols";
        private const string OfficialBdhPluginName = "BDH H-Pattern Active Shifter";
        private static readonly Brush ActiveConditionBackground =
            new SolidColorBrush(Color.FromArgb(55, 76, 175, 80));

        private readonly object _hapticsLock = new object();
        private DynamicSettings _dynamicSettings = new DynamicSettings();
        private NCalcEngineBase _formulaEngine;
        private bool _dynamicSendPending;
        private readonly HashSet<string> _pendingManualValues = new HashSet<string>();
        private DateTime _nextDynamicSendAttempt;
        private bool _activeShifterAssemblyAvailable;
        private BdhNativeProfileSettings _nativeProfiles;
        private BdhNativeProfile _loadedNativeProfile;
        private ConditionGroup _selectedConditionGroup;
        private Border _selectedConditionGroupBorder;
        private ConditionalValue _selectedConditionGroupSetting;
        private ValueBlock _selectedValueBlock;
        private Border _selectedValueBlockBorder;
        private ConditionalValue _selectedValueBlockSetting;
        private List<ValueBlock> _selectedValueBlockValues;
        private List<ConditionGroup> _selectedValueBlockGroups;
        private List<string> _selectedValueBlockOrder;
        private Panel _selectedValueBlockPanel;
        private readonly Dictionary<ConditionGroup, SHRoundedStackContainer> _conditionGroupPanels =
            new Dictionary<ConditionGroup, SHRoundedStackContainer>();
        private readonly Dictionary<ConditionGroup, StackPanel> _conditionGroupPanelsForChildren =
            new Dictionary<ConditionGroup, StackPanel>();
        private readonly Dictionary<ConditionGroup, StackPanel> _valueBlockPanels =
            new Dictionary<ConditionGroup, StackPanel>();

        private static Brush GetSimHubAccentBrush()
        {
            var application = Application.Current;
            if (application != null)
            {
                string[] keys =
                {
                    "AccentColorBrush", "AccentBrush", "HighlightBrush", "PrimaryBrush",
                    "MahApps.Brushes.Accent", "MahApps.Brushes.Highlight",
                    "ControlAccentBrush", "SelectedColorBrush"
                };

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

                foreach (ResourceDictionary dictionary in application.Resources.MergedDictionaries)
                {
                    foreach (string key in keys)
                    {
                        if (dictionary.Contains(key) && dictionary[key] is Brush brush)
                        {
                            return brush;
                        }
                        if (dictionary.Contains(key) && dictionary[key] is Color color)
                        {
                            return new SolidColorBrush(color);
                        }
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
            var content = new StackPanel { Margin = new Thickness(24), MinWidth = 760 };
            var refreshValues = new List<Action<DeviceSettings>>();
            var settingsRefresh = new List<Action<DeviceSettings>>();
            int seenProfileVersion = _profileVersion;
            Action<string> buildSettings = null;
            buildSettings = status =>
            {
                lock (_hapticsLock)
                {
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
            lock (_hapticsLock)
            {
                DevicePlugin bdhPlugin = pluginManager.GetPlugin<DevicePlugin>();
                if (bdhPlugin == null || bdhPlugin.Settings == null)
                {
                    foreach (ConditionalValue setting in _dynamicSettings.Values.Values)
                    {
                        if (setting != null)
                        {
                            setting.ActiveCondition = null;
                        }
                    }
                    return;
                }

                bool changed = UpdateDynamicSettings(bdhPlugin.Settings);
                _dynamicSendPending |= changed;
                if (_dynamicSendPending && DateTime.UtcNow >= _nextDynamicSendAttempt)
                {
                    if (SendSettings(bdhPlugin, "dynamic settings"))
                    {
                        _dynamicSendPending = false;
                    }
                    else
                    {
                        _nextDynamicSendAttempt = DateTime.UtcNow.AddSeconds(1);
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
                block.BorderBrush = valid ? GetSimHubAccentBrush() : null;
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
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(66) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });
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
            Grid.SetColumn(expand, 4);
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
            Grid.SetColumn(autoUpdatePanel, 3);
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
                            currentInput.Value = clampedValue;
                            slider.Value = clampedValue;
                        }
                        finally
                        {
                            updatingCurrentControls = false;
                        }
                        SendSettingToOfficialPlugin(name, clampedValue);
                    }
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
            conditionsSection.PreviewMouseLeftButtonDown += (sender, args) =>
            {
                if (!args.Handled)
                {
                    ClearBlockSelection();
                }
            };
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

            var addButtons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(32, 0, 0, 8)
            };

            var conditionsPanel = new SHRoundedStackContainer
            {
                Orientation = Orientation.Vertical,
                SeparatorThickness = 0,
                Margin = new Thickness(0, 0, 0, 8)
            };
            refreshValues.Add(settings =>
            {
                foreach (Grid row in conditionsPanel.Children)
                {
                    var condition = (Condition)row.Tag;
                    row.Background = settings != null && condition.Enabled &&
                        ReferenceEquals(setting.ActiveCondition, condition)
                        ? CreateAccentTintBrush()
                        : new SolidColorBrush(Color.FromRgb(52, 52, 52));
                }
            });

            foreach (var condition in setting.Conditions)
            {
                AddConditionEditor(conditionsPanel, name, setting, setting.Conditions, condition, isBoolean);
            }
            AttachConditionPanelDrop(conditionsPanel, setting.Conditions, setting);
            
            var addValueButton = new SHButtonSecondary
            {
                Content = SLoc.GetValue("BDHEnhancedControls_AddValue", "Add value"),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                Padding = new Thickness(8, 4, 8, 4),
                Margin = new Thickness(0, 0, 8, 0)
            };
            var rootBlocksPanel = new StackPanel
            {
                Background = Brushes.Transparent,
                MinHeight = 24,
                Margin = new Thickness(0, 0, 0, 8)
            };
            if (setting.BlockOrder == null) { setting.BlockOrder = new List<string>(); }
            foreach (object orderedBlock in GetOrderedBlocks(setting.Values, setting.Groups, setting.BlockOrder))
            {
                if (orderedBlock is ValueBlock valueBlock)
                {
                    AddValueBlockEditor(rootBlocksPanel, name, setting, setting.Values, setting.Groups, setting.BlockOrder, valueBlock, isBoolean);
                }
                else if (orderedBlock is ConditionGroup group)
                {
                    AddConditionGroupEditor(rootBlocksPanel, name, setting, setting.Values, setting.Groups, setting.BlockOrder, group, isBoolean);
                }
            }
            AttachBlockPanelDrop(rootBlocksPanel, setting.Values, setting.Groups, setting.BlockOrder);

            addValueButton.Click += (sender, args) =>
            {
                lock (_hapticsLock)
                {
                    var valueBlock = new ValueBlock
                    {
                        Name = isBoolean ? "Boolean value" : "Value",
                        Type = ValueBlockType.Fixed
                    };

                    if (_selectedConditionGroup != null &&
                        ReferenceEquals(_selectedConditionGroupSetting, setting) &&
                        _valueBlockPanels.TryGetValue(_selectedConditionGroup, out StackPanel selectedPanel))
                    {
                        if (_selectedConditionGroup.Values == null)
                        {
                            _selectedConditionGroup.Values = new List<ValueBlock>();
                        }
                        _selectedConditionGroup.Values.Add(valueBlock);
                        if (_selectedConditionGroup.BlockOrder == null) { _selectedConditionGroup.BlockOrder = new List<string>(); }
                        _selectedConditionGroup.BlockOrder.Add(valueBlock.Id);
                        AddValueBlockEditor(selectedPanel, name, setting, _selectedConditionGroup.Values, _selectedConditionGroup.Groups, _selectedConditionGroup.BlockOrder, valueBlock, isBoolean);
                    }
                    else if (_selectedValueBlock != null &&
                        ReferenceEquals(_selectedValueBlockSetting, setting) &&
                        _selectedValueBlockPanel != null && _selectedValueBlockValues != null &&
                        _selectedValueBlockGroups != null && _selectedValueBlockOrder != null)
                    {
                        int orderIndex = GetBlockIndexAfter(_selectedValueBlockOrder, _selectedValueBlock.Id);
                        int valueIndex = GetTypedIndexForBlockOrder(_selectedValueBlockValues,
                            _selectedValueBlockOrder, orderIndex, item => item.Id);
                        _selectedValueBlockValues.Insert(valueIndex, valueBlock);
                        _selectedValueBlockOrder.Insert(orderIndex, valueBlock.Id);
                        Panel selectedValuePanel = _selectedValueBlockPanel;
                        Border selectedBorder = _selectedValueBlockBorder;
                        AddValueBlockEditor(selectedValuePanel, name, setting, _selectedValueBlockValues,
                            _selectedValueBlockGroups, _selectedValueBlockOrder, valueBlock, isBoolean);
                        InsertLastVisualChildAfter(selectedValuePanel, selectedBorder);
                    }
                    else
                    {
                        if (setting.Values == null)
                        {
                            setting.Values = new List<ValueBlock>();
                        }
                        setting.Values.Add(valueBlock);
                        setting.BlockOrder.Add(valueBlock.Id);
                        AddValueBlockEditor(rootBlocksPanel, name, setting, setting.Values, setting.Groups, setting.BlockOrder, valueBlock, isBoolean);
                    }
                    setting.ActiveCondition = null;
                }
            };
            
            var groupsPanel = rootBlocksPanel;

            var addGroupButton = new SHButtonSecondary
            {
                Content = SLoc.GetValue("BDHEnhancedControls_AddGroup", "Add group"),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                Padding = new Thickness(8, 4, 8, 4)
            };
            addGroupButton.Click += (sender, args) =>
            {
                lock (_hapticsLock)
                {
                    var newGroup = new ConditionGroup();
                    if (_selectedConditionGroup != null &&
                        ReferenceEquals(_selectedConditionGroupSetting, setting) &&
                        _conditionGroupPanelsForChildren.TryGetValue(_selectedConditionGroup, out StackPanel selectedPanel))
                    {
                        if (_selectedConditionGroup.Groups == null)
                        {
                            _selectedConditionGroup.Groups = new List<ConditionGroup>();
                        }
                        _selectedConditionGroup.Groups.Add(newGroup);
                        if (_selectedConditionGroup.BlockOrder == null) { _selectedConditionGroup.BlockOrder = new List<string>(); }
                        _selectedConditionGroup.BlockOrder.Add(newGroup.Id);
                        AddConditionGroupEditor(selectedPanel, name, setting, _selectedConditionGroup.Values, _selectedConditionGroup.Groups, _selectedConditionGroup.BlockOrder, newGroup, isBoolean);
                    }
                    else if (_selectedValueBlock != null &&
                        ReferenceEquals(_selectedValueBlockSetting, setting) &&
                        _selectedValueBlockPanel != null && _selectedValueBlockGroups != null &&
                        _selectedValueBlockValues != null && _selectedValueBlockOrder != null)
                    {
                        int orderIndex = GetBlockIndexAfter(_selectedValueBlockOrder, _selectedValueBlock.Id);
                        int groupIndex = GetTypedIndexForBlockOrder(_selectedValueBlockGroups,
                            _selectedValueBlockOrder, orderIndex, item => item.Id);
                        _selectedValueBlockGroups.Insert(groupIndex, newGroup);
                        _selectedValueBlockOrder.Insert(orderIndex, newGroup.Id);
                        Panel selectedValuePanel = _selectedValueBlockPanel;
                        Border selectedBorder = _selectedValueBlockBorder;
                        AddConditionGroupEditor(selectedValuePanel, name, setting, _selectedValueBlockValues,
                            _selectedValueBlockGroups, _selectedValueBlockOrder, newGroup, isBoolean);
                        InsertLastVisualChildAfter(selectedValuePanel, selectedBorder);
                    }
                    else
                    {
                        if (setting.Groups == null)
                        {
                            setting.Groups = new List<ConditionGroup>();
                        }
                        setting.Groups.Add(newGroup);
                        if (setting.BlockOrder == null) { setting.BlockOrder = new List<string>(); }
                        setting.BlockOrder.Add(newGroup.Id);
                        AddConditionGroupEditor(groupsPanel, name, setting, setting.Values, setting.Groups, setting.BlockOrder, newGroup, isBoolean);
                    }
                    setting.ActiveCondition = null;
                }
            };

            addButtons.Children.Add(addValueButton);
            addButtons.Children.Add(addGroupButton);
            conditionsSection.Children.Add(addButtons);
            conditionsSection.Children.Add(rootBlocksPanel);
            conditionsSection.Children.Add(conditionsPanel);
            conditionsSection.Children.Add(conditionActions);
        }

        private static Brush CreateAccentTintBrush()
        {
            Brush accent = GetSimHubAccentBrush();
            SolidColorBrush solid = accent as SolidColorBrush;
            if (solid == null)
            {
                return new SolidColorBrush(Color.FromArgb(95, 76, 175, 80));
            }

            Color color = solid.Color;
            return new SolidColorBrush(Color.FromArgb(95, color.R, color.G, color.B));
        }

        private static Grid CreateConditionRow()
        {
            var row = new Grid
            {
                Margin = new Thickness(0, 0, 0, 5),
                MinHeight = 42,
                Background = new SolidColorBrush(Color.FromRgb(52, 52, 52))
            };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(32) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(50) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 0 });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star), MinWidth = 0 });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });
            return row;
        }

        private void SelectBlock(ConditionalValue setting, ConditionGroup group, Border border)
        {
            ClearBlockSelection();
            _selectedConditionGroup = group;
            _selectedConditionGroupSetting = setting;
            _selectedConditionGroupBorder = border;
            border.BorderBrush = GetSimHubAccentBrush();
        }

        private void SelectValueBlock(ConditionalValue setting, ValueBlock value,
            List<ValueBlock> values, List<ConditionGroup> groups, List<string> blockOrder,
            Panel parent, Border border)
        {
            ClearBlockSelection();
            _selectedValueBlock = value;
            _selectedValueBlockBorder = border;
            _selectedValueBlockSetting = setting;
            _selectedValueBlockValues = values;
            _selectedValueBlockGroups = groups;
            _selectedValueBlockOrder = blockOrder;
            _selectedValueBlockPanel = parent;
            border.BorderBrush = GetSimHubAccentBrush();
        }

        private void ClearBlockSelection()
        {
            if (_selectedConditionGroupBorder != null)
            {
                _selectedConditionGroupBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(82, 82, 82));
            }
            _selectedConditionGroup = null;
            _selectedConditionGroupSetting = null;
            _selectedConditionGroupBorder = null;
            if (_selectedValueBlockBorder != null)
            {
                _selectedValueBlockBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(82, 82, 82));
            }
            _selectedValueBlock = null;
            _selectedValueBlockSetting = null;
            _selectedValueBlockValues = null;
            _selectedValueBlockGroups = null;
            _selectedValueBlockOrder = null;
            _selectedValueBlockPanel = null;
        }

        private static string RegisterDragPayload(object payload)
        {
            string token = Guid.NewGuid().ToString("N");
            lock (DragPayloadLock)
            {
                DragPayloads[token] = payload;
            }
            return token;
        }

        private static T ResolveDragPayload<T>(IDataObject data, string format) where T : class
        {
            if (data == null || !data.GetDataPresent(format, false))
            {
                return null;
            }

            string token = data.GetData(format, false) as string;
            if (string.IsNullOrEmpty(token))
            {
                return null;
            }

            lock (DragPayloadLock)
            {
                return DragPayloads.TryGetValue(token, out object payload) ? payload as T : null;
            }
        }

        private static void ReleaseDragPayload(string token)
        {
            if (string.IsNullOrEmpty(token))
            {
                return;
            }

            lock (DragPayloadLock)
            {
                DragPayloads.Remove(token);
            }
        }

        private static int GetBlockIndexAfter(List<string> blockOrder, string blockId)
        {
            int index = blockOrder == null ? -1 : blockOrder.IndexOf(blockId);
            return index < 0 ? (blockOrder == null ? 0 : blockOrder.Count) : index + 1;
        }

        private static int GetTypedIndexForBlockOrder<T>(IList<T> items, List<string> blockOrder,
            int blockOrderIndex, Func<T, string> getId)
        {
            if (items == null || blockOrder == null || getId == null)
            {
                return 0;
            }

            int count = 0;
            int end = Math.Min(blockOrderIndex, blockOrder.Count);
            for (int index = 0; index < end; index++)
            {
                if (items.Any(item => getId(item) == blockOrder[index]))
                {
                    count++;
                }
            }
            return count;
        }

        private static void InsertLastVisualChildAfter(Panel panel, Border reference)
        {
            if (panel == null || reference == null || panel.Children.Count < 2)
            {
                return;
            }

            int sourceIndex = panel.Children.Count - 1;
            UIElement child = panel.Children[sourceIndex];
            panel.Children.RemoveAt(sourceIndex);
            int referenceIndex = panel.Children.IndexOf(reference);
            int insertIndex = referenceIndex < 0 ? panel.Children.Count : referenceIndex + 1;
            panel.Children.Insert(insertIndex, child);
        }

        private void AddConditionGroupEditor(Panel parent, string settingName, ConditionalValue setting,
            List<ValueBlock> siblingValues, List<ConditionGroup> groups, List<string> blockOrder,
            ConditionGroup group, bool isBoolean)
        {
            if (group == null)
            {
                return;
            }

            var border = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(46, 46, 46)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(82, 82, 82)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(8),
                Margin = new Thickness(0, 0, 0, 8),
                Tag = group
            };
            border.MouseLeftButtonDown += (sender, args) =>
            {
                lock (_hapticsLock)
                {
                    SelectBlock(setting, group, border);
                    args.Handled = true;
                }
            };

            var layout = new Grid();
            layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
            layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(50) });
            layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 140 });
            layout.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });
            layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });

            var dragHandle = new TextBlock
            {
                Text = "⠿",
                FontSize = 18,
                Cursor = Cursors.SizeAll,
                Background = Brushes.Transparent,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = SLoc.GetValue("BDHEnhancedControls_ReorderGroup", "Drag to reorder this group")
            };
            System.Windows.Automation.AutomationProperties.SetName(dragHandle,
                SLoc.GetValue("BDHEnhancedControls_ReorderGroup", "Drag to reorder this group"));
            Point groupDragStart = new Point();
            dragHandle.PreviewMouseLeftButtonDown += (sender, args) =>
            {
                groupDragStart = args.GetPosition(dragHandle);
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
                if (Math.Abs(position.X - groupDragStart.X) < SystemParameters.MinimumHorizontalDragDistance &&
                    Math.Abs(position.Y - groupDragStart.Y) < SystemParameters.MinimumVerticalDragDistance)
                {
                    return;
                }

                dragHandle.ReleaseMouseCapture();
                var payload = new ConditionGroupDragPayload(group, siblingValues, groups, blockOrder, border);
                string token = RegisterDragPayload(payload);
                var data = new DataObject();
                data.SetData(ConditionGroupDragFormat, token, false);
                try
                {
                    DragDrop.DoDragDrop(dragHandle, data, DragDropEffects.Move);
                }
                finally
                {
                    ReleaseDragPayload(token);
                }
                args.Handled = true;
            };
            dragHandle.PreviewMouseLeftButtonUp += (sender, args) => dragHandle.ReleaseMouseCapture();
            Grid.SetColumn(dragHandle, 0);
            layout.Children.Add(dragHandle);

            var enabled = new SHToggleCheckbox
            {
                IsChecked = group.Enabled,
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = SLoc.GetValue("BDHEnhancedControls_ConditionGroupEnabled", "Condition group enabled")
            };
            enabled.Checked += (sender, args) => { lock (_hapticsLock) { group.Enabled = true; setting.ActiveCondition = null; } };
            enabled.Unchecked += (sender, args) => { lock (_hapticsLock) { group.Enabled = false; setting.ActiveCondition = null; } };
            Grid.SetColumn(enabled, 1);
            layout.Children.Add(enabled);

            var nameBox = new TextBox
            {
                Text = group.Name,
                Margin = new Thickness(0, 0, 8, 0),
                MinHeight = 30,
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = SLoc.GetValue("BDHEnhancedControls_ConditionGroupName", "Condition group name")
            };
            nameBox.TextChanged += (sender, args) =>
            {
                lock (_hapticsLock)
                {
                    group.Name = nameBox.Text;
                }
            };
            Grid.SetColumn(nameBox, 2);
            layout.Children.Add(nameBox);

            var titleActions = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Visibility = Visibility.Collapsed,
                VerticalAlignment = VerticalAlignment.Center
            };

            var rename = new SHButtonChromeless
            {
                Content = new SHMaterialIconContentControl
                {
                    Kind = PackIconMaterialKind.PencilOutline,
                    IconSize = 16
                },
                ToolTip = SLoc.GetValue("BDHEnhancedControls_Rename", "Rename")
            };
            rename.Click += (sender, args) =>
            {
                nameBox.Focus();
                nameBox.SelectAll();
            };

            var duplicate = new SHButtonChromeless
            {
                Content = new SHMaterialIconContentControl
                {
                    Kind = PackIconMaterialKind.ContentDuplicate,
                    IconSize = 16
                },
                ToolTip = SLoc.GetValue("BDHEnhancedControls_Duplicate", "Duplicate")
            };
            duplicate.Click += (sender, args) =>
            {
                lock (_hapticsLock)
                {
                    var copy = CloneConditionGroup(group);
                    copy.Name = group.Name + " copy";
                    int index = groups.IndexOf(group);
                    groups.Insert(index + 1, copy);
                    AddConditionGroupEditor(parent, settingName, setting, siblingValues, groups, blockOrder, copy, isBoolean);
                }
            };

            titleActions.Children.Add(rename);
            titleActions.Children.Add(duplicate);
            Grid.SetColumn(titleActions, 3);
            layout.Children.Add(titleActions);

            nameBox.MouseEnter += (sender, args) => titleActions.Visibility = Visibility.Visible;
            layout.MouseLeave += (sender, args) => titleActions.Visibility = Visibility.Collapsed;

            var delete = new SHButtonChromeless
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
            Grid.SetColumn(delete, 4);
            delete.Click += (sender, args) =>
            {
                lock (_hapticsLock)
                {
                    groups.Remove(group);
                    setting.ActiveCondition = null;
                    _conditionGroupPanels.Remove(group);
                    _conditionGroupPanelsForChildren.Remove(group);
                    if (ReferenceEquals(_selectedConditionGroup, group))
                    {
                        _selectedConditionGroup = null;
                        _selectedConditionGroupSetting = null;
                        _selectedConditionGroupBorder = null;
                    }
                    parent.Children.Remove(border);
                }
            };
            layout.Children.Add(delete);

            var expander = new SHExpander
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
                ToolTip = SLoc.GetValue("BDHEnhancedControls_ExpandGroup", "Expand or collapse group")
            };
            expander.SetBinding(Expander.IsExpandedProperty, new Binding("IsExpanded")
            {
                Source = group,
                Mode = BindingMode.TwoWay
            });
            Grid.SetColumn(expander, 5);
            layout.Children.Add(expander);

            var outer = new StackPanel();
            outer.Children.Add(layout);

            var groupFormulaRow = new Grid
            {
                Margin = new Thickness(28, 4, 28, 4)
            };
            groupFormulaRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(140) });
            groupFormulaRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 180 });

            var groupFormula = new FormulaPicker
            {
                Expression = group.ConditionFormula,
                NCalcEngine = _formulaEngine,
                EditPropertyName = settingName + "_GroupCondition",
                MinHeight = 30,
                MaxHeight = 90,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(groupFormula, 0);
            Grid.SetColumnSpan(groupFormula, 2);
            groupFormulaRow.Children.Add(groupFormula);

            DependencyPropertyDescriptor.FromProperty(FormulaPickerBase.ExpressionProperty, typeof(FormulaPicker))
                .AddValueChanged(groupFormula, (sender, args) =>
                {
                    lock (_hapticsLock)
                    {
                        group.ConditionFormula = groupFormula.Expression;
                        setting.ActiveCondition = null;
                    }
                });

            outer.Children.Add(groupFormulaRow);

            var details = new StackPanel
            {
                Margin = new Thickness(20, 8, 0, 0)
            };
            details.SetBinding(UIElement.VisibilityProperty, new Binding("IsExpanded")
            {
                Source = expander,
                Converter = new BooleanToVisibilityConverter()
            });

            var nestedBlocksPanel = new StackPanel
            {
                Background = Brushes.Transparent,
                MinHeight = 36,
                Margin = new Thickness(20, 8, 0, 0)
            };
            details.Children.Add(nestedBlocksPanel);

            var nestedDropZone = new Border
            {
                Height = 18,
                Background = Brushes.Transparent,
                IsHitTestVisible = true,
                AllowDrop = true,
                ToolTip = SLoc.GetValue("BDHEnhancedControls_DropIntoGroup", "Drop here to add inside this group")
            };
            nestedDropZone.DragOver += (sender, args) =>
            {
                bool supported = args.Data.GetDataPresent(ValueBlockDragFormat) ||
                    args.Data.GetDataPresent(ConditionGroupDragFormat);
                args.Effects = supported ? DragDropEffects.Move : DragDropEffects.None;
                nestedDropZone.Background = supported ? CreateAccentTintBrush() : Brushes.Transparent;
                args.Handled = true;
            };
            nestedDropZone.DragLeave += (sender, args) => nestedDropZone.Background = Brushes.Transparent;
            nestedDropZone.Drop += (sender, args) =>
            {
                if (args.Data.GetDataPresent(ValueBlockDragFormat))
                {
                    var payload = ResolveDragPayload<ValueBlockDragPayload>(args.Data, ValueBlockDragFormat);
                    args.Effects = MoveValueBlock(payload, nestedBlocksPanel, group.Values,
                        group.Groups, group.BlockOrder, null, false)
                        ? DragDropEffects.Move
                        : DragDropEffects.None;
                }
                else if (args.Data.GetDataPresent(ConditionGroupDragFormat))
                {
                    var payload = ResolveDragPayload<ConditionGroupDragPayload>(args.Data, ConditionGroupDragFormat);
                    args.Effects = !ContainsConditionGroup(payload == null ? null : payload.Group, group) &&
                        MoveConditionGroup(payload, nestedBlocksPanel, group.Values, group.Groups,
                            group.BlockOrder, null, false)
                        ? DragDropEffects.Move
                        : DragDropEffects.None;
                }
                else
                {
                    args.Effects = DragDropEffects.None;
                }
                nestedDropZone.Background = Brushes.Transparent;
                args.Handled = true;
            };
            nestedBlocksPanel.Children.Add(nestedDropZone);

            var valuePanel = nestedBlocksPanel;
            _valueBlockPanels[group] = valuePanel;
            var conditionsPanel = new SHRoundedStackContainer
            {
                Orientation = Orientation.Vertical,
                SeparatorThickness = 0,
                Margin = new Thickness(0, 0, 0, 8)
            };
            _conditionGroupPanels[group] = conditionsPanel;
            foreach (var condition in group.Conditions ?? new List<Condition>())
            {
                AddConditionEditor(conditionsPanel, settingName, setting, group.Conditions, condition, isBoolean);
            }
            AttachConditionPanelDrop(conditionsPanel, group.Conditions, setting);

            border.AllowDrop = true;
            border.DragOver += (sender, args) =>
            {
                double dropY = args.GetPosition(border).Y;
                bool intoGroup = dropY >= border.ActualHeight * 0.2 &&
                    dropY <= border.ActualHeight * 0.8;
                if (args.Data.GetDataPresent(ConditionGroupDragFormat))
                {
                    var payload = ResolveDragPayload<ConditionGroupDragPayload>(args.Data, ConditionGroupDragFormat);
                    args.Effects = payload != null && payload.Border != border
                        ? DragDropEffects.Move
                        : DragDropEffects.None;
                }
                else if (args.Data.GetDataPresent(ValueBlockDragFormat))
                {
                    var payload = ResolveDragPayload<ValueBlockDragPayload>(args.Data, ValueBlockDragFormat);
                    args.Effects = payload != null && payload.Border != border
                        ? DragDropEffects.Move
                        : DragDropEffects.None;
                }
                else if (args.Data.GetDataPresent(ConditionDragFormat))
                {
                    args.Effects = DragDropEffects.Move;
                }
                else
                {
                    args.Effects = DragDropEffects.None;
                }
                if (args.Effects == DragDropEffects.Move && !intoGroup)
                {
                    border.BorderThickness = new Thickness(1, dropY < border.ActualHeight / 2 ? 3 : 1,
                        1, dropY >= border.ActualHeight / 2 ? 3 : 1);
                }
                else
                {
                    border.BorderThickness = new Thickness(2);
                }
                args.Handled = true;
            };
            border.DragLeave += (sender, args) =>
                border.BorderThickness = new Thickness(1);
            border.Drop += (sender, args) =>
            {
                border.BorderThickness = new Thickness(0, 0, 0, 1);
                if (args.Data.GetDataPresent(ConditionGroupDragFormat))
                {
                    var payload = ResolveDragPayload<ConditionGroupDragPayload>(args.Data, ConditionGroupDragFormat);
                    double dropY = args.GetPosition(border).Y;
                    bool intoGroup = dropY >= border.ActualHeight * 0.2 &&
                        dropY <= border.ActualHeight * 0.8;
                    bool moved = intoGroup
                        ? !ContainsConditionGroup(payload == null ? null : payload.Group, group) &&
                            MoveConditionGroup(payload, _conditionGroupPanelsForChildren[group],
                                group.Values, group.Groups, group.BlockOrder, null, false)
                        : MoveConditionGroup(payload, parent, siblingValues, groups, blockOrder, border,
                            dropY >= border.ActualHeight / 2);
                    args.Effects = moved
                        ? DragDropEffects.Move
                        : DragDropEffects.None;
                }
                else if (args.Data.GetDataPresent(ValueBlockDragFormat))
                {
                    var payload = ResolveDragPayload<ValueBlockDragPayload>(args.Data, ValueBlockDragFormat);
                    double dropY = args.GetPosition(border).Y;
                    bool intoGroup = dropY >= border.ActualHeight * 0.2 &&
                        dropY <= border.ActualHeight * 0.8;
                    bool moved = intoGroup
                        ? MoveValueBlock(payload, _valueBlockPanels[group], group.Values,
                            group.Groups, group.BlockOrder, null, false)
                        : MoveValueBlock(payload, parent, siblingValues, groups, blockOrder, border,
                            dropY >= border.ActualHeight / 2);
                    args.Effects = moved
                        ? DragDropEffects.Move
                        : DragDropEffects.None;
                }
                else if (args.Data.GetDataPresent(ConditionDragFormat))
                {
                    var payload = ResolveDragPayload<ConditionDragPayload>(args.Data, ConditionDragFormat);
                    args.Effects = payload != null
                        ? MoveCondition(payload, conditionsPanel, group.Conditions, payload.Row, null, false)
                            ? DragDropEffects.Move
                            : DragDropEffects.None
                        : DragDropEffects.None;
                }
                args.Handled = true;
            };

            nestedBlocksPanel.Children.Add(conditionsPanel);

            var childGroupsPanel = nestedBlocksPanel;
            _conditionGroupPanelsForChildren[group] = childGroupsPanel;
            if (group.BlockOrder == null) { group.BlockOrder = new List<string>(); }
            foreach (object orderedBlock in GetOrderedBlocks(group.Values, group.Groups, group.BlockOrder))
            {
                if (orderedBlock is ValueBlock valueBlock)
                {
                    AddValueBlockEditor(nestedBlocksPanel, settingName, setting, group.Values, group.Groups, group.BlockOrder, valueBlock, isBoolean);
                }
                else if (orderedBlock is ConditionGroup child)
                {
                    AddConditionGroupEditor(nestedBlocksPanel, settingName, setting, group.Values, group.Groups, group.BlockOrder, child, isBoolean);
                }
            }
            AttachBlockPanelDrop(nestedBlocksPanel, group.Values, group.Groups, group.BlockOrder);

            outer.Children.Add(details);
            border.Child = outer;
            parent.Children.Add(border);
        }

        private static void AttachBlockPanelDrop(Panel targetPanel, List<ValueBlock> values,
            List<ConditionGroup> groups, List<string> blockOrder)
        {
            targetPanel.AllowDrop = true;
            targetPanel.DragOver += (sender, args) =>
            {
                bool supported = args.Data.GetDataPresent(ValueBlockDragFormat) ||
                    args.Data.GetDataPresent(ConditionGroupDragFormat);
                args.Effects = supported ? DragDropEffects.Move : DragDropEffects.None;
                args.Handled = true;
            };
            targetPanel.Drop += (sender, args) =>
            {
                if (args.Data.GetDataPresent(ValueBlockDragFormat))
                {
                    var payload = ResolveDragPayload<ValueBlockDragPayload>(args.Data, ValueBlockDragFormat);
                    args.Effects = MoveValueBlock(payload, targetPanel, values, groups, blockOrder, null, false)
                        ? DragDropEffects.Move
                        : DragDropEffects.None;
                }
                else if (args.Data.GetDataPresent(ConditionGroupDragFormat))
                {
                    var payload = ResolveDragPayload<ConditionGroupDragPayload>(args.Data, ConditionGroupDragFormat);
                    args.Effects = MoveConditionGroup(payload, targetPanel, values, groups, blockOrder, null, false)
                        ? DragDropEffects.Move
                        : DragDropEffects.None;
                }
                else
                {
                    args.Effects = DragDropEffects.None;
                }
                args.Handled = true;
            };
        }

        private static void AttachConditionPanelDrop(Panel targetPanel, List<Condition> targetConditions,
            ConditionalValue setting)
        {
            targetPanel.AllowDrop = true;
            targetPanel.PreviewDragOver += (sender, args) =>
            {
                var payload = ResolveDragPayload<ConditionDragPayload>(args.Data, ConditionDragFormat);
                if (payload == null)
                {
                    args.Effects = DragDropEffects.None;
                    return;
                }

                args.Effects = DragDropEffects.Move;
                args.Handled = true;
            };
            targetPanel.PreviewDrop += (sender, args) =>
            {
                var payload = ResolveDragPayload<ConditionDragPayload>(args.Data, ConditionDragFormat);
                if (payload == null)
                {
                    args.Effects = DragDropEffects.None;
                    return;
                }

                lock (setting)
                {
                    args.Effects = MoveCondition(payload, targetPanel, targetConditions, payload.Row, null, false)
                        ? DragDropEffects.Move
                        : DragDropEffects.None;
                }
                args.Handled = true;
            };
        }

        private void AddValueBlockEditor(Panel parent, string settingName, ConditionalValue setting,
            List<ValueBlock> values, List<ConditionGroup> siblingGroups, List<string> blockOrder,
            ValueBlock valueBlock, bool isBoolean)
        {
            if (valueBlock == null)
            {
                return;
            }

            var border = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(52, 52, 52)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(82, 82, 82)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5),
                Margin = new Thickness(0, 0, 0, 5),
                Padding = new Thickness(8),
                Tag = valueBlock
            };

            border.MouseLeftButtonDown += (sender, args) =>
            {
                lock (_hapticsLock)
                {
                    SelectValueBlock(setting, valueBlock, values, siblingGroups, blockOrder, parent, border);
                    args.Handled = true;
                }
            };

            var outer = new Grid();
            outer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            outer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var titleRow = new Grid { MinHeight = 34 };
            titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
            titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 140 });
            titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var dragHandle = new TextBlock
            {
                Text = "⠿",
                FontSize = 18,
                Cursor = Cursors.SizeAll,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            Point valueDragStart = new Point();
            dragHandle.PreviewMouseLeftButtonDown += (sender, args) =>
            {
                valueDragStart = args.GetPosition(dragHandle);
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
                if (Math.Abs(position.X - valueDragStart.X) < SystemParameters.MinimumHorizontalDragDistance &&
                    Math.Abs(position.Y - valueDragStart.Y) < SystemParameters.MinimumVerticalDragDistance)
                {
                    return;
                }

                dragHandle.ReleaseMouseCapture();
                var payload = new ValueBlockDragPayload(valueBlock, values, siblingGroups, blockOrder, border);
                string token = RegisterDragPayload(payload);
                var data = new DataObject();
                data.SetData(ValueBlockDragFormat, token, false);
                try
                {
                    DragDrop.DoDragDrop(dragHandle, data, DragDropEffects.Move);
                }
                finally
                {
                    ReleaseDragPayload(token);
                }
                args.Handled = true;
            };
            dragHandle.PreviewMouseLeftButtonUp += (sender, args) => dragHandle.ReleaseMouseCapture();
            Grid.SetColumn(dragHandle, 0);
            titleRow.Children.Add(dragHandle);

            var name = new TextBox
            {
                Text = valueBlock.Name,
                BorderThickness = new Thickness(0),
                Background = Brushes.Transparent,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            name.TextChanged += (sender, args) =>
            {
                lock (_hapticsLock)
                {
                    valueBlock.Name = name.Text;
                }
            };
            Grid.SetColumn(name, 1);
            titleRow.Children.Add(name);

            var actions = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Visibility = Visibility.Collapsed,
                VerticalAlignment = VerticalAlignment.Center
            };

            var rename = new SHButtonChromeless
            {
                Content = new SHMaterialIconContentControl
                {
                    Kind = PackIconMaterialKind.PencilOutline,
                    IconSize = 16
                },
                ToolTip = SLoc.GetValue("BDHEnhancedControls_Rename", "Rename")
            };
            rename.Click += (sender, args) =>
            {
                name.Visibility = Visibility.Visible;
                name.Focus();
                name.SelectAll();
            };

            var duplicate = new SHButtonChromeless
            {
                Content = new SHMaterialIconContentControl
                {
                    Kind = PackIconMaterialKind.ContentDuplicate,
                    IconSize = 16
                },
                ToolTip = SLoc.GetValue("BDHEnhancedControls_Duplicate", "Duplicate")
            };
            duplicate.Click += (sender, args) =>
            {
                lock (_hapticsLock)
                {
                    var copy = new ValueBlock
                    {
                        Name = valueBlock.Name + " copy",
                        Enabled = valueBlock.Enabled,
                        Type = valueBlock.Type,
                        FixedValue = valueBlock.FixedValue,
                        FixedBoolean = valueBlock.FixedBoolean,
                        Formula = valueBlock.Formula ?? new ExpressionValue("true", Interpreter.NCalc)
                    };
                    int index = values.IndexOf(valueBlock);
                    values.Insert(index + 1, copy);
                    AddValueBlockEditor(parent, settingName, setting, values, siblingGroups, blockOrder, copy, isBoolean);
                }
            };

            var delete = new SHButtonChromeless
            {
                Content = new SHMaterialIconContentControl
                {
                    Kind = PackIconMaterialKind.DeleteOutline,
                    IconSize = 16
                },
                ToolTip = SLoc.GetValue("BDHEnhancedControls_Delete", "Delete")
            };
            delete.Click += (sender, args) =>
            {
                lock (_hapticsLock)
                {
                    values.Remove(valueBlock);
                    parent.Children.Remove(border);
                }
            };

            actions.Children.Add(rename);
            actions.Children.Add(duplicate);
            actions.Children.Add(delete);
            Grid.SetColumn(actions, 2);
            titleRow.Children.Add(actions);

            titleRow.MouseEnter += (sender, args) => actions.Visibility = Visibility.Visible;
            titleRow.MouseLeave += (sender, args) => actions.Visibility = Visibility.Collapsed;
            Grid.SetRow(titleRow, 0);
            outer.Children.Add(titleRow);

            var editorRow = new Grid { Margin = new Thickness(28, 4, 0, 0) };
            editorRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(140) });
            editorRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 180 });

            var typePicker = new ComboBox
            {
                Height = 30,
                Margin = new Thickness(0, 0, 8, 0)
            };
            typePicker.Items.Add(SLoc.GetValue("BDHEnhancedControls_FixedValue", "Fixed value"));
            typePicker.Items.Add(SLoc.GetValue("BDHEnhancedControls_ValueFormula", "Formula"));
            typePicker.SelectedIndex = (int)valueBlock.Type;
            editorRow.Children.Add(typePicker);

            var fixedInput = isBoolean
                ? (UIElement)new SHToggleCheckbox
                {
                    IsChecked = valueBlock.FixedBoolean,
                    VerticalAlignment = VerticalAlignment.Center
                }
                : new NumericUpDown
                {
                    Value = valueBlock.FixedValue,
                    Minimum = MinimumSetting,
                    Maximum = MaximumSetting,
                    Interval = AdjustmentStep,
                    MinWidth = 180,
                    VerticalAlignment = VerticalAlignment.Center
                };

            var formulaInput = new FormulaPicker
            {
                Expression = valueBlock.Formula,
                NCalcEngine = _formulaEngine,
                EditPropertyName = settingName + "_ValueBlock",
                MinHeight = 30,
                MaxHeight = 90,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Center
            };

            Grid.SetColumn(fixedInput, 1);
            Grid.SetColumn(formulaInput, 1);
            editorRow.Children.Add(fixedInput);
            editorRow.Children.Add(formulaInput);

            if (valueBlock.Type == ValueBlockType.Fixed)
            {
                formulaInput.Visibility = Visibility.Collapsed;
            }
            else
            {
                fixedInput.Visibility = Visibility.Collapsed;
            }

            typePicker.SelectionChanged += (sender, args) =>
            {
                if (typePicker.SelectedIndex < 0)
                {
                    return;
                }
                valueBlock.Type = (ValueBlockType)typePicker.SelectedIndex;
                if (valueBlock.Type == ValueBlockType.Fixed)
                {
                    fixedInput.Visibility = Visibility.Visible;
                    formulaInput.Visibility = Visibility.Collapsed;
                }
                else
                {
                    fixedInput.Visibility = Visibility.Collapsed;
                    formulaInput.Visibility = Visibility.Visible;
                }
            };

            if (fixedInput is NumericUpDown numericInput)
            {
                numericInput.ValueChanged += (sender, args) =>
                {
                    lock (_hapticsLock)
                    {
                        valueBlock.FixedValue = (int)(numericInput.Value ?? valueBlock.FixedValue);
                    }
                };
            }
            else if (fixedInput is SHToggleCheckbox toggleInput)
            {
                toggleInput.Checked += (sender, args) => valueBlock.FixedBoolean = true;
                toggleInput.Unchecked += (sender, args) => valueBlock.FixedBoolean = false;
            }

            DependencyPropertyDescriptor.FromProperty(FormulaPickerBase.ExpressionProperty, typeof(FormulaPicker))
                .AddValueChanged(formulaInput, (sender, args) =>
                {
                    lock (_hapticsLock)
                    {
                        valueBlock.Formula = formulaInput.Expression;
                    }
                });

            Grid.SetRow(editorRow, 1);
            outer.Children.Add(editorRow);

            border.AllowDrop = true;
            border.PreviewDragOver += (sender, args) =>
            {
                if (args.Data.GetDataPresent(ValueBlockDragFormat) ||
                    args.Data.GetDataPresent(ConditionGroupDragFormat))
                {
                    args.Effects = DragDropEffects.Move;
                }
                else
                {
                    args.Effects = DragDropEffects.None;
                }
                args.Handled = true;
            };
            border.PreviewDrop += (sender, args) =>
            {
                if (args.Data.GetDataPresent(ValueBlockDragFormat))
                {
                    var payload = ResolveDragPayload<ValueBlockDragPayload>(args.Data, ValueBlockDragFormat);
                    args.Effects = MoveValueBlock(payload, parent, values, siblingGroups, blockOrder, border,
                        args.GetPosition(border).Y >= border.ActualHeight / 2)
                        ? DragDropEffects.Move
                        : DragDropEffects.None;
                }
                else if (args.Data.GetDataPresent(ConditionGroupDragFormat))
                {
                    var payload = ResolveDragPayload<ConditionGroupDragPayload>(args.Data, ConditionGroupDragFormat);
                    args.Effects = MoveConditionGroup(payload, parent, values, siblingGroups, blockOrder, border,
                        args.GetPosition(border).Y >= border.ActualHeight / 2)
                        ? DragDropEffects.Move
                        : DragDropEffects.None;
                }
                else
                {
                    args.Effects = DragDropEffects.None;
                }
                args.Handled = true;
            };

            border.Child = outer;
            parent.Children.Add(border);
        }

        private void AddConditionEditor(Panel parent, string settingName, ConditionalValue setting, Condition condition, bool isBoolean)
        {
            AddConditionEditor(parent, settingName, setting, setting.Conditions, condition, isBoolean);
        }

        private void AddConditionEditor(Panel parent, string settingName, ConditionalValue setting, List<Condition> conditions, Condition condition, bool isBoolean)
        {
            var conditionRow = CreateConditionRow();
            conditionRow.Tag = condition;
            conditionRow.AllowDrop = true;

            var dragHandle = new TextBlock
            {
                Text = "⠿",
                FontSize = 18,
                Cursor = Cursors.SizeAll,
                Background = Brushes.Transparent,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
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
                var payload = new ConditionDragPayload(condition, conditions, conditionRow, setting);
                string token = RegisterDragPayload(payload);
                var data = new DataObject();
                data.SetData(ConditionDragFormat, token, false);
                try
                {
                    DragDrop.DoDragDrop(dragHandle, data, DragDropEffects.Move);
                }
                finally
                {
                    ReleaseDragPayload(token);
                }
                args.Handled = true;
            };
            dragHandle.PreviewMouseLeftButtonUp += (sender, args) => dragHandle.ReleaseMouseCapture();
            conditionRow.Children.Add(dragHandle);

            var dropIndicator = new Border
            {
                Background = GetSimHubAccentBrush(),
                Height = 3,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false
            };
            Grid.SetColumnSpan(dropIndicator, 5);
            Panel.SetZIndex(dropIndicator, 1);
            conditionRow.PreviewDragOver += (sender, args) =>
            {
                var payload = ResolveDragPayload<ConditionDragPayload>(args.Data, ConditionDragFormat);
                var source = payload == null ? null : payload.Row;
                if (source == null)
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
                var payload = ResolveDragPayload<ConditionDragPayload>(args.Data, ConditionDragFormat);
                var source = payload == null ? null : payload.Row;
                bool afterTarget = args.GetPosition(conditionRow).Y >= conditionRow.ActualHeight / 2;
                lock (_hapticsLock)
                {
                    args.Effects = MoveCondition(payload, parent, conditions, source, conditionRow, afterTarget)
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
                    conditions.Remove(condition);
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

        private static bool MoveValueBlock(ValueBlockDragPayload payload, Panel targetPanel,
            List<ValueBlock> targetValues, List<ConditionGroup> targetGroups,
            List<string> targetOrder, Border target, bool afterTarget)
        {
            if (payload == null || payload.Border == null || payload.SourceValues == null ||
                payload.SourceOrder == null || targetPanel == null || targetValues == null ||
                targetGroups == null || targetOrder == null || payload.Border == target ||
                !payload.SourceValues.Contains(payload.Value))
            {
                return false;
            }

            return MoveMixedBlock(payload.Border, payload.Value.Id, payload.SourceValues,
                payload.SourceGroups, payload.SourceOrder, targetPanel, targetValues,
                targetGroups, targetOrder, target, afterTarget, payload.Value);
        }

        private static bool ContainsConditionGroup(ConditionGroup ancestor, ConditionGroup candidate)
        {
            if (ancestor == null || candidate == null)
            {
                return false;
            }
            if (ReferenceEquals(ancestor, candidate))
            {
                return true;
            }
            return (ancestor.Groups ?? new List<ConditionGroup>())
                .Any(child => ContainsConditionGroup(child, candidate));
        }

        private static bool MoveConditionGroup(ConditionGroupDragPayload payload, Panel targetPanel,
            List<ValueBlock> targetValues, List<ConditionGroup> targetGroups,
            List<string> targetOrder, Border target, bool afterTarget)
        {
            if (payload == null || payload.Border == null || payload.SourceGroups == null ||
                payload.SourceOrder == null || targetPanel == null || targetValues == null ||
                targetGroups == null || targetOrder == null || payload.Border == target ||
                !payload.SourceGroups.Contains(payload.Group))
            {
                return false;
            }

            return MoveMixedBlock(payload.Border, payload.Group.Id, payload.SourceValues,
                payload.SourceGroups, payload.SourceOrder, targetPanel, targetValues,
                targetGroups, targetOrder, target, afterTarget, payload.Group);
        }

        private static bool MoveMixedBlock(Border sourceBorder, string sourceId,
            List<ValueBlock> sourceValues, List<ConditionGroup> sourceGroups, List<string> sourceOrder,
            Panel targetPanel, List<ValueBlock> targetValues, List<ConditionGroup> targetGroups,
            List<string> targetOrder, Border target, bool afterTarget, object sourceBlock)
        {
            if (sourceValues == null || sourceGroups == null || sourceOrder == null ||
                targetValues == null || targetGroups == null || targetOrder == null)
            {
                return false;
            }

            string targetId = target == null ? null : GetBlockId(target.Tag);
            if (sourceId == targetId)
            {
                return false;
            }

            int orderIndex = targetId == null ? targetOrder.Count : targetOrder.IndexOf(targetId);
            if (orderIndex < 0)
            {
                orderIndex = targetOrder.Count;
            }
            else if (afterTarget)
            {
                orderIndex++;
            }

            int sourceOrderIndex = sourceOrder.IndexOf(sourceId);
            bool sameOrder = ReferenceEquals(sourceOrder, targetOrder);
            List<ValueBlock> sourceValueList = sourceValues;
            List<ConditionGroup> sourceGroupList = sourceGroups;

            if (sourceBlock is ValueBlock valueBlock)
            {
                if (!sourceValueList.Remove(valueBlock))
                {
                    return false;
                }
            }
            else if (sourceBlock is ConditionGroup conditionGroup)
            {
                if (!sourceGroupList.Remove(conditionGroup))
                {
                    return false;
                }
            }
            else
            {
                return false;
            }

            sourceOrder.Remove(sourceId);
            if (sameOrder && sourceOrderIndex >= 0 && sourceOrderIndex < orderIndex)
            {
                orderIndex--;
            }
            if (orderIndex < 0)
            {
                orderIndex = 0;
            }
            if (orderIndex > targetOrder.Count)
            {
                orderIndex = targetOrder.Count;
            }

            if (sourceBlock is ValueBlock movedValue)
            {
                int valueIndex = targetOrder.Take(orderIndex)
                    .Count(id => targetValues.Any(value => value.Id == id));
                targetValues.Insert(Math.Min(valueIndex, targetValues.Count), movedValue);
            }
            else
            {
                var movedGroup = (ConditionGroup)sourceBlock;
                int groupIndex = targetOrder.Take(orderIndex)
                    .Count(id => targetGroups.Any(group => group.Id == id));
                targetGroups.Insert(Math.Min(groupIndex, targetGroups.Count), movedGroup);
            }
            targetOrder.Insert(orderIndex, sourceId);

            Panel sourcePanel = sourceBorder.Parent as Panel;
            int visualIndex = target == null
                ? targetPanel.Children.Count
                : targetPanel.Children.IndexOf(target) + (afterTarget ? 1 : 0);
            if (sourcePanel == targetPanel)
            {
                int oldIndex = targetPanel.Children.IndexOf(sourceBorder);
                if (oldIndex >= 0 && oldIndex < visualIndex)
                {
                    visualIndex--;
                }
            }
            if (sourcePanel != null)
            {
                sourcePanel.Children.Remove(sourceBorder);
            }
            visualIndex = Math.Max(0, Math.Min(visualIndex, targetPanel.Children.Count));
            targetPanel.Children.Insert(visualIndex, sourceBorder);
            return true;
        }

        private static string GetBlockId(object block)
        {
            if (block is ValueBlock value)
            {
                return value.Id;
            }
            if (block is ConditionGroup group)
            {
                return group.Id;
            }
            return null;
        }

        private static bool MoveCondition(ConditionDragPayload payload, Panel targetPanel,
            List<Condition> targetConditions, Grid source, Grid target, bool afterTarget)
        {
            if (payload == null || payload.Row == null || payload.SourceConditions == null ||
                targetPanel == null || targetConditions == null)
            {
                return false;
            }

            if (ReferenceEquals(payload.SourceConditions, targetConditions) &&
                ReferenceEquals(payload.Row, target))
            {
                return false;
            }

            if (!payload.SourceConditions.Contains(payload.Condition))
            {
                return false;
            }

            int targetIndex = targetConditions.Count;
            if (target != null)
            {
                var targetCondition = target.Tag as Condition;
                int targetConditionIndex = targetCondition == null
                    ? -1
                    : targetConditions.IndexOf(targetCondition);
                if (targetConditionIndex >= 0)
                {
                    targetIndex = targetConditionIndex + (afterTarget ? 1 : 0);
                }
            }
            if (targetIndex < 0)
            {
                targetIndex = targetConditions.Count;
            }

            payload.SourceConditions.Remove(payload.Condition);
            if (targetIndex < 0)
            {
                targetIndex = targetConditions.Count;
            }
            targetConditions.Insert(targetIndex, payload.Condition);

            Panel sourcePanel = payload.Row.Parent as Panel;
            if (sourcePanel != null)
            {
                sourcePanel.Children.Remove(payload.Row);
            }

            if (target == null)
            {
                targetPanel.Children.Add(payload.Row);
            }
            else
            {
                int visualIndex = targetPanel.Children.IndexOf(target) + (afterTarget ? 1 : 0);
                if (visualIndex < 0)
                {
                    visualIndex = targetPanel.Children.Count;
                }
                targetPanel.Children.Insert(visualIndex, payload.Row);
            }

            if (payload.Setting != null)
            {
                payload.Setting.ActiveCondition = null;
            }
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
            foreach (var valueBlock in setting.Values ?? new List<ValueBlock>())
            {
                if (valueBlock == null || !valueBlock.Enabled)
                {
                    continue;
                }

                if (valueBlock.Type == ValueBlockType.Fixed)
                {
                    setting.ErrorReported = false;
                    return Clamp(valueBlock.FixedValue);
                }

                object result = EvaluateFormula(name, valueBlock.Formula);
                if (TryNumericValue(result, out double number))
                {
                    setting.ErrorReported = false;
                    return Clamp((int)Math.Round(number, MidpointRounding.AwayFromZero));
                }
                setting.ErrorReported = true;
            }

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

            foreach (var group in setting.Groups ?? new List<ConditionGroup>())
            {
                if (TryEvaluateConditionGroupNumeric(name, setting, group, out int groupValue))
                {
                    return groupValue;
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
            foreach (var valueBlock in setting.Values ?? new List<ValueBlock>())
            {
                if (valueBlock == null || !valueBlock.Enabled)
                {
                    continue;
                }

                if (valueBlock.Type == ValueBlockType.Fixed)
                {
                    setting.ErrorReported = false;
                    return valueBlock.FixedBoolean;
                }

                object result = EvaluateFormula(name, valueBlock.Formula);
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
                setting.ErrorReported = true;
            }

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

            foreach (var group in setting.Groups ?? new List<ConditionGroup>())
            {
                if (TryEvaluateConditionGroupBoolean(name, setting, group, out bool groupValue))
                {
                    return groupValue;
                }
            }

            return setting.DefaultBoolean;
        }

        private bool TryEvaluateConditionGroupNumeric(string name, ConditionalValue setting, ConditionGroup group, out int value)
        {
            value = setting.DefaultValue;
            if (group == null || !group.Enabled)
            {
                return false;
            }

            object conditionResult = EvaluateFormula(name, group.ConditionFormula);
            bool matched = conditionResult is bool matchedBoolean
                ? matchedBoolean
                : TryNumericValue(conditionResult, out double conditionNumber) && conditionNumber == 1;
            if (!matched)
            {
                return false;
            }

            foreach (var valueBlock in group.Values ?? new List<ValueBlock>())
            {
                if (valueBlock == null || !valueBlock.Enabled)
                {
                    continue;
                }

                if (valueBlock.Type == ValueBlockType.Fixed)
                {
                    value = Clamp(valueBlock.FixedValue);
                    setting.ErrorReported = false;
                    return true;
                }

                object result = EvaluateFormula(name, valueBlock.Formula);
                if (TryNumericValue(result, out double number))
                {
                    value = Clamp((int)Math.Round(number, MidpointRounding.AwayFromZero));
                    setting.ErrorReported = false;
                    return true;
                }
                setting.ErrorReported = true;
            }

            bool hasCandidate = false;

            foreach (var condition in group.Conditions ?? new List<Condition>())
            {
                if (condition == null || !condition.Enabled)
                {
                    continue;
                }

                if (EvaluateConditionTest(name, condition))
                {
                    if (group.MatchMode == ConditionMatchMode.AllMatch)
                    {
                        object result = EvaluateFormula(name, condition.ValueFormula);
                        if (TryNumericValue(result, out double number))
                        {
                            if (!hasCandidate)
                            {
                                value = (int)Math.Round(Math.Max(MinimumSetting, Math.Min(MaximumSetting, number)),
                                    MidpointRounding.AwayFromZero);
                                setting.ActiveCondition = condition;
                                setting.ErrorReported = false;
                                hasCandidate = true;
                            }
                        }
                        else
                        {
                            ReportFormulaError(name, condition, "value formula expected a finite number");
                            return false;
                        }
                    }
                    else
                    {
                        object result = EvaluateFormula(name, condition.ValueFormula);
                        if (TryNumericValue(result, out double number))
                        {
                            value = (int)Math.Round(Math.Max(MinimumSetting, Math.Min(MaximumSetting, number)),
                                MidpointRounding.AwayFromZero);
                            setting.ActiveCondition = condition;
                            setting.ErrorReported = false;
                            return true;
                        }

                        ReportFormulaError(name, condition, "value formula expected a finite number");
                        return false;
                    }
                }
                else if (group.MatchMode == ConditionMatchMode.AllMatch)
                {
                    return false;
                }
            }

            foreach (var child in group.Groups ?? new List<ConditionGroup>())
            {
                if (TryEvaluateConditionGroupNumeric(name, setting, child, out int childValue))
                {
                    if (group.MatchMode == ConditionMatchMode.AllMatch)
                    {
                        if (!hasCandidate)
                        {
                            value = childValue;
                            hasCandidate = true;
                        }
                    }
                    else
                    {
                        value = childValue;
                        return true;
                    }
                }
                else if (group.MatchMode == ConditionMatchMode.AllMatch)
                {
                    return false;
                }
            }

            return group.MatchMode == ConditionMatchMode.AllMatch && hasCandidate;
        }

        private bool TryEvaluateConditionGroupBoolean(string name, ConditionalValue setting, ConditionGroup group, out bool value)
        {
            value = setting.DefaultBoolean;
            if (group == null || !group.Enabled)
            {
                return false;
            }

            object conditionResult = EvaluateFormula(name, group.ConditionFormula);
            bool matched = conditionResult is bool matchedBoolean
                ? matchedBoolean
                : TryNumericValue(conditionResult, out double conditionNumber) && conditionNumber == 1;
            if (!matched)
            {
                return false;
            }

            foreach (var valueBlock in group.Values ?? new List<ValueBlock>())
            {
                if (valueBlock == null || !valueBlock.Enabled)
                {
                    continue;
                }

                if (valueBlock.Type == ValueBlockType.Fixed)
                {
                    value = valueBlock.FixedBoolean;
                    setting.ErrorReported = false;
                    return true;
                }

                object result = EvaluateFormula(name, valueBlock.Formula);
                if (result is bool resultBoolean)
                {
                    value = resultBoolean;
                    setting.ErrorReported = false;
                    return true;
                }
                if (TryNumericValue(result, out double number) && (number == 0 || number == 1))
                {
                    value = number == 1;
                    setting.ErrorReported = false;
                    return true;
                }
                setting.ErrorReported = true;
            }

            bool hasCandidate = false;

            foreach (var condition in group.Conditions ?? new List<Condition>())
            {
                if (condition == null || !condition.Enabled)
                {
                    continue;
                }

                if (EvaluateConditionTest(name, condition))
                {
                    if (group.MatchMode == ConditionMatchMode.AllMatch)
                    {
                        object result = EvaluateFormula(name, condition.ValueFormula);
                        if (result is bool boolean)
                        {
                            if (!hasCandidate)
                            {
                                value = boolean;
                                setting.ActiveCondition = condition;
                                setting.ErrorReported = false;
                                hasCandidate = true;
                            }
                        }
                        else if (TryNumericValue(result, out double number) && (number == 0 || number == 1))
                        {
                            if (!hasCandidate)
                            {
                                value = number == 1;
                                setting.ActiveCondition = condition;
                                setting.ErrorReported = false;
                                hasCandidate = true;
                            }
                        }
                        else
                        {
                            ReportFormulaError(name, condition, "value formula expected true, false, 1 or 0");
                            return false;
                        }
                    }
                    else
                    {
                        object result = EvaluateFormula(name, condition.ValueFormula);
                        if (result is bool boolean)
                        {
                            value = boolean;
                            setting.ActiveCondition = condition;
                            setting.ErrorReported = false;
                            return true;
                        }
                        if (TryNumericValue(result, out double number) && (number == 0 || number == 1))
                        {
                            value = number == 1;
                            setting.ActiveCondition = condition;
                            setting.ErrorReported = false;
                            return true;
                        }

                        ReportFormulaError(name, condition, "value formula expected true, false, 1 or 0");
                        return false;
                    }
                }
                else if (group.MatchMode == ConditionMatchMode.AllMatch)
                {
                    return false;
                }
            }

            foreach (var child in group.Groups ?? new List<ConditionGroup>())
            {
                if (TryEvaluateConditionGroupBoolean(name, setting, child, out bool childValue))
                {
                    if (group.MatchMode == ConditionMatchMode.AllMatch)
                    {
                        if (!hasCandidate)
                        {
                            value = childValue;
                            hasCandidate = true;
                        }
                    }
                    else
                    {
                        value = childValue;
                        return true;
                    }
                }
                else if (group.MatchMode == ConditionMatchMode.AllMatch)
                {
                    return false;
                }
            }

            return group.MatchMode == ConditionMatchMode.AllMatch && hasCandidate;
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

        private static void ReportFormulaError(string name, DynamicValue setting, string reason)
        {
            if (!setting.ErrorReported)
            {
                SimHub.Logging.Current.Error(
                    "BDH Active Shifter – Enhanced Controls: invalid dynamic value for " + name + ": " + reason + ".");
                setting.ErrorReported = true;
            }
        }

        internal static void MigrateLegacyConditionsToGroups(ConditionalValue setting)
        {
            if (setting == null)
            {
                return;
            }

            if (setting.Conditions != null && setting.Conditions.Count > 0)
            {
                foreach (var condition in setting.Conditions.Where(condition => condition != null).ToList())
                {
                    var group = new ConditionGroup
                    {
                        Name = "Condition",
                        ConditionFormula = condition.ConditionFormula,
                        IsExpanded = true
                    };
                    group.Values.Add(new ValueBlock
                    {
                        Name = "Value",
                        Enabled = condition.Enabled,
                        Type = ValueBlockType.Formula,
                        Formula = condition.ValueFormula
                    });
                    setting.Groups.Add(group);
                }
                setting.Conditions.Clear();
            }
        }

        private static List<ValueBlock> CloneValueBlocks(List<ValueBlock> values)
        {
            if (values == null)
            {
                return new List<ValueBlock>();
            }

            return values.Where(value => value != null).Select(value => new ValueBlock
            {
                Id = string.IsNullOrEmpty(value.Id) ? Guid.NewGuid().ToString("N") : value.Id,
                Name = value.Name,
                Enabled = value.Enabled,
                Type = value.Type,
                FixedValue = value.FixedValue,
                FixedBoolean = value.FixedBoolean,
                Formula = value.Formula
            }).ToList();
        }

        private static List<object> GetOrderedBlocks(List<ValueBlock> values,
            List<ConditionGroup> groups, List<string> blockOrder)
        {
            if (blockOrder == null)
            {
                blockOrder = new List<string>();
            }

            var result = new List<object>();
            foreach (string id in blockOrder)
            {
                if (string.IsNullOrEmpty(id))
                {
                    continue;
                }

                ValueBlock value = (values ?? new List<ValueBlock>())
                    .FirstOrDefault(item => item != null && item.Id == id);
                if (value != null)
                {
                    result.Add(value);
                    continue;
                }

                ConditionGroup group = (groups ?? new List<ConditionGroup>())
                    .FirstOrDefault(item => item != null && item.Id == id);
                if (group != null)
                {
                    result.Add(group);
                }
            }

            foreach (ValueBlock value in values ?? new List<ValueBlock>())
            {
                if (value != null && !blockOrder.Contains(value.Id))
                {
                    blockOrder.Add(value.Id);
                    result.Add(value);
                }
            }

            foreach (ConditionGroup group in groups ?? new List<ConditionGroup>())
            {
                if (group != null && !blockOrder.Contains(group.Id))
                {
                    blockOrder.Add(group.Id);
                    result.Add(group);
                }
            }

            return result;
        }

        private static bool HasConditions(ConditionalValue setting)
        {
            if (setting.Conditions != null && setting.Conditions.Count > 0)
            {
                return true;
            }

            if (setting.Values != null && setting.Values.Any(value => value != null && value.Enabled))
            {
                return true;
            }

            return setting.Groups != null && setting.Groups.Any(group => HasConditionGroupRules(group));
        }

        private static bool HasConditionGroupRules(ConditionGroup group)
        {
            if (group == null || !group.Enabled)
            {
                return false;
            }

            if (group.Conditions != null && group.Conditions.Any(condition => condition != null))
            {
                return true;
            }

            if (group.Values != null && group.Values.Any(value => value != null && value.Enabled))
            {
                return true;
            }

            return group.Groups != null && group.Groups.Any(child => HasConditionGroupRules(child));
        }

        private static List<ConditionGroup> CloneConditionGroups(List<ConditionGroup> groups)
        {
            if (groups == null)
            {
                return new List<ConditionGroup>();
            }

            return groups.Where(group => group != null).Select(group => new ConditionGroup
            {
                Id = string.IsNullOrEmpty(group.Id) ? Guid.NewGuid().ToString("N") : group.Id,
                Name = group.Name,
                Enabled = group.Enabled,
                IsExpanded = group.IsExpanded,
                MatchMode = group.MatchMode,
                ConditionFormula = group.ConditionFormula,
                Conditions = (group.Conditions ?? new List<Condition>())
                    .Where(condition => condition != null).Select(CloneCondition).ToList(),
                Groups = CloneConditionGroups(group.Groups),
                Values = CloneValueBlocks(group.Values),
                BlockOrder = group.BlockOrder == null
                    ? new List<string>()
                    : new List<string>(group.BlockOrder)
            }).ToList();
        }

        private static ConditionGroup CloneConditionGroup(ConditionGroup group)
        {
            if (group == null)
            {
                return new ConditionGroup();
            }

            return (CloneConditionGroups(new List<ConditionGroup> { group }) ?? new List<ConditionGroup>()).FirstOrDefault()
                ?? new ConditionGroup();
        }

        private static Condition CloneCondition(Condition condition)
        {
            return new Condition
            {
                Enabled = condition.Enabled,
                ConditionFormula = condition.ConditionFormula,
                ValueFormula = condition.ValueFormula
            };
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
                    target.Groups = CloneConditionGroups(source.Groups);
                    target.Values = CloneValueBlocks(source.Values);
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
                MinWidth = 400,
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
            lock (_hapticsLock)
            {
                ConditionalValue setting = _dynamicSettings.Values[name];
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
                SimHub.Logging.Current.Error($"BDH Active Shifter – Enhanced Controls: Failed to update official plugin setting {name}: {ex.Message}");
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
                        "BDH Active Shifter – Enhanced Controls: the BDH Active Shifter plugin is not available.");
                    return;
                }

                update(bdhPlugin.Settings);
                if (settingName == "Haptics" && !_dynamicSettings.Values["Haptics"].AutoUpdateEnabled)
                {
                    _dynamicSettings.Values["Haptics"].OverrideBoolean = bdhPlugin.Settings.IsEnabled;
                    _pendingManualValues.Remove("Haptics");
                }
                SendSettings(bdhPlugin, settingName);
            }
        }

        private static bool SendSettings(DevicePlugin bdhPlugin, string settingName)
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
            }
        }
    }

    public sealed class ConditionGroupDragPayload
    {
        public ConditionGroupDragPayload(ConditionGroup group, List<ValueBlock> sourceValues,
            List<ConditionGroup> sourceGroups, List<string> sourceOrder, Border border)
        {
            Group = group;
            SourceValues = sourceValues;
            SourceGroups = sourceGroups;
            SourceOrder = sourceOrder;
            Border = border;
        }

        public ConditionGroup Group { get; private set; }
        public List<ValueBlock> SourceValues { get; private set; }
        public List<ConditionGroup> SourceGroups { get; private set; }
        public List<string> SourceOrder { get; private set; }
        public Border Border { get; private set; }
    }

    public sealed class ValueBlockDragPayload
    {
        public ValueBlockDragPayload(ValueBlock value, List<ValueBlock> sourceValues,
            List<ConditionGroup> sourceGroups, List<string> sourceOrder, Border border)
        {
            Value = value;
            SourceValues = sourceValues;
            SourceGroups = sourceGroups;
            SourceOrder = sourceOrder;
            Border = border;
        }

        public ValueBlock Value { get; private set; }
        public List<ValueBlock> SourceValues { get; private set; }
        public List<ConditionGroup> SourceGroups { get; private set; }
        public List<string> SourceOrder { get; private set; }
        public Border Border { get; private set; }
    }

    public sealed class ConditionDragPayload
    {
        public ConditionDragPayload(Condition condition, List<Condition> sourceConditions,
            Grid row, ConditionalValue setting)
        {
            Condition = condition;
            SourceConditions = sourceConditions;
            Row = row;
            Setting = setting;
        }

        public Condition Condition { get; private set; }
        public List<Condition> SourceConditions { get; private set; }
        public Grid Row { get; private set; }
        public ConditionalValue Setting { get; private set; }
    }

    public enum BlockKind
    {
        Group,
        Value
    }

    public enum ValueBlockType
    {
        Fixed,
        Formula
    }

    public sealed class ValueBlock
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Name { get; set; } = "Value";
        public bool Enabled { get; set; } = true;
        public ValueBlockType Type { get; set; } = ValueBlockType.Fixed;
        public int FixedValue { get; set; } = 0;
        public bool FixedBoolean { get; set; } = false;
        public ExpressionValue Formula { get; set; } = new ExpressionValue("true", Interpreter.NCalc);
    }

    public sealed class ConditionalValue
    {
        public int DefaultValue { get; set; } = 0;
        public bool DefaultBoolean { get; set; } = false;
        public List<Condition> Conditions { get; set; } = new List<Condition>();
        public List<ConditionGroup> Groups { get; set; } = new List<ConditionGroup>();
        public List<ValueBlock> Values { get; set; } = new List<ValueBlock>();
        [JsonIgnore]
        public List<string> BlockOrder { get; set; } = new List<string>();
        public bool AutoUpdateEnabled { get; set; } = true;
        public bool IsExpanded { get; set; }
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

    public enum ConditionMatchMode
    {
        FirstMatch,
        AnyMatch,
        AllMatch
    }

    public sealed class ConditionGroup
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Name { get; set; } = "Group";
        public bool Enabled { get; set; } = true;
        public bool IsExpanded { get; set; } = true;
        public ExpressionValue ConditionFormula { get; set; } = new ExpressionValue("true", Interpreter.NCalc);
        public ConditionMatchMode MatchMode { get; set; } = ConditionMatchMode.FirstMatch;
        public List<Condition> Conditions { get; set; } = new List<Condition>();
        public List<ConditionGroup> Groups { get; set; } = new List<ConditionGroup>();
        public List<ValueBlock> Values { get; set; } = new List<ValueBlock>();
        public List<string> BlockOrder { get; set; } = new List<string>();
    }

    // Legacy class for backwards compatibility with saved settings
    public sealed class DynamicValue
    {
        public bool Dynamic { get; set; }
        public ExpressionValue Formula { get; set; } = new ExpressionValue("", Interpreter.NCalc);
        internal bool ErrorReported;
    }
}
