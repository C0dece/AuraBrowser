using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using WebView2_WinUI3_Sample.Models;
using WebView2_WinUI3_Sample.Services;

namespace WebView2_WinUI3_Sample.Views
{
    public sealed class ThemePresetVm
    {
        public string Id { get; init; } = string.Empty;
        public string Title { get; init; } = string.Empty;
        public Brush SwatchBrush { get; init; } = new SolidColorBrush(Microsoft.UI.Colors.DodgerBlue);
        public Brush CardBg { get; init; } = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        public Brush CardBorder { get; init; } = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
    }

    public sealed class ToolbarEditorItemVm
    {
        public int Index { get; init; }
        public string Token { get; init; } = string.Empty;
        public string Label { get; init; } = string.Empty;
        public string Glyph { get; init; } = "\uE713";
        public Visibility RemoveVisibility { get; init; } = Visibility.Visible;
    }

    public sealed partial class SettingsView : UserControl
    {
        private bool _isLoadingUi;
        private int _activeCategory;
        private string _editingPanel = "address"; // address | status | sidebar
        private UpdateReleaseInfo? _pendingRelease;
        private readonly ObservableCollection<ToolbarEditorItemVm> _editorItems = new();

        public event Action<string>? OpenUrlRequested;
        public event Func<System.Threading.Tasks.Task>? ClearBrowsingDataRequested;

        public SettingsView()
        {
            _isLoadingUi = true;
            this.InitializeComponent();
            PanelOpacitySlider.Maximum = 100;
            PanelOpacitySlider.Minimum = 0;
            BlurTintSlider.Maximum = 100;
            BlurTintSlider.Minimum = 0;
            BlurIntensitySlider.Maximum = 100;
            BlurIntensitySlider.Minimum = 0;
            IconTileOpacitySlider.Maximum = 100;
            IconTileOpacitySlider.Minimum = 0;
            TabsRadiusSlider.Maximum = 18;
            TabsRadiusSlider.Minimum = 0;
            OmniboxRadiusSlider.Maximum = 22;
            OmniboxRadiusSlider.Minimum = 0;
            ButtonsRadiusSlider.Maximum = 18;
            ButtonsRadiusSlider.Minimum = 0;
            PopupsRadiusSlider.Maximum = 24;
            PopupsRadiusSlider.Minimum = 0;
            ViewportRadiusSlider.Maximum = 24;
            ViewportRadiusSlider.Minimum = 0;
            UpdateProgressBar.Maximum = 100;
            UpdateProgressBar.Minimum = 0;
            _isLoadingUi = false;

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

        public void SelectToolbarPanel(string panel)
        {
            _editingPanel = panel is "status" or "sidebar" ? panel : "address";
            RefreshToolbarEditor();
        }

        public void Refresh()
        {
            _isLoadingUi = true;
            try
            {
                var loc = App.State.Loc;
                var s = App.State.Settings;
                var tb = s.Toolbar;

                SettingsHeaderText.Text = loc.T("Settings");
                NavAppearanceText.Text = loc.T("Settings_Appearance");
                NavTabsText.Text = loc.T("Settings_Tabs");
                NavSpeedDialText.Text = loc.T("Settings_SpeedDial");
                NavSearchText.Text = loc.T("Settings_Search");
                NavToolbarText.Text = loc.T("Settings_Toolbar");
                NavPrivacyText.Text = loc.T("Settings_Privacy");
                NavShortcutsText.Text = loc.T("Settings_Shortcuts");
                NavUpdatesText.Text = loc.T("Settings_Updates");

                // Appearance
                AppearanceTitleText.Text = loc.T("Settings_Appearance");
                AppearanceDescText.Text = loc.T("Appearance_Desc");
                ThemePresetsLabel.Text = loc.T("ThemePresets");
                LanguageLabel.Text = loc.T("InterfaceLanguage");
                ThemeModeLabel.Text = loc.T("ThemeMode");
                ThemeLightBtn.Content = loc.T("Light");
                ThemeDarkBtn.Content = loc.T("Dark");
                ThemeSystemBtn.Content = loc.T("System");
                MaterialLabel.Text = loc.T("WindowMaterial");
                MatAcrylicClearBtn.Content = loc.T("AcrylicClear");
                MatAcrylicBtn.Content = loc.T("Acrylic");
                MatMicaBtn.Content = loc.T("Mica");
                MatMicaAltBtn.Content = loc.T("MicaAlt");
                MatSolidBtn.Content = loc.T("Solid");
                TabPosLabel.Text = loc.T("TabBarPosition");
                TabPosTopBtn.Content = loc.T("Top");
                TabPosLeftBtn.Content = loc.T("Left");
                TabPosBottomBtn.Content = loc.T("Bottom");
                UiDensityLabel.Text = loc.T("UiDensity");
                DensityCompactBtn.Content = loc.T("DensityCompact");
                DensityNormalBtn.Content = loc.T("DensityNormal");
                DensityRelaxedBtn.Content = loc.T("DensityRelaxed");

                AdaptWindowsLabel.Text = loc.T("AdaptToWindows");
                AccentHeaderLabel.Text = loc.T("AccentHeaderTabs");
                TransparentPanelsLabel.Text = loc.T("TransparentPanels");
                TransparentOmniboxLabel.Text = loc.T("TransparentOmnibox");
                PanelOpacityLabel.Text = loc.T("PanelOpacity");
                BlurTintLabel.Text = loc.T("BlurTint");
                BlurIntensityLabel.Text = loc.T("BlurIntensity");
                GlassTintBox.Header = loc.T("GlassTintColor");
                IconTileGroupLabel.Text = loc.T("IconTileGroup");
                IconTileOpacityLabel.Text = loc.T("IconTileOpacity");
                IconTileColorBox.Header = loc.T("IconTileColor");
                AccentColorLabel.Text = loc.T("AccentColor");

                CornerRadiusSectionTitle.Text = loc.T("CornerRadiusSection");
                TabsRadiusLabel.Text = loc.T("TabsRadiusLabel");
                OmniboxRadiusLabel.Text = loc.T("OmniboxRadiusLabel");
                ButtonsRadiusLabel.Text = loc.T("ButtonsRadiusLabel");
                PopupsRadiusLabel.Text = loc.T("PopupsRadiusLabel");
                ViewportRadiusLabel.Text = loc.T("ViewportRadiusLabel");
                ViewportCornersWhichLabel.Text = loc.T("ViewportCornersWhich");
                ViewportTopLeftCheck.Content = loc.T("CornerTopLeft");
                ViewportTopRightCheck.Content = loc.T("CornerTopRight");
                ViewportBottomLeftCheck.Content = loc.T("CornerBottomLeft");
                ViewportBottomRightCheck.Content = loc.T("CornerBottomRight");

                CustomColorsTitleText.Text = loc.T("CustomThemeColors");
                ClearCustomColorsBtn.Content = loc.T("ClearCustomColors");
                CustomBgBox.Header = loc.T("CustomBgColor");
                CustomSurfaceBox.Header = loc.T("CustomSurfaceColor");
                CustomTextBox.Header = loc.T("CustomTextColor");
                CustomHighlightBox.Header = loc.T("CustomHighlightColor");

                SelectComboByTag(LanguageCombo, s.Language);
                AdaptWindowsToggle.IsOn = s.AdaptToWindowsColors;
                AccentHeaderToggle.IsOn = s.AccentActiveTabAndHeader;
                TransparentPanelsToggle.IsOn = s.TransparentPanels;
                TransparentOmniboxToggle.IsOn = s.TransparentOmnibox;
                PanelOpacitySlider.Value = Math.Clamp(s.PanelOpacityPercent, 0, 100);
                PanelOpacityValueText.Text = $"{s.PanelOpacityPercent}%";
                BlurTintSlider.Value = Math.Clamp(s.BlurTintPercent, 0, 100);
                BlurTintValueText.Text = $"{s.BlurTintPercent}%";
                BlurIntensitySlider.Value = Math.Clamp(s.BlurIntensityPercent, 0, 100);
                BlurIntensityValueText.Text = $"{s.BlurIntensityPercent}%";
                GlassTintBox.Text = s.GlassTintColorHex;
                IconTileOpacitySlider.Value = Math.Clamp(s.IconTileOpacityPercent, 0, 100);
                IconTileOpacityValueText.Text = $"{s.IconTileOpacityPercent}%";
                IconTileColorBox.Text = s.IconTileBackgroundHex;

                TabsRadiusSlider.Value = Math.Clamp(s.TabsCornerRadius, 0, 18);
                TabsRadiusValueText.Text = $"{s.TabsCornerRadius}px";
                OmniboxRadiusSlider.Value = Math.Clamp(s.OmniboxCornerRadius, 0, 22);
                OmniboxRadiusValueText.Text = $"{s.OmniboxCornerRadius}px";
                ButtonsRadiusSlider.Value = Math.Clamp(s.ButtonsCornerRadius, 0, 18);
                ButtonsRadiusValueText.Text = $"{s.ButtonsCornerRadius}px";
                PopupsRadiusSlider.Value = Math.Clamp(s.CardsCornerRadius, 0, 24);
                PopupsRadiusValueText.Text = $"{s.CardsCornerRadius}px";
                ViewportRadiusSlider.Value = Math.Clamp(s.ViewportCornerRadius, 0, 24);
                ViewportRadiusValueText.Text = $"{s.ViewportCornerRadius}px";

                RoundTabsToggle.IsOn = s.RoundTabs;
                RoundOmniboxToggle.IsOn = s.RoundOmnibox;
                RoundButtonsToggle.IsOn = s.RoundButtons;
                ApplyRadiusViewportToggle.IsOn = s.ApplyCornerRadiusToViewport;
                RoundPopupsToggle.IsOn = s.RoundPopupsAndCards;
                ViewportTopLeftCheck.IsChecked = s.ViewportRoundTopLeft;
                ViewportTopRightCheck.IsChecked = s.ViewportRoundTopRight;
                ViewportBottomLeftCheck.IsChecked = s.ViewportRoundBottomLeft;
                ViewportBottomRightCheck.IsChecked = s.ViewportRoundBottomRight;

                CustomBgBox.Text = s.CustomBackgroundHex;
                CustomSurfaceBox.Text = s.CustomSurfaceHex;
                CustomTextBox.Text = s.CustomTextHex;
                CustomHighlightBox.Text = s.CustomHighlightHex;

                RenderThemePresets();
                HighlightSelectedButtons();

                // Tabs
                TabsTitleText.Text = loc.T("Settings_Tabs");
                EnableWorkspacesLabel.Text = loc.T("EnableWorkspaces");
                CompactTabsLabel.Text = loc.T("CompactTabs");
                ShowCloseInactiveLabel.Text = loc.T("ShowCloseInactive");
                OpenTabNextLabel.Text = loc.T("OpenNewTabNext");
                HibernateTabsLabel.Text = loc.T("HibernateInactiveTabs");
                RestoreSessionLabel.Text = loc.T("RestoreSession");
                WarnClosingLabel.Text = loc.T("WarnClosingTabs");

                EnableWorkspacesToggle.IsOn = s.EnableWorkspacesInTabStrip;
                CompactTabsToggle.IsOn = s.CompactTabs;
                ShowCloseInactiveToggle.IsOn = s.ShowCloseButtonOnInactiveTabs;
                OpenTabNextToggle.IsOn = s.OpenNewTabNextToActive;
                HibernateTabsToggle.IsOn = s.HibernateInactiveTabs;
                RestoreSessionToggle.IsOn = s.RestoreSessionOnStartup;
                WarnClosingToggle.IsOn = s.WarnBeforeClosingMultipleTabs;

                // Search
                SearchTitleText.Text = loc.T("Settings_Search");
                DefaultEngineLabel.Text = loc.T("DefaultSearchEngine");
                SearchPickerLabel.Text = loc.T("SearchPickerOmnibox");
                SuggestLabel.Text = loc.T("SuggestHistoryBookmarks");
                SelectAllFocusLabel.Text = loc.T("SelectAllOnFocus");
                HttpsOnlyLabel.Text = loc.T("HttpsOnlyMode");
                HomePageLabel.Text = loc.T("HomePageUrl");
                SelectComboByTag(SearchEngineCombo, s.DefaultSearchEngineId);
                SearchPickerToggle.IsOn = s.ShowSearchEnginePickerInOmnibox;
                SuggestToggle.IsOn = s.SuggestHistoryBookmarksTabs;
                SelectAllFocusToggle.IsOn = s.SelectUrlOnFocus;
                HttpsOnlyToggle.IsOn = s.HttpsOnlyMode;
                HomePageBox.Text = s.HomePageUrl;

                // Toolbar & Panel Editor
                ToolbarTitleText.Text = loc.T("Settings_Toolbar");
                ToolbarDescText.Text = loc.T("ToolbarEditorDesc");
                ResetToolbarBtn.Content = loc.T("ResetDefaults");
                PanelVisibilityGroupLabel.Text = loc.T("PanelVisibility");
                ShowTabBarLabel.Text = loc.T("ShowTabBar");
                ShowAddressBarLabel.Text = loc.T("ShowAddressBar");
                ShowBookmarksBarLabel.Text = loc.T("ShowBookmarksBar");
                ShowSidebarRailLabel.Text = loc.T("ShowSidebarRail");
                ShowStatusBarLabel.Text = loc.T("ShowStatusBar");
                ShowPanelToggleButtonsLabel.Text = loc.T("ShowPanelToggleButtons");
                AutoHideBookmarksBarLabel.Text = loc.T("AutoHideBookmarksBar");
                AutoHideSidebarRailLabel.Text = loc.T("AutoHideSidebarRail");
                AutoHideStatusBarLabel.Text = loc.T("AutoHideStatusBar");

                ShowTabBarToggle.IsOn = tb.ShowTabBar;
                ShowAddressBarToggle.IsOn = tb.ShowAddressBar;
                ShowBookmarksBarToggle.IsOn = tb.ShowBookmarksBar;
                ShowSidebarRailToggle.IsOn = tb.ShowSidebarRail;
                ShowStatusBarToggle.IsOn = tb.ShowStatusBar;
                ShowPanelToggleButtonsToggle.IsOn = s.ShowPanelToggleButtons;
                AutoHideBookmarksBarToggle.IsOn = s.AutoHideBookmarksBar;
                AutoHideSidebarRailToggle.IsOn = s.AutoHideSidebarRail;
                AutoHideStatusBarToggle.IsOn = s.AutoHideStatusBar;

                // Speed Dial Settings
                SpeedDialTitleText.Text = loc.T("Settings_SpeedDial");
                SpeedDialDescText.Text = loc.T("Settings_SpeedDial_Desc");
                SpeedDialTileSizeLabel.Text = loc.T("SpeedDialTileSize");
                SpeedDialSizeSmallBtn.Content = loc.T("SizeSmall");
                SpeedDialSizeMediumBtn.Content = loc.T("SizeMedium");
                SpeedDialSizeLargeBtn.Content = loc.T("SizeLarge");
                SpeedDialShowSearchLabel.Text = loc.T("SpeedDialShowSearch");
                SpeedDialShowUrlsLabel.Text = loc.T("SpeedDialShowUrls");
                SpeedDialShowWsLabel.Text = loc.T("SpeedDialShowWorkspaceLabel");
                SpeedDialBgBox.Header = loc.T("SpeedDialBgColor");
                ResetSpeedDialTilesBtn.Content = loc.T("ResetSpeedDialTiles");

                SpeedDialShowSearchToggle.IsOn = s.SpeedDialShowSearch;
                SpeedDialShowUrlsToggle.IsOn = s.SpeedDialShowUrls;
                SpeedDialShowWsToggle.IsOn = s.SpeedDialShowWorkspaceLabel;
                SpeedDialBgBox.Text = s.SpeedDialBackgroundHex;

                EditingPanelLabel.Text = loc.T("EditingPanelLabel");
                EditPanelAddressBtn.Content = loc.T("TopAddressBarGroup");
                EditPanelStatusBtn.Content = loc.T("BottomStatusBarGroup");
                EditPanelSidebarBtn.Content = loc.T("LeftSidebarGroup");
                ActivePanelItemsLabel.Text = loc.T("ActivePanelItems");
                AvailableItemsLabel.Text = loc.T("AvailableItems");
                RefreshToolbarEditor();

                // Privacy
                PrivacyTitleText.Text = loc.T("Settings_Privacy");
                AdBlockerLabel.Text = loc.T("TrackerAdBlocker");
                AdOffItem.Content = loc.T("AdBlockerOff");
                AdStdItem.Content = loc.T("AdBlockerStandard");
                AdStrictItem.Content = loc.T("AdBlockerStrict");
                SelectComboByTag(AdBlockerCombo, s.AdBlocker.ToString());
                StatusAdBlockLabel.Text = loc.T("StatusAdBlock");
                StatusAdBlockToggle.IsOn = tb.ShowStatusAdBlockCount;
                DohLabel.Text = loc.T("DnsOverHttps");
                DohToggle.IsOn = s.DnsOverHttpsEnabled;
                BlockPopupsLabel.Text = loc.T("BlockPopups");
                BlockPopupsToggle.IsOn = s.BlockPopups;
                SmoothScrollingLabel.Text = loc.T("SmoothScrolling");
                SmoothScrollingToggle.IsOn = s.SmoothScrolling;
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

        private void RenderThemePresets()
        {
            var res = Application.Current.Resources;
            var activeBg = (Brush)res["AuraSecondaryContainerBrush"];
            var normalBg = (Brush)res["AuraSurfaceHighBrush"];
            var activeBorder = (Brush)res["AuraPrimaryBrush"];
            var normalBorder = (Brush)res["AuraOutlineVariantBrush"];
            bool isEn = App.State.Loc.CurrentLanguage == "en";
            var currentId = App.State.Settings.ThemePresetId;

            ThemePresetsGrid.ItemsSource = ThemeService.GetPresets().Select(p =>
            {
                bool active = p.Id == currentId;
                return new ThemePresetVm
                {
                    Id = p.Id,
                    Title = isEn ? p.NameEn : p.NameRu,
                    SwatchBrush = new SolidColorBrush(ThemeService.ParseHex(p.AccentHex, Microsoft.UI.Colors.DodgerBlue)),
                    CardBg = active ? activeBg : normalBg,
                    CardBorder = active ? activeBorder : normalBorder
                };
            }).ToList();
        }

        private void ThemePresetBtn_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string id)
            {
                var preset = ThemeService.GetPresets().FirstOrDefault(p => p.Id == id);
                if (preset == null) return;
                var s = App.State.Settings;
                s.ThemePresetId = preset.Id;
                s.ThemeMode = preset.Mode;
                s.WindowMaterial = preset.Material;
                s.AccentColorHex = preset.AccentHex;
                s.CustomBackgroundHex = preset.BackgroundHex;
                s.CustomSurfaceHex = preset.SurfaceHex;
                s.CustomTextHex = preset.TextHex;
                s.CustomHighlightHex = preset.HighlightHex;
                s.PanelOpacityPercent = preset.PanelOpacityPercent;
                s.BlurTintPercent = preset.BlurTintPercent;
                s.CornerRadius = preset.CornerRadius;
                s.AdaptToWindowsColors = preset.AdaptToWindows;
                s.AccentActiveTabAndHeader = preset.AccentHeader;
                s.TransparentPanels = preset.Material != WindowMaterialOption.Solid;
                App.State.SaveSettings();
                Refresh();
            }
        }

        private List<string> GetEditingOrderList()
        {
            var tb = App.State.Settings.Toolbar;
            return _editingPanel switch
            {
                "status" => tb.StatusBarOrder,
                "sidebar" => tb.SidebarRailOrder,
                _ => tb.AddressBarOrder
            };
        }

        private static (string LabelRu, string LabelEn, string Glyph) DescribeToken(string token) => token switch
        {
            "Back" => ("Назад", "Back", "\uE72B"),
            "Forward" => ("Вперёд", "Forward", "\uE72A"),
            "Reload" => ("Обновить", "Reload", "\uE72C"),
            "Home" => ("Домой", "Home", "\uE80F"),
            "Omnibox" => ("Адресная строка (Омнибокс)", "Address Bar (Omnibox)", "\uE721"),
            "PinnedExtensions" => ("Закреплённые расширения", "Pinned Extensions", "\uE718"),
            "Extensions" => ("Расширения", "Extensions", "\uEA86"),
            "Downloads" => ("Загрузки", "Downloads", "\uE896"),
            "Menu" => ("Главное меню", "Main Menu", "\uE712"),
            "SplitMode" => ("Режим Сплита (1/2/2x2)", "Split Mode", "\uE8A9"),
            "Screenshot" => ("Скриншот", "Screenshot", "\uE722"),
            "Zoom" => ("Масштаб (- 100% +)", "Zoom Controls", "\uE8A3"),
            "Settings" => ("Настройки", "Settings", "\uE713"),
            "TabSearch" => ("Быстрые команды", "Quick Commands", "\uE756"),
            "Bookmarks" => ("Закладки", "Bookmarks", "\uE728"),
            "History" => ("История", "History", "\uE81C"),
            "Separator" => ("Разделитель |", "Separator |", "\uE7C3"),
            "FlexibleSpace" => ("Гибкий отступ ↔", "Flexible Spacer ↔", "\uE76F"),
            _ => (token, token, "\uE713")
        };

        private static string[] GetAvailableTokensForPanel(string panel) => panel switch
        {
            "status" => new[] { "SplitMode", "Screenshot", "Zoom", "Separator" },
            "sidebar" => new[] { "Bookmarks", "History", "Downloads" },
            _ => new[] { "Back", "Forward", "Reload", "Home", "PinnedExtensions", "Extensions", "Downloads", "Menu", "SplitMode", "Screenshot", "Settings", "TabSearch", "Separator", "FlexibleSpace" }
        };

        private void RefreshToolbarEditor()
        {
            bool isEn = App.State.Loc.CurrentLanguage == "en";
            StyleOptionBtn(EditPanelAddressBtn, _editingPanel == "address");
            StyleOptionBtn(EditPanelStatusBtn, _editingPanel == "status");
            StyleOptionBtn(EditPanelSidebarBtn, _editingPanel == "sidebar");

            var list = GetEditingOrderList();
            _editorItems.Clear();
            for (int i = 0; i < list.Count; i++)
            {
                var t = list[i];
                var d = DescribeToken(t);
                _editorItems.Add(new ToolbarEditorItemVm
                {
                    Index = i,
                    Token = t,
                    Label = isEn ? d.LabelEn : d.LabelRu,
                    Glyph = d.Glyph,
                    RemoveVisibility = t == "Omnibox" ? Visibility.Collapsed : Visibility.Visible
                });
            }
            ActivePanelItemsList.ItemsSource = _editorItems;

            AvailablePanelItemsControl.ItemsSource = GetAvailableTokensForPanel(_editingPanel).Select(t =>
            {
                var d = DescribeToken(t);
                return new ToolbarEditorItemVm
                {
                    Token = t,
                    Label = isEn ? d.LabelEn : d.LabelRu,
                    Glyph = d.Glyph
                };
            }).ToList();
        }

        private void EditPanelSelect_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button b && b.Tag is string panel)
            {
                _editingPanel = panel;
                RefreshToolbarEditor();
            }
        }

        private void ActivePanelItemsList_DragItemsCompleted(ListViewBase sender, DragItemsCompletedEventArgs args)
        {
            var list = GetEditingOrderList();
            list.Clear();
            foreach (var item in _editorItems)
            {
                list.Add(item.Token);
            }
            App.State.SaveSettings();
            RefreshToolbarEditor();
        }

        private void ToolbarMoveUp_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button b && b.Tag is int idx && idx > 0)
            {
                var list = GetEditingOrderList();
                if (idx < list.Count)
                {
                    (list[idx - 1], list[idx]) = (list[idx], list[idx - 1]);
                    App.State.SaveSettings();
                    RefreshToolbarEditor();
                }
            }
        }

        private void ToolbarMoveDown_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button b && b.Tag is int idx)
            {
                var list = GetEditingOrderList();
                if (idx >= 0 && idx + 1 < list.Count)
                {
                    (list[idx], list[idx + 1]) = (list[idx + 1], list[idx]);
                    App.State.SaveSettings();
                    RefreshToolbarEditor();
                }
            }
        }

        private void ToolbarRemoveItem_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button b && b.Tag is int idx)
            {
                var list = GetEditingOrderList();
                if (idx >= 0 && idx < list.Count && list[idx] != "Omnibox")
                {
                    list.RemoveAt(idx);
                    App.State.SaveSettings();
                    RefreshToolbarEditor();
                }
            }
        }

        private void ToolbarAddAvailable_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button b && b.Tag is string token)
            {
                var list = GetEditingOrderList();
                if (token != "Separator" && token != "FlexibleSpace" && list.Contains(token))
                {
                    return;
                }
                list.Add(token);
                App.State.SaveSettings();
                RefreshToolbarEditor();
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
                SectionPrivacy, SectionShortcuts, SectionUpdates, SectionSpeedDial
            };
            var navButtons = new[]
            {
                NavAppearance, NavTabs, NavSearch, NavToolbar,
                NavPrivacy, NavShortcuts, NavUpdates, NavSpeedDial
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

            StyleOptionBtn(MatAcrylicClearBtn, s.WindowMaterial == WindowMaterialOption.AcrylicClear);
            StyleOptionBtn(MatAcrylicBtn, s.WindowMaterial == WindowMaterialOption.Acrylic);
            StyleOptionBtn(MatMicaBtn, s.WindowMaterial == WindowMaterialOption.Mica);
            StyleOptionBtn(MatMicaAltBtn, s.WindowMaterial == WindowMaterialOption.MicaAlt);
            StyleOptionBtn(MatSolidBtn, s.WindowMaterial == WindowMaterialOption.Solid);

            StyleOptionBtn(TabPosTopBtn, s.TabBarPosition == TabBarPositionOption.Top);
            StyleOptionBtn(TabPosLeftBtn, s.TabBarPosition == TabBarPositionOption.Left);
            StyleOptionBtn(TabPosBottomBtn, s.TabBarPosition == TabBarPositionOption.Bottom);

            StyleOptionBtn(DensityCompactBtn, s.UiDensity == UiDensityOption.Compact);
            StyleOptionBtn(DensityNormalBtn, s.UiDensity == UiDensityOption.Normal);
            StyleOptionBtn(DensityRelaxedBtn, s.UiDensity == UiDensityOption.Relaxed);

            var activeBorder = (Brush)Application.Current.Resources["AuraOnSurfaceBrush"];
            var inactiveBorder = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
            foreach (var btn in AccentPalettePanel.Children.OfType<Button>())
            {
                bool isSel = string.Equals(btn.Tag?.ToString(), s.AccentColorHex, StringComparison.OrdinalIgnoreCase);
                btn.BorderBrush = isSel ? activeBorder : inactiveBorder;
            }
            StyleOptionBtn(SpeedDialSizeSmallBtn, s.SpeedDialTileSize == "Small");
            StyleOptionBtn(SpeedDialSizeMediumBtn, s.SpeedDialTileSize != "Small" && s.SpeedDialTileSize != "Large");
            StyleOptionBtn(SpeedDialSizeLargeBtn, s.SpeedDialTileSize == "Large");

            var cardCorner = new CornerRadius(s.RoundPopupsAndCards ? Math.Clamp(s.CardsCornerRadius, 0, 24) : 0);
            CardAppearanceBase.CornerRadius = cardCorner;
            CardAppearanceGlass.CornerRadius = cardCorner;
            CardAppearanceRadius.CornerRadius = cardCorner;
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
                App.State.Settings.ThemePresetId = "custom";
                App.State.SaveSettings();
                HighlightSelectedButtons();
            }
        }

        private void MaterialBtn_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && Enum.TryParse<WindowMaterialOption>(btn.Tag?.ToString(), out var mat))
            {
                App.State.Settings.WindowMaterial = mat;
                App.State.Settings.ThemePresetId = "custom";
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

        private void DensityBtn_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && Enum.TryParse<UiDensityOption>(btn.Tag?.ToString(), out var den))
            {
                App.State.Settings.UiDensity = den;
                App.State.SaveSettings();
                HighlightSelectedButtons();
            }
        }

        private void AccentBtn_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string hex)
            {
                App.State.Settings.AccentColorHex = hex;
                App.State.Settings.AdaptToWindowsColors = false;
                App.State.Settings.ThemePresetId = "custom";
                _isLoadingUi = true;
                AdaptWindowsToggle.IsOn = false;
                _isLoadingUi = false;
                App.State.SaveSettings();
            }
        }

        private void ViewportCorner_Changed(object sender, RoutedEventArgs e)
        {
            if (_isLoadingUi) return;
            var s = App.State.Settings;
            s.ViewportRoundTopLeft = ViewportTopLeftCheck.IsChecked == true;
            s.ViewportRoundTopRight = ViewportTopRightCheck.IsChecked == true;
            s.ViewportRoundBottomLeft = ViewportBottomLeftCheck.IsChecked == true;
            s.ViewportRoundBottomRight = ViewportBottomRightCheck.IsChecked == true;
            App.State.SaveSettings();
        }

        private void SpeedDialSizeBtn_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string size)
            {
                App.State.Settings.SpeedDialTileSize = size;
                App.State.SaveSettings();
                HighlightSelectedButtons();
            }
        }

        private void ResetSpeedDialTilesBtn_Click(object sender, RoutedEventArgs e)
        {
            App.State.ResetSpeedDialDefaults();
            SpeedDialStatusText.Text = App.State.Loc.T("SpeedDialTilesResetDone");
            SpeedDialStatusText.Visibility = Visibility.Visible;
        }

        private void AppearanceSlider_ValueChanged(object sender, RangeBaseValueChangedEventArgs e)
        {
            if (_isLoadingUi) return;
            var s = App.State.Settings;
            s.PanelOpacityPercent = (int)Math.Round(PanelOpacitySlider.Value);
            s.BlurTintPercent = (int)Math.Round(BlurTintSlider.Value);
            s.BlurIntensityPercent = (int)Math.Round(BlurIntensitySlider.Value);
            s.IconTileOpacityPercent = (int)Math.Round(IconTileOpacitySlider.Value);
            s.TabsCornerRadius = (int)Math.Round(TabsRadiusSlider.Value);
            s.OmniboxCornerRadius = (int)Math.Round(OmniboxRadiusSlider.Value);
            s.ButtonsCornerRadius = (int)Math.Round(ButtonsRadiusSlider.Value);
            s.CardsCornerRadius = (int)Math.Round(PopupsRadiusSlider.Value);
            s.ViewportCornerRadius = (int)Math.Round(ViewportRadiusSlider.Value);
            s.CornerRadius = s.CardsCornerRadius;

            PanelOpacityValueText.Text = $"{s.PanelOpacityPercent}%";
            BlurTintValueText.Text = $"{s.BlurTintPercent}%";
            BlurIntensityValueText.Text = $"{s.BlurIntensityPercent}%";
            IconTileOpacityValueText.Text = $"{s.IconTileOpacityPercent}%";
            TabsRadiusValueText.Text = $"{s.TabsCornerRadius}px";
            OmniboxRadiusValueText.Text = $"{s.OmniboxCornerRadius}px";
            ButtonsRadiusValueText.Text = $"{s.ButtonsCornerRadius}px";
            PopupsRadiusValueText.Text = $"{s.CardsCornerRadius}px";
            ViewportRadiusValueText.Text = $"{s.ViewportCornerRadius}px";
            App.State.SaveSettings();
        }

        private void CustomColorBox_LostFocus(object sender, RoutedEventArgs e)
        {
            if (_isLoadingUi) return;
            var s = App.State.Settings;
            s.CustomBackgroundHex = CustomBgBox.Text.Trim();
            s.CustomSurfaceHex = CustomSurfaceBox.Text.Trim();
            s.CustomTextHex = CustomTextBox.Text.Trim();
            s.CustomHighlightHex = CustomHighlightBox.Text.Trim();
            s.GlassTintColorHex = GlassTintBox.Text.Trim();
            s.IconTileBackgroundHex = IconTileColorBox.Text.Trim();
            s.SpeedDialBackgroundHex = SpeedDialBgBox.Text.Trim();
            s.ThemePresetId = "custom";
            App.State.SaveSettings();
        }

        private void ClearCustomColorsBtn_Click(object sender, RoutedEventArgs e)
        {
            var s = App.State.Settings;
            s.CustomBackgroundHex = string.Empty;
            s.CustomSurfaceHex = string.Empty;
            s.CustomTextHex = string.Empty;
            s.CustomHighlightHex = string.Empty;
            s.GlassTintColorHex = string.Empty;
            s.IconTileBackgroundHex = string.Empty;
            CustomBgBox.Text = string.Empty;
            CustomSurfaceBox.Text = string.Empty;
            CustomTextBox.Text = string.Empty;
            CustomHighlightBox.Text = string.Empty;
            GlassTintBox.Text = string.Empty;
            IconTileColorBox.Text = string.Empty;
            App.State.SaveSettings();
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

        private void SettingToggle_Toggled(object sender, RoutedEventArgs e)
        {
            if (_isLoadingUi) return;
            var s = App.State.Settings;

            s.AdaptToWindowsColors = AdaptWindowsToggle.IsOn;
            s.AccentActiveTabAndHeader = AccentHeaderToggle.IsOn;
            s.TransparentPanels = TransparentPanelsToggle.IsOn;
            s.TransparentOmnibox = TransparentOmniboxToggle.IsOn;
            s.RoundTabs = RoundTabsToggle.IsOn;
            s.RoundOmnibox = RoundOmniboxToggle.IsOn;
            s.RoundButtons = RoundButtonsToggle.IsOn;
            s.ApplyCornerRadiusToViewport = ApplyRadiusViewportToggle.IsOn;
            s.RoundPopupsAndCards = RoundPopupsToggle.IsOn;

            s.EnableWorkspacesInTabStrip = EnableWorkspacesToggle.IsOn;
            s.CompactTabs = CompactTabsToggle.IsOn;
            s.ShowCloseButtonOnInactiveTabs = ShowCloseInactiveToggle.IsOn;
            s.OpenNewTabNextToActive = OpenTabNextToggle.IsOn;
            s.HibernateInactiveTabs = HibernateTabsToggle.IsOn;
            s.RestoreSessionOnStartup = RestoreSessionToggle.IsOn;
            s.WarnBeforeClosingMultipleTabs = WarnClosingToggle.IsOn;

            s.ShowSearchEnginePickerInOmnibox = SearchPickerToggle.IsOn;
            s.SuggestHistoryBookmarksTabs = SuggestToggle.IsOn;
            s.SelectUrlOnFocus = SelectAllFocusToggle.IsOn;
            s.HttpsOnlyMode = HttpsOnlyToggle.IsOn;

            s.Toolbar.ShowTabBar = ShowTabBarToggle.IsOn;
            s.Toolbar.ShowAddressBar = ShowAddressBarToggle.IsOn;
            s.Toolbar.ShowBookmarksBar = ShowBookmarksBarToggle.IsOn;
            s.Toolbar.ShowSidebarRail = ShowSidebarRailToggle.IsOn;
            s.Toolbar.ShowStatusBar = ShowStatusBarToggle.IsOn;
            s.Toolbar.ShowStatusAdBlockCount = StatusAdBlockToggle.IsOn;

            s.ShowPanelToggleButtons = ShowPanelToggleButtonsToggle.IsOn;
            s.AutoHideBookmarksBar = AutoHideBookmarksBarToggle.IsOn;
            s.AutoHideSidebarRail = AutoHideSidebarRailToggle.IsOn;
            s.AutoHideStatusBar = AutoHideStatusBarToggle.IsOn;
            s.SpeedDialShowSearch = SpeedDialShowSearchToggle.IsOn;
            s.SpeedDialShowUrls = SpeedDialShowUrlsToggle.IsOn;
            s.SpeedDialShowWorkspaceLabel = SpeedDialShowWsToggle.IsOn;

            s.DnsOverHttpsEnabled = DohToggle.IsOn;
            s.BlockPopups = BlockPopupsToggle.IsOn;
            s.SmoothScrolling = SmoothScrollingToggle.IsOn;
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
