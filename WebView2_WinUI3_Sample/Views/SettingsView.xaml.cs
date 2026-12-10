using System;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using WebView2_WinUI3_Sample.Models;
using WebView2_WinUI3_Sample.Services;

namespace WebView2_WinUI3_Sample.Views
{
    public sealed partial class SettingsView : UserControl
    {
        private bool _isLoadingUi;
        private int _activeCategory;
        private UpdateReleaseInfo? _pendingRelease;

        public event Action<string>? OpenUrlRequested;
        public event Func<System.Threading.Tasks.Task>? ClearBrowsingDataRequested;

        public SettingsView()
        {
            this.InitializeComponent();
            Loaded += (_, _) => Refresh();
            App.State.Loc.LanguageChanged += () => DispatcherQueue.TryEnqueue(Refresh);
            App.State.SettingsChanged += () => DispatcherQueue.TryEnqueue(HighlightSelectedButtons);
            App.State.AdBlocker.BlockedCountChanged += _ =>
            {
                DispatcherQueue.TryEnqueue(UpdateBlockedStats);
            };
        }

        public void SelectCategory(int index)
        {
            _activeCategory = Math.Clamp(index, 0, 7);
            UpdateCategoryVisibility();
        }

        public void Refresh()
        {
            _isLoadingUi = true;
            try
            {
                var loc = App.State.Loc;
                var s = App.State.Settings;

                SettingsHeaderText.Text = loc.T("Settings");
                NavAppearanceText.Text = loc.T("Settings_Appearance");
                NavTabsText.Text = loc.T("Settings_Tabs");
                NavSearchText.Text = loc.T("Settings_Search");
                NavToolbarText.Text = loc.T("Settings_Toolbar");
                NavPrivacyText.Text = loc.T("Settings_Privacy");
                NavShortcutsText.Text = loc.T("Settings_Shortcuts");
                NavAiText.Text = loc.T("Settings_AI");
                NavUpdatesText.Text = loc.T("Settings_Updates");

                // Appearance
                AppearanceTitleText.Text = loc.T("Settings_Appearance");
                AppearanceDescText.Text = loc.T("Appearance_Desc");
                LanguageLabel.Text = loc.T("InterfaceLanguage");
                ThemeModeLabel.Text = loc.T("ThemeMode");
                ThemeLightBtn.Content = loc.T("Light");
                ThemeDarkBtn.Content = loc.T("Dark");
                ThemeSystemBtn.Content = loc.T("System");
                MaterialLabel.Text = loc.T("WindowMaterial");
                MatAcrylicBtn.Content = loc.T("Acrylic");
                MatMicaBtn.Content = loc.T("Mica");
                MatSolidBtn.Content = loc.T("Solid");
                TabPosLabel.Text = loc.T("TabBarPosition");
                TabPosTopBtn.Content = loc.T("Top");
                TabPosLeftBtn.Content = loc.T("Left");
                TabPosBottomBtn.Content = loc.T("Bottom");
                AccentColorLabel.Text = loc.T("AccentColor");
                CornerRadiusLabel.Text = loc.T("CornerRadius");
                ShowBookmarksBarLabel.Text = loc.T("ShowBookmarksBar");

                SelectComboByTag(LanguageCombo, s.Language);
                ShowBookmarksBarToggle.IsOn = s.Toolbar.ShowBookmarksBar;
                HighlightSelectedButtons();

                // Tabs
                TabsTitleText.Text = loc.T("Settings_Tabs");
                EnableWorkspacesLabel.Text = loc.T("EnableWorkspaces");
                HibernateTabsLabel.Text = loc.T("HibernateInactiveTabs");
                OpenTabNextLabel.Text = loc.T("OpenNewTabNext");
                WarnClosingLabel.Text = loc.T("WarnClosingTabs");
                EnableWorkspacesToggle.IsOn = s.EnableWorkspacesInTabStrip;
                HibernateTabsToggle.IsOn = s.HibernateInactiveTabs;
                OpenTabNextToggle.IsOn = s.OpenNewTabNextToActive;
                WarnClosingToggle.IsOn = s.WarnBeforeClosingMultipleTabs;

                // Search
                SearchTitleText.Text = loc.T("Settings_Search");
                DefaultEngineLabel.Text = loc.T("DefaultSearchEngine");
                SearchPickerLabel.Text = loc.T("SearchPickerOmnibox");
                SuggestLabel.Text = loc.T("SuggestHistoryBookmarks");
                HttpsOnlyLabel.Text = loc.T("HttpsOnlyMode");
                HomePageLabel.Text = loc.T("HomePageUrl");
                SelectComboByTag(SearchEngineCombo, s.DefaultSearchEngineId);
                SearchPickerToggle.IsOn = s.ShowSearchEnginePickerInOmnibox;
                SuggestToggle.IsOn = s.SuggestHistoryBookmarksTabs;
                HttpsOnlyToggle.IsOn = s.HttpsOnlyMode;
                HomePageBox.Text = s.HomePageUrl;

                // Toolbar Editor
                ToolbarTitleText.Text = loc.T("Settings_Toolbar");
                ToolbarDescText.Text = loc.T("ToolbarEditorDesc");
                ResetToolbarBtn.Content = loc.T("ResetDefaults");
                TopAddressBarGroupLabel.Text = loc.T("TopAddressBarGroup");
                LeftSidebarGroupLabel.Text = loc.T("LeftSidebarGroup");
                BottomStatusBarGroupLabel.Text = loc.T("BottomStatusBarGroup");
                ShowBackForwardLabel.Text = loc.T("ShowBackForwardBtn");
                ShowHomeBtnLabel.Text = loc.T("ShowHomeBtn");
                ShowDownloadsBtnLabel.Text = loc.T("ShowDownloadsBtn");
                ShowSidebarRailLabel.Text = loc.T("ShowSidebarRail");
                ShowStatusBarLabel.Text = loc.T("ShowStatusBar");
                ShowPageTilingLabel.Text = loc.T("ShowPageTiling");
                ShowScreenshotBtnLabel.Text = loc.T("ShowScreenshotBtn");
                ShowZoomControlsLabel.Text = loc.T("ShowZoomControls");

                ShowBackForwardToggle.IsOn = s.Toolbar.ShowBackForward;
                ShowHomeBtnToggle.IsOn = s.Toolbar.ShowHomeButton;
                ShowDownloadsBtnToggle.IsOn = s.Toolbar.ShowDownloadsButton;
                ShowSidebarRailToggle.IsOn = s.Toolbar.ShowSidebarRail;
                ShowStatusBarToggle.IsOn = s.Toolbar.ShowStatusBar;
                ShowPageTilingToggle.IsOn = s.Toolbar.ShowPageTiling;
                ShowScreenshotBtnToggle.IsOn = s.Toolbar.ShowScreenshotButton;
                ShowZoomControlsToggle.IsOn = s.Toolbar.ShowZoomControls;

                // Privacy
                PrivacyTitleText.Text = loc.T("Settings_Privacy");
                AdBlockerLabel.Text = loc.T("TrackerAdBlocker");
                AdOffItem.Content = loc.T("AdBlockerOff");
                AdStdItem.Content = loc.T("AdBlockerStandard");
                AdStrictItem.Content = loc.T("AdBlockerStrict");
                SelectComboByTag(AdBlockerCombo, s.AdBlocker.ToString());
                DohLabel.Text = loc.T("DnsOverHttps");
                DohToggle.IsOn = s.DnsOverHttpsEnabled;
                ClearOnExitLabel.Text = loc.T("ClearOnExit");
                ClearOnExitToggle.IsOn = s.ClearCookiesAndCacheOnExit;
                ClearHistoryNowBtn.Content = loc.T("ClearHistory");
                ClearBrowsingDataBtn.Content = loc.T("ClearBrowsingData");
                UpdateBlockedStats();

                // Shortcuts
                ShortcutsTitleText.Text = loc.T("Settings_Shortcuts");
                MouseGesturesLabel.Text = loc.T("MouseGestures");
                MouseGesturesToggle.IsOn = s.EnableMouseGestures;
                ScQuickCmdLabel.Text = loc.T("Shortcut_QuickCommands");
                ScTileLabel.Text = loc.T("Shortcut_TileTabs");
                ScNewTabLabel.Text = loc.T("Shortcut_NewTab");
                ScCloseTabLabel.Text = loc.T("Shortcut_CloseTab");
                ScFindLabel.Text = loc.T("Shortcut_Find");
                ScDevToolsLabel.Text = loc.T("Shortcut_DevTools");

                // AI
                AiTitleText.Text = loc.T("Settings_AI");
                AiEndpointBox.Header = loc.T("AiEndpoint");
                AiEndpointBox.Text = s.AiEndpointUrl;
                AiApiKeyBox.Header = loc.T("AiApiKey");
                AiApiKeyBox.Password = s.AiApiKey;
                AiModelBox.Header = loc.T("AiModel");
                AiModelBox.Text = s.AiModel;

                // Updates
                UpdatesTitleText.Text = loc.T("Settings_Updates");
                CurrentVersionLabel.Text = loc.T("CurrentVersion");
                CurrentVersionValue.Text = $"v{App.State.Updates.CurrentVersion}";
                RepoLabel.Text = loc.T("Repository");
                AutoCheckUpdatesLabel.Text = loc.T("AutoCheckUpdates");
                AutoCheckUpdatesToggle.IsOn = s.AutoCheckUpdates;
                CheckUpdatesBtn.Content = loc.T("CheckUpdates");
                InstallUpdateBtn.Content = loc.T("DownloadAndInstall");
                OpenReleasesBtn.Content = loc.T("OpenReleasesPage");

                UpdateCategoryVisibility();
            }
            finally
            {
                _isLoadingUi = false;
            }
        }

        private void UpdateBlockedStats()
        {
            BlockedStatsText.Text = string.Format(App.State.Loc.T("BlockedCountFormat"), App.State.AdBlocker.TotalBlockedCount);
        }

        private void UpdateCategoryVisibility()
        {
            var sections = new[]
            {
                SectionAppearance, SectionTabs, SectionSearch, SectionToolbar,
                SectionPrivacy, SectionShortcuts, SectionAi, SectionUpdates
            };
            var navButtons = new[]
            {
                NavAppearance, NavTabs, NavSearch, NavToolbar,
                NavPrivacy, NavShortcuts, NavAi, NavUpdates
            };

            var primaryBrush = (Brush)Application.Current.Resources["AuraSecondaryContainerBrush"];
            var onPrimaryBrush = (Brush)Application.Current.Resources["AuraOnSecondaryContainerBrush"];
            var defaultFg = (Brush)Application.Current.Resources["AuraOnSurfaceVariantBrush"];
            var transparent = new SolidColorBrush(Microsoft.UI.Colors.Transparent);

            for (int i = 0; i < sections.Length; i++)
            {
                bool active = i == _activeCategory;
                sections[i].Visibility = active ? Visibility.Visible : Visibility.Collapsed;
                navButtons[i].Background = active ? primaryBrush : transparent;
                navButtons[i].Foreground = active ? onPrimaryBrush : defaultFg;
            }
        }

        private void HighlightSelectedButtons()
        {
            var s = App.State.Settings;
            StyleOptionBtn(ThemeLightBtn, s.ThemeMode == ThemeModeOption.Light);
            StyleOptionBtn(ThemeDarkBtn, s.ThemeMode == ThemeModeOption.Dark);
            StyleOptionBtn(ThemeSystemBtn, s.ThemeMode == ThemeModeOption.System);

            StyleOptionBtn(MatAcrylicBtn, s.WindowMaterial == WindowMaterialOption.Acrylic);
            StyleOptionBtn(MatMicaBtn, s.WindowMaterial == WindowMaterialOption.Mica);
            StyleOptionBtn(MatSolidBtn, s.WindowMaterial == WindowMaterialOption.Solid);

            StyleOptionBtn(TabPosTopBtn, s.TabBarPosition == TabBarPositionOption.Top);
            StyleOptionBtn(TabPosLeftBtn, s.TabBarPosition == TabBarPositionOption.Left);
            StyleOptionBtn(TabPosBottomBtn, s.TabBarPosition == TabBarPositionOption.Bottom);

            var activeBorder = (Brush)Application.Current.Resources["AuraOnSurfaceBrush"];
            var inactiveBorder = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
            foreach (var btn in AccentPalettePanel.Children.OfType<Button>())
            {
                bool isSel = string.Equals(btn.Tag?.ToString(), s.AccentColorHex, StringComparison.OrdinalIgnoreCase);
                btn.BorderBrush = isSel ? activeBorder : inactiveBorder;
            }
            foreach (var btn in CornerRadiusPanel.Children.OfType<Button>())
            {
                bool isSel = int.TryParse(btn.Tag?.ToString(), out var r) && r == s.CornerRadius;
                StyleOptionBtn(btn, isSel);
            }
        }

        private static void StyleOptionBtn(Button btn, bool active)
        {
            var res = Application.Current.Resources;
            btn.Background = (Brush)res[active ? "AuraPrimaryBrush" : "AuraSurfaceHighBrush"];
            btn.Foreground = (Brush)res[active ? "AuraOnPrimaryBrush" : "AuraOnSurfaceBrush"];
        }

        private static void SelectComboByTag(ComboBox combo, string tag)
        {
            foreach (var item in combo.Items.OfType<ComboBoxItem>())
            {
                if (string.Equals(item.Tag?.ToString(), tag, StringComparison.OrdinalIgnoreCase))
                {
                    combo.SelectedItem = item;
                    return;
                }
            }
        }

        private void NavCategory_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && int.TryParse(btn.Tag?.ToString(), out var idx))
            {
                SelectCategory(idx);
            }
        }

        private void LanguageCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isLoadingUi) return;
            if (LanguageCombo.SelectedItem is ComboBoxItem item && item.Tag is string lang)
            {
                App.State.Settings.Language = lang;
                App.State.SaveSettings();
            }
        }

        private void ThemeBtn_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && Enum.TryParse<ThemeModeOption>(btn.Tag?.ToString(), out var mode))
            {
                App.State.Settings.ThemeMode = mode;
                App.State.SaveSettings();
                HighlightSelectedButtons();
            }
        }

        private void MaterialBtn_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && Enum.TryParse<WindowMaterialOption>(btn.Tag?.ToString(), out var mat))
            {
                App.State.Settings.WindowMaterial = mat;
                App.State.SaveSettings();
                HighlightSelectedButtons();
            }
        }

        private void TabPosBtn_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && Enum.TryParse<TabBarPositionOption>(btn.Tag?.ToString(), out var pos))
            {
                App.State.Settings.TabBarPosition = pos;
                App.State.SaveSettings();
                HighlightSelectedButtons();
            }
        }

        private void AccentBtn_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string hex)
            {
                App.State.Settings.AccentColorHex = hex;
                App.State.SaveSettings();
            }
        }

        private void RadiusBtn_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && int.TryParse(btn.Tag?.ToString(), out var rad))
            {
                App.State.Settings.CornerRadius = rad;
                App.State.SaveSettings();
            }
        }

        private void SearchEngineCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isLoadingUi) return;
            if (SearchEngineCombo.SelectedItem is ComboBoxItem item && item.Tag is string id)
            {
                App.State.Settings.DefaultSearchEngineId = id;
                App.State.SaveSettings();
            }
        }

        private void AdBlockerCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isLoadingUi) return;
            if (AdBlockerCombo.SelectedItem is ComboBoxItem item && Enum.TryParse<AdBlockerLevel>(item.Tag?.ToString(), out var lvl))
            {
                App.State.Settings.AdBlocker = lvl;
                App.State.SaveSettings();
            }
        }

        private void HomePageBox_LostFocus(object sender, RoutedEventArgs e)
        {
            if (_isLoadingUi) return;
            if (!string.IsNullOrWhiteSpace(HomePageBox.Text))
            {
                App.State.Settings.HomePageUrl = HomePageBox.Text.Trim();
                App.State.SaveSettings();
            }
        }

        private void AiSettings_LostFocus(object sender, RoutedEventArgs e)
        {
            if (_isLoadingUi) return;
            App.State.Settings.AiEndpointUrl = AiEndpointBox.Text.Trim();
            App.State.Settings.AiApiKey = AiApiKeyBox.Password;
            App.State.Settings.AiModel = AiModelBox.Text.Trim();
            App.State.SaveSettings();
        }

        private void SettingToggle_Toggled(object sender, RoutedEventArgs e)
        {
            if (_isLoadingUi) return;
            var s = App.State.Settings;

            s.Toolbar.ShowBookmarksBar = ShowBookmarksBarToggle.IsOn;
            s.EnableWorkspacesInTabStrip = EnableWorkspacesToggle.IsOn;
            s.HibernateInactiveTabs = HibernateTabsToggle.IsOn;
            s.OpenNewTabNextToActive = OpenTabNextToggle.IsOn;
            s.WarnBeforeClosingMultipleTabs = WarnClosingToggle.IsOn;

            s.ShowSearchEnginePickerInOmnibox = SearchPickerToggle.IsOn;
            s.SuggestHistoryBookmarksTabs = SuggestToggle.IsOn;
            s.HttpsOnlyMode = HttpsOnlyToggle.IsOn;

            s.Toolbar.ShowBackForward = ShowBackForwardToggle.IsOn;
            s.Toolbar.ShowHomeButton = ShowHomeBtnToggle.IsOn;
            s.Toolbar.ShowDownloadsButton = ShowDownloadsBtnToggle.IsOn;
            s.Toolbar.ShowSidebarRail = ShowSidebarRailToggle.IsOn;
            s.Toolbar.ShowStatusBar = ShowStatusBarToggle.IsOn;
            s.Toolbar.ShowPageTiling = ShowPageTilingToggle.IsOn;
            s.Toolbar.ShowScreenshotButton = ShowScreenshotBtnToggle.IsOn;
            s.Toolbar.ShowZoomControls = ShowZoomControlsToggle.IsOn;

            s.DnsOverHttpsEnabled = DohToggle.IsOn;
            s.ClearCookiesAndCacheOnExit = ClearOnExitToggle.IsOn;
            s.EnableMouseGestures = MouseGesturesToggle.IsOn;
            s.AutoCheckUpdates = AutoCheckUpdatesToggle.IsOn;

            App.State.SaveSettings();
        }

        private void ResetToolbarBtn_Click(object sender, RoutedEventArgs e)
        {
            App.State.ResetToolbarDefaults();
            Refresh();
        }

        private void ClearHistoryNowBtn_Click(object sender, RoutedEventArgs e)
        {
            App.State.ClearHistory();
            PrivacyActionStatusText.Text = App.State.Loc.T("ClearHistory") + " — OK";
            PrivacyActionStatusText.Visibility = Visibility.Visible;
        }

        private async void ClearBrowsingDataBtn_Click(object sender, RoutedEventArgs e)
        {
            if (ClearBrowsingDataRequested != null)
            {
                await ClearBrowsingDataRequested();
            }
            PrivacyActionStatusText.Text = App.State.Loc.T("BrowsingDataCleared");
            PrivacyActionStatusText.Visibility = Visibility.Visible;
        }

        private async void CheckUpdatesBtn_Click(object sender, RoutedEventArgs e)
        {
            var loc = App.State.Loc;
            CheckUpdatesBtn.IsEnabled = false;
            InstallUpdateBtn.Visibility = Visibility.Collapsed;
            UpdateStatusText.Text = loc.T("CheckingUpdates");

            try
            {
                var rel = await App.State.Updates.CheckForUpdatesAsync();
                _pendingRelease = rel;
                if (rel.IsNewer)
                {
                    UpdateStatusText.Text = $"{loc.T("UpdateAvailable")}: {rel.TagName}\n{rel.ReleaseNotes}".Trim();
                    if (!string.IsNullOrEmpty(rel.DownloadZipUrl))
                    {
                        InstallUpdateBtn.Visibility = Visibility.Visible;
                    }
                }
                else
                {
                    UpdateStatusText.Text = $"{loc.T("UpToDate")} ({rel.TagName}).";
                }
            }
            catch (Exception ex)
            {
                UpdateStatusText.Text = $"{loc.T("UpdateError")}: {ex.Message}";
            }
            finally
            {
                CheckUpdatesBtn.IsEnabled = true;
            }
        }

        private async void InstallUpdateBtn_Click(object sender, RoutedEventArgs e)
        {
            if (_pendingRelease == null) return;
            var loc = App.State.Loc;
            InstallUpdateBtn.IsEnabled = false;
            UpdateProgressBar.Visibility = Visibility.Visible;
            UpdateProgressBar.Value = 0;
            UpdateStatusText.Text = loc.T("DownloadingUpdate");

            try
            {
                var progress = new Progress<double>(p => UpdateProgressBar.Value = p * 100.0);
                await App.State.Updates.DownloadAndApplyUpdateAsync(_pendingRelease, progress);
                Application.Current.Exit();
            }
            catch (Exception ex)
            {
                UpdateStatusText.Text = $"{loc.T("UpdateError")}: {ex.Message}";
                InstallUpdateBtn.IsEnabled = true;
            }
        }

        private void OpenReleasesBtn_Click(object sender, RoutedEventArgs e)
        {
            OpenUrlRequested?.Invoke($"{UpdateService.RepoUrl}/releases");
        }
    }
}
