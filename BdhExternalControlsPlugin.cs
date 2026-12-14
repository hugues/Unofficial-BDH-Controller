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
using User.ActiveShifter;
using WoteverLocalization;

namespace User.BDHExternalControls
{
    [PluginName("BDH Enhanced Controls 0.6")]
    [PluginDescription("Unofficial BDH H-Pattern Active Shifter enhanced integration into SimHub")]
    [PluginAuthor("Hugues <hugues+simhub@hiegel.fr>")]
    public sealed class BdhExternalControlsPlugin : IPlugin, IDataPlugin, IWPFSettingsV2
    {
        private const int MinimumSetting = 0;
        private const int MaximumSetting = 1000;
        private const int AdjustmentStep = 10;
        private const string ConditionDragFormat = "BDHExternalControls.ConditionRow";
        private const string PluginVersion = "0.6";
        private const string CompatibleVersionPattern = "0.5.x";
        private const string GitHubApiUrl = "https://api.github.com/repos/hugues/Unofficial-BDH-Controller";
        private const string GitHubRepoUrl = "https://github.com/hugues/Unofficial-BDH-Controller";
        private const string OfficialBdhPluginName = "BDH H-Pattern Active Shifter";
        private static readonly Brush ActiveConditionBackground =
            new SolidColorBrush(Color.FromArgb(110, 30, 144, 255));

        private readonly object _hapticsLock = new object();
        private bool _hapticsRestorePending;
        private bool _pendingHapticsRestoreValue;
        private bool _hapticsSnapshotCaptured;
        private bool _savedHapticsEnabled;
        private DynamicSettings _dynamicSettings = new DynamicSettings();
        private NCalcEngineBase _formulaEngine;
        private bool _dynamicSendPending;
        private readonly HashSet<string> _pendingManualValues = new HashSet<string>();
        private DateTime _nextDynamicSendAttempt;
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
                    content.Children.Add(CreateProfileBar(buildSettings, status));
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

        private static List<string> GetDisplayedPropertyNames(IEnumerable<string> propertyNames, string prefix)
        {
            var names = propertyNames.Where(name => name.StartsWith(prefix, StringComparison.Ordinal)).ToList();
            var legacyCurrentNames = new HashSet<string>(
                names.Where(name => name.EndsWith(".Current", StringComparison.Ordinal))
                    .Select(name => name.Substring(0, name.Length - ".Current".Length)),
                StringComparer.Ordinal);
            if (legacyCurrentNames.Contains(prefix + "Haptics"))
            {
                legacyCurrentNames.Add(prefix + "HapticsEnabled");
            }
            names.RemoveAll(name =>
                name.StartsWith(prefix + "Defaults.", StringComparison.Ordinal) ||
                name.StartsWith(prefix + "AutoUpdateEnabled.", StringComparison.Ordinal) ||
                legacyCurrentNames.Contains(name));
            names.Sort(ComparePropertyNames);
            return names;
        }

        private static int ComparePropertyNames(string left, string right)
        {
            int leftSeparator = left.LastIndexOf('.');
            int rightSeparator = right.LastIndexOf('.');
            string leftGroup = left.Substring(0, leftSeparator);
            string rightGroup = right.Substring(0, rightSeparator);
            int groupComparison = StringComparer.Ordinal.Compare(leftGroup, rightGroup);
            if (groupComparison != 0)
            {
                return groupComparison;
            }

            string leftProperty = left.Substring(leftSeparator + 1);
            string rightProperty = right.Substring(rightSeparator + 1);
            string[] propertyOrder = { "Dynamic", "Current", "Fallback" };
            int leftIndex = Array.IndexOf(propertyOrder, leftProperty);
            int rightIndex = Array.IndexOf(propertyOrder, rightProperty);
            if (leftIndex < 0) leftIndex = propertyOrder.Length;
            if (rightIndex < 0) rightIndex = propertyOrder.Length;
            int orderComparison = leftIndex.CompareTo(rightIndex);
            return orderComparison != 0 ? orderComparison : StringComparer.Ordinal.Compare(leftProperty, rightProperty);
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
            _dynamicSettings = this.ReadCommonSettings("DynamicSettings", () => new DynamicSettings());
            _dynamicSettings.EnsureDefaults();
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
            RegisterDefaultsProperty("ClutchBitingPoint", () => _dynamicSettings.Values["Clutch Biting Point"].DefaultValue, -1);
            RegisterDefaultsProperty("GrindingStrength", () => _dynamicSettings.Values["Grinding Strength"].DefaultValue, -1);
            RegisterDefaultsProperty("RetentionStrength", () => _dynamicSettings.Values["Retention Strength"].DefaultValue, -1);
            RegisterDefaultsProperty("UnengagedRevolutionsStrength", () => _dynamicSettings.Values["Unengaged RPM Strength"].DefaultValue, -1);
            RegisterDefaultsProperty("EngagedRevolutionsStrength", () => _dynamicSettings.Values["Engaged RPM Strength"].DefaultValue, -1);
            RegisterDefaultsProperty("SpringStrength", () => _dynamicSettings.Values["Spring Strength"].DefaultValue, -1);
            RegisterDefaultsProperty("Haptics", () => _dynamicSettings.Values["Haptics"].DefaultBoolean, false);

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

            RegisterAutoUpdateProperty("Clutch Biting Point");
            RegisterAutoUpdateProperty("Grinding Strength");
            RegisterAutoUpdateProperty("Retention Strength");
            RegisterAutoUpdateProperty("Unengaged RPM Strength");
            RegisterAutoUpdateProperty("Engaged RPM Strength");
            RegisterAutoUpdateProperty("Spring Strength");
            RegisterAutoUpdateProperty("Haptics");
            SimHub.Logging.Current.Info("BDH Enhanced Controls prototype started.");
        }

        private int _profileVersion;
        private string _currentGame;
        private string _currentCar;

        public void DataUpdate(PluginManager pluginManager, ref GameData data)
        {
            if (_activeShifterAssemblyAvailable)
            {
                lock (_hapticsLock)
                {
                    UpdateProfileContext(data);
                }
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

                bool changed = RestorePendingHaptics(bdhPlugin.Settings);
                changed |= UpdateDynamicSettings(bdhPlugin.Settings);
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
            lock (_hapticsLock)
            {
                if (_hapticsRestorePending)
                {
                    DevicePlugin bdhPlugin = pluginManager?.GetPlugin<DevicePlugin>();
                    if (bdhPlugin?.Settings == null)
                    {
                        SimHub.Logging.Current.Warn(
                            "BDH Enhanced Controls: haptics restoration could not be completed before shutdown.");
                    }
                    else if (RestorePendingHaptics(bdhPlugin.Settings))
                    {
                        SendSettings(bdhPlugin, "restored haptics setting during shutdown");
                    }
                }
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
            string title = SLoc.GetValue("BDHExternalControls_" + localizationKey, actionName);
            var bindingPanel = new StackPanel();
            AddEditor(bindingPanel, "Increase " + actionName,
                string.Format(SLoc.GetValue("BDHExternalControls_Increase", "Increase {0}"), title));
            AddEditor(bindingPanel, "Decrease " + actionName,
                string.Format(SLoc.GetValue("BDHExternalControls_Decrease", "Decrease {0}"), title));
            AddEditor(bindingPanel, "Toggle Dynamic " + actionName,
                string.Format(SLoc.GetValue("BDHExternalControls_ToggleDynamic", "Toggle dynamic mode for {0}"), title));
            AddDynamicEditor(parent, actionName, title, false, settings => readCurrent(settings), true, refreshValues, bindingPanel);
        }

        private const string BlockDragFormat = "BDHExternalControls.Block";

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
            string hapticsTitle = SLoc.GetValue("BDHExternalControls_HapticsLabel", "Haptics");
            var hapticsBindings = new StackPanel();

            AddEditor(hapticsBindings, "Enable Haptics",
                SLoc.GetValue("BDHExternalControls_EnableHaptics", "Enable haptics"));
            AddEditor(hapticsBindings, "Disable Haptics",
                SLoc.GetValue("BDHExternalControls_DisableHaptics", "Disable haptics"));
            AddEditor(hapticsBindings, "Toggle Haptics",
                SLoc.GetValue("BDHExternalControls_ToggleHaptics", "Toggle dynamic haptics"));
            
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
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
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
                ToolTip = SLoc.GetValue("BDHExternalControls_ExpandBlock", "Expand or collapse")
            };
            expand.SetBinding(Expander.IsExpandedProperty, new Binding("IsExpanded")
            {
                Source = setting,
                Mode = BindingMode.TwoWay
            });
            System.Windows.Automation.AutomationProperties.SetName(expand, title + " - " +
                SLoc.GetValue("BDHExternalControls_ExpandBlock", "Expand or collapse"));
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
                ToolTip = SLoc.GetValue("BDHExternalControls_ReorderBlock", "Drag to reorder this block")
            };
            System.Windows.Automation.AutomationProperties.SetName(blockHandle,
                title + " - " + SLoc.GetValue("BDHExternalControls_ReorderBlock", "Drag to reorder this block"));
            var titlePanel = new DockPanel { LastChildFill = true };
            DockPanel.SetDock(blockHandle, Dock.Left);
            titlePanel.Children.Add(blockHandle);
            titlePanel.Children.Add(heading);
            header.Children.Add(titlePanel);
            layout.Children.Add(header);

            var details = new Grid { Margin = new Thickness(0, 12, 0, 0) };
            details.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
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
            var bindingSection = new StackPanel { Margin = new Thickness(0, 0, 16, 0) };
            bindingSection.Children.Add(bindings);
            details.Children.Add(bindingSection);

            var defaultSection = new StackPanel();
            dynamicDetails.Children.Add(defaultSection);
            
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
            
            toggleSwitch.ToolTip = SLoc.GetValue("BDHExternalControls_AutoUpdate", "Auto-Update");
            System.Windows.Automation.AutomationProperties.SetName(toggleSwitch,
                title + " - " + SLoc.GetValue("BDHExternalControls_AutoUpdate", "Auto-Update"));
            autoUpdatePanel.Children.Add(toggleSwitch);
            autoUpdatePanel.Margin = new Thickness(12, 0, 0, 0);
            autoUpdatePanel.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(autoUpdatePanel, 3);
            header.Children.Add(autoUpdatePanel);
            
            header.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            header.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Action<FrameworkElement, int> placeFallback = (element, column) =>
            {
                Grid.SetRow(element, 1);
                Grid.SetColumn(element, column);
                element.SetBinding(UIElement.VisibilityProperty, new Binding("IsExpanded")
                {
                    Source = expand,
                    Converter = new BooleanToVisibilityConverter()
                });
                header.Children.Add(element);
            };

            var fallbackLabel = new TextBlock
            {
                Text = SLoc.GetValue("BDHExternalControls_FallbackValue", "Fallback value"),
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 8, 8, 0)
            };
            placeFallback(fallbackLabel, 1);
            
            if (isBoolean)
            {
                var defaultCheckBox = new CheckBox
                {
                    Content = SLoc.GetValue("BDHExternalControls_EnableByDefault", "Enable by default"),
                    IsChecked = setting.DefaultBoolean,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 8, 0, 0)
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
                placeFallback(defaultCheckBox, 2);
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
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Margin = new Thickness(0, 8, 0, 0)
                };
                
                var buttonPanel = new Grid();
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
                
                placeFallback(defaultValuePanel, 2);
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
            dynamicDetails.Children.Add(new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(30, 30, 30)),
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
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 0 });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 0 });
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
                Height = 30,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Center,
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
                Height = 30,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Center,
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
            if (hapticsValue.AutoUpdateEnabled)
            {
                if (!_hapticsSnapshotCaptured)
                {
                    _savedHapticsEnabled = settings.IsEnabled;
                    _hapticsSnapshotCaptured = true;
                }

                if (TryDynamicBoolean("Haptics", out bool haptics) && settings.IsEnabled != haptics)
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

        private bool TryDynamicBoolean(string name, out bool value)
        {
            value = false;
            ConditionalValue setting = _dynamicSettings.Values[name];
            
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

        private static void ReportFormulaError(string name, DynamicValue setting, string reason)
        {
            if (!setting.ErrorReported)
            {
                SimHub.Logging.Current.Error(
                    "BDH Enhanced Controls: invalid dynamic value for " + name + ": " + reason + ".");
                setting.ErrorReported = true;
            }
        }

        private static bool HasConditions(ConditionalValue setting)
        {
            return setting.Conditions != null && setting.Conditions.Count > 0;
        }

        private void SetHapticsAutoUpdate(PluginManager manager, bool enabled)
        {
            lock (_hapticsLock)
            {
                if (enabled && !HasConditions(_dynamicSettings.Values["Haptics"]))
                {
                    return;
                }

                DeviceSettings settings = manager?.GetPlugin<DevicePlugin>()?.Settings;
                TransitionHapticsAutoUpdate(enabled, settings);
                if (settings == null)
                {
                    SimHub.Logging.Current.Warn(
                        "BDH Enhanced Controls: the BDH plugin is unavailable; haptics state will be handled when it returns.");
                }
            }
        }

        private void TransitionHapticsAutoUpdate(bool enabled, DeviceSettings settings)
        {
            ConditionalValue haptics = _dynamicSettings.Values["Haptics"];
            if (haptics.AutoUpdateEnabled == enabled)
            {
                return;
            }

            haptics.AutoUpdateEnabled = enabled;
            haptics.ActiveCondition = null;
            haptics.OverrideBoolean = null;
            if (enabled)
            {
                _savedHapticsEnabled = false;
                _hapticsSnapshotCaptured = false;
                if (settings != null)
                {
                    _dynamicSendPending |= RestorePendingHaptics(settings);
                    _savedHapticsEnabled = settings.IsEnabled;
                    _hapticsSnapshotCaptured = true;
                }
            }
            else
            {
                _pendingHapticsRestoreValue = _savedHapticsEnabled;
                _hapticsRestorePending = true;
                _hapticsSnapshotCaptured = false;
                if (settings != null)
                {
                    _dynamicSendPending |= RestorePendingHaptics(settings);
                }
            }
        }

        private bool RestorePendingHaptics(DeviceSettings settings)
        {
            if (!_hapticsRestorePending)
            {
                return false;
            }

            bool changed = settings.IsEnabled != _pendingHapticsRestoreValue;
            settings.IsEnabled = _pendingHapticsRestoreValue;
            _hapticsRestorePending = false;
            return changed;
        }

        private static string ProfilesDirectory =>
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "PluginsData", "BDHExternalControls", "Profiles");

        private static string ProfilePath(string name)
        {
            return Path.Combine(ProfilesDirectory, name + ".json");
        }

        private static string SanitizeProfileName(string name)
        {
            string cleaned = new string((name ?? string.Empty)
                .Where(character => Array.IndexOf(Path.GetInvalidFileNameChars(), character) < 0)
                .ToArray()).Trim().TrimEnd('.');
            return cleaned;
        }

        private static List<string> ListProfiles()
        {
            if (!Directory.Exists(ProfilesDirectory))
            {
                return new List<string>();
            }

            return Directory.GetFiles(ProfilesDirectory, "*.json")
                .Select(Path.GetFileNameWithoutExtension)
                .OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }

        private void SaveProfile(string name, bool autoLoad, string game, string car)
        {
            string json;
            lock (_hapticsLock)
            {
                json = JsonConvert.SerializeObject(new ParameterProfile
                {
                    AutoLoad = autoLoad,
                    Game = game,
                    Car = car,
                    Values = _dynamicSettings.Values,
                    BlockOrder = _dynamicSettings.BlockOrder
                }, Formatting.Indented);
            }

            Directory.CreateDirectory(ProfilesDirectory);
            File.WriteAllText(ProfilePath(name), json);
        }

        private static ParameterProfile ReadProfileHeader(string name)
        {
            try
            {
                return JsonConvert.DeserializeObject<ParameterProfile>(File.ReadAllText(ProfilePath(name)));
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static string NormalizeFilter(string text)
        {
            string trimmed = (text ?? string.Empty).Trim();
            return trimmed.Length == 0 ||
                trimmed == SLoc.GetValue("BDHExternalControls_AllGames", "All games") ||
                trimmed == SLoc.GetValue("BDHExternalControls_AllCars", "All cars")
                ? null
                : trimmed;
        }

        private void UpdateProfileContext(GameData data)
        {
            string game = data != null && data.GameRunning ? data.GameName : null;
            string car = data?.NewData?.CarModel;
            if (string.IsNullOrEmpty(car))
            {
                car = data?.NewData?.CarId;
            }

            if (string.IsNullOrEmpty(game))
            {
                return;
            }

            car = car ?? string.Empty;
            if (game == _currentGame && car == _currentCar)
            {
                return;
            }

            _currentGame = game;
            _currentCar = car;

            try
            {
                string best = null;
                int bestScore = -1;
                foreach (string name in ListProfiles())
                {
                    ParameterProfile profile = ReadProfileHeader(name);
                    if (profile == null || !profile.AutoLoad)
                    {
                        continue;
                    }

                    bool gameMatches = string.IsNullOrEmpty(profile.Game) ||
                        string.Equals(profile.Game, game, StringComparison.OrdinalIgnoreCase);
                    bool carMatches = string.IsNullOrEmpty(profile.Car) ||
                        string.Equals(profile.Car, car, StringComparison.OrdinalIgnoreCase);
                    if (!gameMatches || !carMatches)
                    {
                        continue;
                    }

                    int score = (string.IsNullOrEmpty(profile.Game) ? 0 : 2) + (string.IsNullOrEmpty(profile.Car) ? 0 : 1);
                    if (score > bestScore)
                    {
                        best = name;
                        bestScore = score;
                    }
                }

                if (best != null)
                {
                    LoadProfile(best);
                    SimHub.Logging.Current.Info(
                        "BDH Enhanced Controls: profile \"" + best + "\" loaded automatically for " + game + " / " + car + ".");
                }
            }
            catch (Exception exception)
            {
                SimHub.Logging.Current.Error("BDH Enhanced Controls: dynamic profile loading failed: " + exception);
            }
        }

        private void LoadProfile(string name)
        {
            ParameterProfile profile = JsonConvert.DeserializeObject<ParameterProfile>(File.ReadAllText(ProfilePath(name)));
            if (profile?.Values == null)
            {
                throw new InvalidDataException("The profile does not contain any parameter.");
            }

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
                    target.ActiveCondition = null;

                    bool dynamic = source.AutoUpdateEnabled && HasConditions(target);
                    if (key == "Haptics")
                    {
                        SetHapticsAutoUpdate(PluginManager, dynamic);
                    }
                    else
                    {
                        target.AutoUpdateEnabled = dynamic;
                        target.OverrideBoolean = null;
                        target.OverrideValue = dynamic
                            ? (int?)null
                            : Clamp(source.OverrideValue ?? target.DefaultValue);
                    }
                }

                _dynamicSettings.BlockOrder = profile.BlockOrder ?? new List<string>();
                _dynamicSendPending = true;
                _profileVersion++;
            }

            this.SaveCommonSettings("dynamicSettings", _dynamicSettings);
        }

        private FrameworkElement CreateProfileBar(Action<string> rebuild, string status)
        {
            var combo = new ComboBox
            {
                IsEditable = true,
                MinWidth = 240,
                Height = 30,
                Margin = new Thickness(0, 0, 8, 0),
                VerticalContentAlignment = VerticalAlignment.Center,
                ItemsSource = ListProfiles(),
                ToolTip = SLoc.GetValue("BDHExternalControls_ProfileName", "Profile name")
            };
            var statusText = new TextBlock
            {
                Text = status ?? string.Empty,
                Margin = new Thickness(0, 8, 0, 0),
                TextWrapping = TextWrapping.Wrap
            };

            string allGames = SLoc.GetValue("BDHExternalControls_AllGames", "All games");
            string allCars = SLoc.GetValue("BDHExternalControls_AllCars", "All cars");
            var knownProfiles = ListProfiles().Select(ReadProfileHeader).Where(profile => profile != null).ToList();
            Func<string, Func<ParameterProfile, string>, string, string, ComboBox> createFilter =
                (allLabel, selector, current, tooltip) =>
                {
                    var items = new List<string> { allLabel };
                    items.AddRange(knownProfiles.Select(selector).Where(value => !string.IsNullOrEmpty(value)));
                    if (!string.IsNullOrEmpty(current))
                    {
                        items.Add(current);
                    }

                    return new ComboBox
                    {
                        IsEditable = true,
                        Width = 200,
                        Height = 30,
                        Margin = new Thickness(0, 0, 12, 0),
                        VerticalContentAlignment = VerticalAlignment.Center,
                        ItemsSource = items.Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
                        Text = allLabel,
                        ToolTip = tooltip
                    };
                };
            var autoLoadCheckBox = new CheckBox
            {
                Content = SLoc.GetValue("BDHExternalControls_ProfileAutoLoad", "Load dynamically"),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 12, 0)
            };
            var gameCombo = createFilter(allGames, profile => profile.Game, _currentGame,
                SLoc.GetValue("BDHExternalControls_ProfileGame", "Game"));
            var carCombo = createFilter(allCars, profile => profile.Car, _currentCar,
                SLoc.GetValue("BDHExternalControls_ProfileCar", "Car"));
            Action updateFilterState = () =>
            {
                gameCombo.IsEnabled = autoLoadCheckBox.IsChecked == true;
                carCombo.IsEnabled = autoLoadCheckBox.IsChecked == true;
            };
            autoLoadCheckBox.Checked += (sender, args) => updateFilterState();
            autoLoadCheckBox.Unchecked += (sender, args) => updateFilterState();
            updateFilterState();
            combo.SelectionChanged += (sender, args) =>
            {
                string selected = combo.SelectedItem as string;
                ParameterProfile profile = selected == null ? null : ReadProfileHeader(selected);
                if (profile == null)
                {
                    return;
                }

                autoLoadCheckBox.IsChecked = profile.AutoLoad;
                gameCombo.Text = string.IsNullOrEmpty(profile.Game) ? allGames : profile.Game;
                carCombo.Text = string.IsNullOrEmpty(profile.Car) ? allCars : profile.Car;
            };
            Func<string, Action<string>, Button> createButton = (caption, click) =>
            {
                var button = new Button
                {
                    Content = caption,
                    Height = 30,
                    Margin = new Thickness(0, 0, 8, 0),
                    Padding = new Thickness(12, 4, 12, 4)
                };
                button.Click += (sender, args) =>
                {
                    string name = SanitizeProfileName(combo.Text);
                    if (name.Length == 0)
                    {
                        statusText.Text = SLoc.GetValue("BDHExternalControls_ProfileNameRequired", "Enter or select a profile name.");
                        return;
                    }

                    try
                    {
                        click(name);
                    }
                    catch (Exception exception)
                    {
                        SimHub.Logging.Current.Error("BDH Enhanced Controls: profile operation failed: " + exception);
                        statusText.Text = SLoc.GetValue("BDHExternalControls_ProfileError", "Profile operation failed: ") + exception.Message;
                    }
                };
                return button;
            };

            Action<string> refreshList = selected =>
            {
                combo.ItemsSource = ListProfiles();
                combo.Text = selected;
            };

            var saveButton = createButton(SLoc.GetValue("BDHExternalControls_ProfileSave", "Save"), name =>
            {
                if (File.Exists(ProfilePath(name)) && MessageBox.Show(
                    string.Format(SLoc.GetValue("BDHExternalControls_ProfileOverwrite", "Profile \"{0}\" already exists. Overwrite it?"), name),
                    SLoc.GetValue("BDHExternalControls_ProfilesTitle", "Profiles"),
                    MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                {
                    return;
                }

                SaveProfile(name, autoLoadCheckBox.IsChecked == true,
                    NormalizeFilter(gameCombo.Text), NormalizeFilter(carCombo.Text));
                refreshList(name);
                statusText.Text = string.Format(SLoc.GetValue("BDHExternalControls_ProfileSaved", "Profile \"{0}\" saved."), name);
            });
            var loadButton = createButton(SLoc.GetValue("BDHExternalControls_ProfileLoad", "Load"), name =>
            {
                if (!File.Exists(ProfilePath(name)))
                {
                    statusText.Text = string.Format(SLoc.GetValue("BDHExternalControls_ProfileMissing", "Profile \"{0}\" does not exist."), name);
                    return;
                }

                LoadProfile(name);
                rebuild(string.Format(SLoc.GetValue("BDHExternalControls_ProfileLoaded", "Profile \"{0}\" loaded."), name));
            });
            var deleteButton = createButton(SLoc.GetValue("BDHExternalControls_ProfileDelete", "Delete"), name =>
            {
                if (!File.Exists(ProfilePath(name)))
                {
                    statusText.Text = string.Format(SLoc.GetValue("BDHExternalControls_ProfileMissing", "Profile \"{0}\" does not exist."), name);
                    return;
                }

                if (MessageBox.Show(
                    string.Format(SLoc.GetValue("BDHExternalControls_ProfileDeleteConfirm", "Delete profile \"{0}\"?"), name),
                    SLoc.GetValue("BDHExternalControls_ProfilesTitle", "Profiles"),
                    MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
                {
                    return;
                }

                File.Delete(ProfilePath(name));
                refreshList(string.Empty);
                statusText.Text = string.Format(SLoc.GetValue("BDHExternalControls_ProfileDeleted", "Profile \"{0}\" deleted."), name);
            });
            var folderButton = new Button
            {
                Content = SLoc.GetValue("BDHExternalControls_ProfileFolder", "Open folder"),
                Height = 30,
                Padding = new Thickness(12, 4, 12, 4)
            };
            folderButton.Click += (sender, args) =>
            {
                try
                {
                    Directory.CreateDirectory(ProfilesDirectory);
                    System.Diagnostics.Process.Start(ProfilesDirectory);
                }
                catch (Exception exception)
                {
                    statusText.Text = SLoc.GetValue("BDHExternalControls_ProfileError", "Profile operation failed: ") + exception.Message;
                }
            };

            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(combo);
            row.Children.Add(saveButton);
            row.Children.Add(loadButton);
            row.Children.Add(deleteButton);
            row.Children.Add(folderButton);

            var filterRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
            filterRow.Children.Add(autoLoadCheckBox);
            filterRow.Children.Add(gameCombo);
            filterRow.Children.Add(carCombo);

            var panel = new StackPanel();
            panel.Children.Add(CreateSectionHeading(SLoc.GetValue("BDHExternalControls_ProfilesTitle", "Profiles")));
            panel.Children.Add(row);
            panel.Children.Add(filterRow);
            panel.Children.Add(statusText);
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
            RegisterSettingProperty(name + ".Current", readCurrent, unavailableValue);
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
                if (name == "Haptics")
                {
                    SetHapticsAutoUpdate(manager, enabled);
                    return;
                }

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
                    setting.OverrideValue = setting.DefaultValue;
                    setting.ActiveCondition = null;
                    _pendingManualValues.Add(name);
                }
            }
        }

        private void RegisterAutoUpdateProperty(string name)
        {
            if (name != "Haptics")
            {
                this.AddAction(
                    actionName: "Toggle Dynamic " + name,
                    actionStart: (manager, argument) =>
                    {
                        lock (_hapticsLock)
                        {
                            SetAutoUpdate(manager, name, !_dynamicSettings.Values[name].AutoUpdateEnabled);
                        }
                    });
            }

            this.AttachDelegate(
                name: "AutoUpdateEnabled." + name,
                valueProvider: () =>
                {
                    lock (_hapticsLock)
                    {
                        return _dynamicSettings.Values[name].AutoUpdateEnabled;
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

        private void RegisterHapticsActions()
        {
            this.AddAction(
                actionName: "Enable Haptics",
                actionStart: (manager, argument) => Apply(manager, "Haptics", settings => settings.IsEnabled = true));

            this.AddAction(
                actionName: "Disable Haptics",
                actionStart: (manager, argument) => Apply(manager, "Haptics", settings => settings.IsEnabled = false));

            this.AddAction(
                actionName: "Toggle Haptics",
                actionStart: (manager, argument) =>
                {
                    lock (_hapticsLock)
                    {
                        ConditionalValue setting = _dynamicSettings.Values["Haptics"];
                        SetHapticsAutoUpdate(manager, !setting.AutoUpdateEnabled);
                    }
                });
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
                SendSettings(bdhPlugin, settingName);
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

    public sealed class ParameterProfile
    {
        public int Version { get; set; } = 1;

        public bool AutoLoad { get; set; }

        public string Game { get; set; }

        public string Car { get; set; }

        public Dictionary<string, ConditionalValue> Values { get; set; } =
            new Dictionary<string, ConditionalValue>();

        public List<string> BlockOrder { get; set; } = new List<string>();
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

    public sealed class ConditionalValue
    {
        public int DefaultValue { get; set; } = 0;
        public bool DefaultBoolean { get; set; } = false;
        public List<Condition> Conditions { get; set; } = new List<Condition>();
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

    // Legacy class for backwards compatibility with saved settings
    public sealed class DynamicValue
    {
        public bool Dynamic { get; set; }
        public ExpressionValue Formula { get; set; } = new ExpressionValue("", Interpreter.NCalc);
        internal bool ErrorReported;
    }
}
