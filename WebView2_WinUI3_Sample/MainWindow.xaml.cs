using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.Web.WebView2.Core;
using WebView2_WinUI3_Sample.Models;
using WebView2_WinUI3_Sample.Services;
using WebView2_WinUI3_Sample.Views;
using Windows.Foundation;
using Windows.Graphics;
using Windows.System;
using Windows.UI;
using WinRT.Interop;

namespace WebView2_WinUI3_Sample
{
    public sealed partial class MainWindow : Window
    {
        private CoreWebView2Environment? _webViewEnv;
        private CoreWebView2Controller? _backgroundProfileController;
        private readonly Dictionary<string, WebView2> _tabWebViews = new();
        private readonly Dictionary<string, SpeedDialView> _tabSpeedDials = new();
        private readonly Dictionary<string, SettingsView> _tabSettingsViews = new();
        private readonly Dictionary<string, ExtensionsView> _tabExtensionsViews = new();
        private readonly Stack<(string Title, string Url, string WorkspaceId)> _closedTabsHistory = new();

        private readonly List<string> _paneTabIds = new() { string.Empty, string.Empty, string.Empty, string.Empty };
        private readonly List<Border> _activePaneBorders = new();
        private readonly List<(FrameworkElement Host, UIElement Content)> _mountedPaneContents = new();
        private int _activePaneIndex;
        private SidebarSection _activeDrawer = SidebarSection.None;
        private bool _isUpdatingOmniboxText;
        private bool _isLoadingPermToggles;
        private bool _isWindowClosing;
        private Point _gestureStartPoint;
        private bool _isTrackingRightGesture;
        private DispatcherTimer? _hibernateTimer;
        private string? _detectedWebStoreId;
        private double _splitRatio = 0.5;

        // Extra dynamic toolbar buttons created for Vivaldi-style customizable toolbars
        private Button? _dynTabSearchBtn;
        private Button? _dynSplitBtn;
        private Button? _dynScreenshotBtn;
        private Button? _dynSettingsBtn;

        public MainWindow()
        {
            this.InitializeComponent();
            Title = "Aura Browser";

            try
            {
                var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "AuraBrowser.ico");
                if (File.Exists(iconPath))
                {
                    AppWindow.SetIcon(iconPath);
                }
                AppWindow.Resize(new SizeInt32(1380, 860));
            }
            catch
            {
            }

            ExtendsContentIntoTitleBar = true;
            SetTitleBar(AppTitleBarDragArea);

            App.State.SettingsChanged += OnSettingsChanged;
            App.State.Loc.LanguageChanged += OnLanguageChanged;
            App.State.BookmarksChanged += () => DispatcherQueue.TryEnqueue(RenderBookmarksBarAndDrawer);
            App.State.HistoryChanged += () => DispatcherQueue.TryEnqueue(RenderHistoryDrawer);
            App.State.DownloadsChanged += () => DispatcherQueue.TryEnqueue(RenderDownloadsDrawer);
            App.State.NotesChanged += () => DispatcherQueue.TryEnqueue(RenderNotesDrawer);
            App.State.Extensions.ExtensionsChanged += () => DispatcherQueue.TryEnqueue(RenderPinnedExtensions);
            App.State.AdBlocker.BlockedCountChanged += _ => DispatcherQueue.TryEnqueue(UpdateAdBlockStatusText);
            App.State.Theme.WindowsColorValuesChanged += () =>
            {
                if (App.State.Settings.AdaptToWindowsColors || App.State.Settings.ThemeMode == ThemeModeOption.System)
                {
                    DispatcherQueue.TryEnqueue(() =>
                    {
                        ApplyThemeAndSettings();
                        RenderAllChrome();
                    });
                }
            };

            Closed += MainWindow_Closed;
            App.State.Extensions.ProfileInitializer = EnsureBackgroundProfileAsync;

            AttachPanelContextMenus();
            InitializeEnvironmentAndSession();
            ApplyThemeAndSettings();
            ApplyLocalizedTexts();
            StartHibernateTimer();
        }

        private async Task<CoreWebView2Profile?> EnsureBackgroundProfileAsync()
        {
            if (_isWindowClosing) return null;
            if (_webViewEnv == null)
            {
                var options = new CoreWebView2EnvironmentOptions { AreBrowserExtensionsEnabled = true };
                _webViewEnv = await CoreWebView2Environment.CreateWithOptionsAsync(
                    null,
                    App.State.Persistence.WebView2ProfileDir,
                    options);
            }

            if (_backgroundProfileController == null)
            {
                var hwnd = (ulong)WindowNative.GetWindowHandle(this);
                var winRef = CoreWebView2ControllerWindowReference.CreateFromWindowHandle(hwnd);
                _backgroundProfileController = await _webViewEnv.CreateCoreWebView2ControllerAsync(winRef);
                _backgroundProfileController.IsVisible = false;
            }
            return _backgroundProfileController.CoreWebView2?.Profile;
        }

        private async void InitializeEnvironmentAndSession()
        {
            try
            {
                var profile = await EnsureBackgroundProfileAsync();
                if (profile != null)
                {
                    await App.State.Extensions.AttachProfileAsync(profile);
                }
            }
            catch
            {
                try
                {
                    _webViewEnv = await CoreWebView2Environment.CreateAsync();
                }
                catch
                {
                }
            }

            if (!App.State.Settings.RestoreSessionOnStartup)
            {
                var wsId = App.State.Session.ActiveWorkspaceId;
                App.State.Session.Tabs.RemoveAll(t => t.WorkspaceId == wsId);
            }

            EnsureWorkspaceHasTabs(App.State.Session.ActiveWorkspaceId);
            RestoreActiveWorkspacePanes();
            RenderAllChrome();

            if (App.State.Settings.AutoCheckUpdates)
            {
                _ = CheckForUpdatesSilentlyAsync();
            }
        }

        private async Task CheckForUpdatesSilentlyAsync()
        {
            try
            {
                var rel = await App.State.Updates.CheckForUpdatesAsync();
                if (rel.IsNewer)
                {
                    DispatcherQueue.TryEnqueue(() =>
                    {
                        StatusText.Text = $"{App.State.Loc.T("UpdateAvailable")}: {rel.TagName} ({App.State.Loc.T("Settings")} -> {App.State.Loc.T("Settings_Updates")})";
                    });
                }
            }
            catch
            {
            }
        }

        private void StartHibernateTimer()
        {
            _hibernateTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(2) };
            _hibernateTimer.Tick += (_, _) =>
            {
                if (!App.State.Settings.HibernateInactiveTabs) return;
                var cutoff = DateTime.UtcNow.AddMinutes(-Math.Max(5, App.State.Settings.HibernateMinutes));
                var visibleIds = _paneTabIds.Where(id => !string.IsNullOrEmpty(id)).ToHashSet();

                foreach (var tab in App.State.Session.Tabs)
                {
                    if (!tab.IsPinned && !tab.IsHibernated && !visibleIds.Contains(tab.Id) && tab.LastActiveUtc < cutoff)
                    {
                        HibernateTab(tab);
                    }
                }
            };
            _hibernateTimer.Start();
        }

        private void HibernateTab(BrowserTabModel tab)
        {
            tab.IsHibernated = true;
            if (_tabWebViews.Remove(tab.Id, out var wv))
            {
                DetachFromParent(wv);
                try { wv.Close(); } catch { }
            }
            RenderTabs();
        }

        private void OnSettingsChanged()
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                if (_isWindowClosing) return;
                ApplyThemeAndSettings();
                RenderAllChrome();
            });
        }

        private void OnLanguageChanged()
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                if (_isWindowClosing) return;
                ApplyLocalizedTexts();
                RenderAllChrome();
            });
        }

        private void ApplyThemeAndSettings()
        {
            var s = App.State.Settings;
            var tb = s.Toolbar;
            App.State.Theme.ApplyToWindow(this, s);

            // Tab bar placement & visibility
            bool showTabs = tb.ShowTabBar;
            TitleBarGrid.Visibility = (showTabs && s.TabBarPosition == TabBarPositionOption.Top) || s.EnableWorkspacesInTabStrip
                ? Visibility.Visible
                : Visibility.Collapsed;
            TopTabsScroller.Visibility = showTabs && s.TabBarPosition == TabBarPositionOption.Top ? Visibility.Visible : Visibility.Collapsed;
            NewTabTopBtn.Visibility = showTabs && s.TabBarPosition == TabBarPositionOption.Top ? Visibility.Visible : Visibility.Collapsed;
            LeftTabsRail.Visibility = showTabs && s.TabBarPosition == TabBarPositionOption.Left ? Visibility.Visible : Visibility.Collapsed;
            BottomTabsBar.Visibility = showTabs && s.TabBarPosition == TabBarPositionOption.Bottom ? Visibility.Visible : Visibility.Collapsed;

            // Address bar visibility
            AddressToolbarGrid.Visibility = tb.ShowAddressBar ? Visibility.Visible : Visibility.Collapsed;

            // Workspace button & Search engine icon visibility
            WorkspaceBtn.Visibility = s.EnableWorkspacesInTabStrip ? Visibility.Visible : Visibility.Collapsed;
            SearchEnginePillBtn.Visibility = s.ShowSearchEnginePickerInOmnibox ? Visibility.Visible : Visibility.Collapsed;

            // Bookmarks bar & Sidebar & Status bar
            BookmarksBar.Visibility = tb.ShowBookmarksBar ? Visibility.Visible : Visibility.Collapsed;
            SidebarRail.Visibility = tb.ShowSidebarRail ? Visibility.Visible : Visibility.Collapsed;
            if (!tb.ShowSidebarRail && _activeDrawer != SidebarSection.None)
            {
                SetDrawer(SidebarSection.None);
            }

            StatusBarGrid.Visibility = tb.ShowStatusBar ? Visibility.Visible : Visibility.Collapsed;
            AdBlockStatusText.Visibility = tb.ShowStatusAdBlockCount ? Visibility.Visible : Visibility.Collapsed;

            // Hide AI Assistant completely unless explicitly enabled
            RailAiBtn.Visibility = s.EnableAiAssistant ? Visibility.Visible : Visibility.Collapsed;
            if (!s.EnableAiAssistant && _activeDrawer == SidebarSection.AiAssistant)
            {
                SetDrawer(SidebarSection.None);
            }

            RebuildToolbarsFromConfig();
            ApplyCornerRadiusAndDensityToShell(s);
            UpdateSearchEnginePill();
        }

        private void ApplyCornerRadiusAndDensityToShell(BrowserSettings s)
        {
            int r = Math.Clamp(s.CornerRadius, 0, 20);
            int btnR = r == 0 ? 0 : Math.Min(15, Math.Max(4, r));
            int tabR = r == 0 ? 0 : Math.Min(12, Math.Max(4, (int)Math.Round(r * 0.75)));
            int omniR = r == 0 ? 0 : Math.Min(18, Math.Max(4, r + 4));

            var btnCorner = new CornerRadius(btnR);
            var cardCorner = new CornerRadius(r);

            OmniboxBorder.CornerRadius = new CornerRadius(omniR);
            SearchEnginePillBtn.CornerRadius = new CornerRadius(r == 0 ? 0 : Math.Min(12, Math.Max(4, r)));
            SiteInfoBtn.CornerRadius = btnCorner;
            BookmarkStarBtn.CornerRadius = btnCorner;
            OmniboxZoomBtn.CornerRadius = new CornerRadius(r == 0 ? 0 : Math.Min(11, r));

            BackBtn.CornerRadius = btnCorner;
            ForwardBtn.CornerRadius = btnCorner;
            ReloadBtn.CornerRadius = btnCorner;
            HomeBtn.CornerRadius = btnCorner;
            ExtensionsToolbarBtn.CornerRadius = btnCorner;
            DownloadsToolbarBtn.CornerRadius = btnCorner;
            BrowserMenuBtn.CornerRadius = btnCorner;

            TabSearchBtn.CornerRadius = new CornerRadius(tabR);
            WorkspaceBtn.CornerRadius = new CornerRadius(tabR);
            NewTabTopBtn.CornerRadius = new CornerRadius(tabR);
            NewTabLeftBtn.CornerRadius = new CornerRadius(tabR);

            RailBookmarksBtn.CornerRadius = new CornerRadius(tabR);
            RailHistoryBtn.CornerRadius = new CornerRadius(tabR);
            RailDownloadsBtn.CornerRadius = new CornerRadius(tabR);
            RailNotesBtn.CornerRadius = new CornerRadius(tabR);
            RailExtensionsBtn.CornerRadius = new CornerRadius(tabR);
            RailSettingsBtn.CornerRadius = new CornerRadius(tabR);

            FindBar.CornerRadius = cardCorner;
            QuickCommandsOverlay.CornerRadius = cardCorner;
            ExtensionPopupOverlay.CornerRadius = cardCorner;
            OmniboxPopupBorder.CornerRadius = cardCorner;
            WebStoreInstallBanner.CornerRadius = new CornerRadius(omniR);

            // Vivaldi-style rounded page viewport container
            if (s.ApplyCornerRadiusToViewport && r > 0)
            {
                ContentFrameBorder.CornerRadius = new CornerRadius(Math.Min(16, r));
                ContentFrameBorder.Margin = new Thickness(4, 2, 4, 4);
                ContentFrameBorder.BorderThickness = new Thickness(1);
                ContentFrameBorder.BorderBrush = (Brush)Application.Current.Resources["AuraOutlineVariantBrush"];
            }
            else
            {
                ContentFrameBorder.CornerRadius = new CornerRadius(0);
                ContentFrameBorder.Margin = new Thickness(0);
                ContentFrameBorder.BorderThickness = new Thickness(0);
            }

            // UI Density scaling
            double toolbarHeight = s.UiDensity switch
            {
                UiDensityOption.Compact => 36,
                UiDensityOption.Relaxed => 46,
                _ => 42
            };
            TitleBarGrid.Height = toolbarHeight;
            AddressToolbarGrid.Height = toolbarHeight;
            BookmarksBar.Height = s.UiDensity == UiDensityOption.Compact ? 24 : (s.UiDensity == UiDensityOption.Relaxed ? 32 : 28);
            StatusBarGrid.Height = s.UiDensity == UiDensityOption.Compact ? 24 : 28;
            OmniboxBorder.Height = s.UiDensity == UiDensityOption.Compact ? 28 : 32;

            UpdatePaneHighlightBorders();
        }

        private void RebuildToolbarsFromConfig()
        {
            var tb = App.State.Settings.Toolbar;
            var res = Application.Current.Resources;
            var fg = (Brush)res["AuraOnSurfaceBrush"];
            var borderMute = (Brush)res["AuraOutlineVariantBrush"];

            // Clear all containers directly (no intermediate reparenting to parking)
            var knownAddressControls = new FrameworkElement[]
            {
                BackBtn, ForwardBtn, ReloadBtn, HomeBtn, PinnedExtensionsPanel, ExtensionsToolbarBtn, DownloadsToolbarBtn, BrowserMenuBtn
            };
            foreach (var c in knownAddressControls)
            {
                AddressControlsParking.Children.Remove(c);
                AddressLeftCluster.Children.Remove(c);
                AddressRightCluster.Children.Remove(c);
                DetachFromParent(c);
            }
            foreach (var extra in new FrameworkElement?[] { _dynTabSearchBtn, _dynSplitBtn, _dynScreenshotBtn, _dynSettingsBtn })
            {
                if (extra != null)
                {
                    AddressLeftCluster.Children.Remove(extra);
                    AddressRightCluster.Children.Remove(extra);
                    DetachFromParent(extra);
                }
            }

            AddressLeftCluster.Children.Clear();
            AddressRightCluster.Children.Clear();

            var order = tb.AddressBarOrder ?? ToolbarCustomization.DefaultAddressBarOrder();
            bool passedOmnibox = false;
            var addedTokens = new HashSet<string>();

            foreach (var token in order)
            {
                if (token == "Omnibox")
                {
                    passedOmnibox = true;
                    continue;
                }

                if (token != "Separator" && token != "FlexibleSpace" && !addedTokens.Add(token))
                {
                    continue;
                }

                var target = passedOmnibox ? AddressRightCluster : AddressLeftCluster;

                FrameworkElement? item = token switch
                {
                    "Back" when tb.ShowBackForward => BackBtn,
                    "Forward" when tb.ShowBackForward => ForwardBtn,
                    "Reload" => ReloadBtn,
                    "Home" when tb.ShowHomeButton => HomeBtn,
                    "PinnedExtensions" => PinnedExtensionsPanel,
                    "Extensions" => ExtensionsToolbarBtn,
                    "Downloads" when tb.ShowDownloadsButton => DownloadsToolbarBtn,
                    "Menu" => BrowserMenuBtn,
                    "Separator" => new Border { Width = 1, Height = 18, Margin = new Thickness(4, 0, 4, 0), Background = borderMute, VerticalAlignment = VerticalAlignment.Center },
                    "FlexibleSpace" => new Border { Width = 18, Height = 1, Background = new SolidColorBrush(Colors.Transparent) },
                    "SplitMode" => EnsureExtraBtn(ref _dynSplitBtn, "\uE8A9", App.State.Loc.T("Split"), () => CycleSplitMode(), fg),
                    "Screenshot" => EnsureExtraBtn(ref _dynScreenshotBtn, "\uE722", App.State.Loc.T("Screenshot"), () => ScreenshotBtn_Click(this, new RoutedEventArgs()), fg),
                    "Settings" => EnsureExtraBtn(ref _dynSettingsBtn, "\uE713", App.State.Loc.T("Settings"), () => OpenNewTab("aura://settings"), fg),
                    "TabSearch" => EnsureExtraBtn(ref _dynTabSearchBtn, "\uE721", App.State.Loc.T("TabSearchPlaceholder"), () => ToggleQuickCommands(), fg),
                    _ => null
                };

                if (item != null)
                {
                    target.Children.Add(item);
                }
            }

            // Status bar items
            foreach (var c in new FrameworkElement[] { TilingSwitcherPanel, ScreenshotStatusBtn, StatusZoomPanel })
            {
                StatusControlsParking.Children.Remove(c);
                StatusRightCluster.Children.Remove(c);
                DetachFromParent(c);
            }
            StatusRightCluster.Children.Clear();

            var statusOrder = tb.StatusBarOrder ?? ToolbarCustomization.DefaultStatusBarOrder();
            var addedStatus = new HashSet<string>();
            foreach (var token in statusOrder)
            {
                if (token != "Separator" && !addedStatus.Add(token)) continue;
                FrameworkElement? item = token switch
                {
                    "SplitMode" when tb.ShowPageTiling => TilingSwitcherPanel,
                    "Screenshot" when tb.ShowScreenshotButton => ScreenshotStatusBtn,
                    "Zoom" when tb.ShowZoomControls => StatusZoomPanel,
                    "Separator" => new Border { Width = 1, Height = 14, Margin = new Thickness(4, 0, 4, 0), Background = borderMute, VerticalAlignment = VerticalAlignment.Center },
                    _ => null
                };
                if (item != null)
                {
                    StatusRightCluster.Children.Add(item);
                }
            }

            // Sidebar rail order & item visibility
            var railMap = new Dictionary<string, (Button Btn, bool Visible)>
            {
                ["Bookmarks"] = (RailBookmarksBtn, tb.ShowSidebarBookmarks),
                ["History"] = (RailHistoryBtn, tb.ShowSidebarHistory),
                ["Downloads"] = (RailDownloadsBtn, tb.ShowSidebarDownloads),
                ["Notes"] = (RailNotesBtn, tb.ShowSidebarNotes),
            };
            foreach (var kv in railMap)
            {
                SidebarRailTopPanel.Children.Remove(kv.Value.Btn);
                DetachFromParent(kv.Value.Btn);
            }
            SidebarRailTopPanel.Children.Remove(RailAiBtn);
            DetachFromParent(RailAiBtn);
            SidebarRailTopPanel.Children.Clear();

            var railOrder = tb.SidebarRailOrder ?? ToolbarCustomization.DefaultSidebarRailOrder();
            foreach (var token in railOrder)
            {
                if (railMap.TryGetValue(token, out var entry) && entry.Visible && !SidebarRailTopPanel.Children.Contains(entry.Btn))
                {
                    SidebarRailTopPanel.Children.Add(entry.Btn);
                }
            }
            if (App.State.Settings.EnableAiAssistant)
            {
                SidebarRailTopPanel.Children.Add(RailAiBtn);
            }
        }

        private Button EnsureExtraBtn(ref Button? field, string glyph, string tooltip, Action onClick, Brush fg)
        {
            if (field == null)
            {
                field = new Button
                {
                    Content = new FontIcon { Glyph = glyph, FontSize = 13 },
                    Width = 30,
                    Height = 30,
                    Padding = new Thickness(0),
                    Background = new SolidColorBrush(Colors.Transparent),
                    BorderThickness = new Thickness(0)
                };
                field.Click += (_, _) => onClick();
            }
            field.Foreground = fg;
            int r = App.State.Settings.CornerRadius;
            field.CornerRadius = new CornerRadius(r == 0 ? 0 : Math.Min(15, Math.Max(4, r)));
            SetBtnTooltip(field, tooltip);
            return field;
        }

        private void AttachPanelContextMenus()
        {
            MenuFlyout BuildPanelFlyout(string panelId)
            {
                var loc = App.State.Loc;
                var menu = new MenuFlyout();

                void AddToggle(string text, Func<bool> getVal, Action<bool> setVal)
                {
                    var item = new ToggleMenuFlyoutItem { Text = text, IsChecked = getVal() };
                    item.Click += (_, _) =>
                    {
                        setVal(!getVal());
                        App.State.SaveSettings();
                    };
                    menu.Items.Add(item);
                }

                menu.Opening += (_, _) =>
                {
                    menu.Items.Clear();
                    var tb = App.State.Settings.Toolbar;

                    AddToggle(loc.T("ShowTabBar"), () => tb.ShowTabBar, v => tb.ShowTabBar = v);
                    AddToggle(loc.T("ShowAddressBar"), () => tb.ShowAddressBar, v => tb.ShowAddressBar = v);
                    AddToggle(loc.T("ShowBookmarksBar"), () => tb.ShowBookmarksBar, v => tb.ShowBookmarksBar = v);
                    AddToggle(loc.T("ShowSidebarRail"), () => tb.ShowSidebarRail, v => tb.ShowSidebarRail = v);
                    AddToggle(loc.T("ShowStatusBar"), () => tb.ShowStatusBar, v => tb.ShowStatusBar = v);

                    var posSub = new MenuFlyoutSubItem { Text = loc.T("TabBarPosition") };
                    foreach (var pos in new[] { TabBarPositionOption.Top, TabBarPositionOption.Left, TabBarPositionOption.Bottom })
                    {
                        var pi = new ToggleMenuFlyoutItem
                        {
                            Text = loc.T(pos.ToString()),
                            IsChecked = App.State.Settings.TabBarPosition == pos
                        };
                        pi.Click += (_, _) =>
                        {
                            App.State.Settings.TabBarPosition = pos;
                            App.State.SaveSettings();
                        };
                        posSub.Items.Add(pi);
                    }
                    menu.Items.Add(new MenuFlyoutSeparator());
                    menu.Items.Add(posSub);

                    var editItem = new MenuFlyoutItem
                    {
                        Text = loc.T("EditToolbar"),
                        Icon = new FontIcon { Glyph = "\uE70F" }
                    };
                    editItem.Click += (_, _) => OpenNewTab($"aura://settings#toolbar:{panelId}");
                    menu.Items.Add(new MenuFlyoutSeparator());
                    menu.Items.Add(editItem);
                };

                return menu;
            }

            TitleBarGrid.ContextFlyout = BuildPanelFlyout("tabbar");
            AddressToolbarGrid.ContextFlyout = BuildPanelFlyout("address");
            BookmarksBar.ContextFlyout = BuildPanelFlyout("bookmarks");
            SidebarRail.ContextFlyout = BuildPanelFlyout("sidebar");
            StatusBarGrid.ContextFlyout = BuildPanelFlyout("status");
        }

        private void ApplyLocalizedTexts()
        {
            var loc = App.State.Loc;
            AddressBar.PlaceholderText = loc.T("SearchPlaceholder");
            TabSearchInput.PlaceholderText = loc.T("TabSearchPlaceholder");
            WorkspacesFlyoutTitle.Text = loc.T("Workspaces");
            NewWorkspaceNameBox.PlaceholderText = loc.T("WorkspaceName");
            AddWorkspaceBtn.Content = loc.T("Create");
            NewTabLeftBtnText.Text = loc.T("NewTab");

            PermCameraLabel.Text = loc.T("Camera");
            PermMicLabel.Text = loc.T("Microphone");
            PermLocLabel.Text = loc.T("Location");
            PermNotifLabel.Text = loc.T("Notifications");
            PermCookiesLabel.Text = loc.T("Cookies");
            PopoverZoomLabel.Text = loc.T("PageZoom");
            ClearSiteDataBtn.Content = loc.T("ClearSiteData");

            DrawerClearHistoryBtn.Content = loc.T("ClearHistory");
            BookmarksFilterBox.PlaceholderText = loc.T("FilterPlaceholder");
            HistoryFilterBox.PlaceholderText = loc.T("FilterPlaceholder");
            DrawerOpenDownloadsFolderBtn.Content = loc.T("OpenFolder");
            DrawerClearDownloadsBtn.Content = loc.T("ClearDownloads");
            DownloadsFlyoutTitle.Text = loc.T("RecentDownloads");
            FlyoutOpenDownloadsFolderBtn.Content = loc.T("OpenFolder");
            FlyoutClearDownloadsBtn.Content = loc.T("ClearDownloads");
            DownloadsFlyoutEmptyText.Text = loc.T("NoDownloadsYet");

            NoteTitleBox.PlaceholderText = loc.T("TitleLabel");
            NoteContentBox.PlaceholderText = loc.T("NotePlaceholder");
            SaveNoteBtn.Content = loc.T("NewNote");

            AiHintText.Text = loc.T("AiHint");
            AiQuickSummarizeBtn.Content = loc.T("AiSummarizePage");
            AiPromptBox.PlaceholderText = loc.T("AiInputPlaceholder");
            AiSendBtn.Content = loc.T("AiSend");

            FindInputBox.PlaceholderText = loc.T("FindInPage");
            QuickCommandInput.PlaceholderText = loc.T("QuickCommandsPlaceholder");

            LayoutSingleBtn.Content = loc.T("Single");
            LayoutSplitBtn.Content = loc.T("Split");
            LayoutGridBtn.Content = loc.T("Grid2x2");
            ScreenshotBtnText.Text = loc.T("Screenshot");
            WebStoreInstallNowBtn.Content = loc.T("InstallBtn");

            if (string.IsNullOrEmpty(StatusText.Text))
            {
                StatusText.Text = loc.T("Ready");
            }

            SetBtnTooltip(TabSearchBtn, loc.T("TabSearchPlaceholder"));
            SetBtnTooltip(WorkspaceBtn, loc.T("Workspaces"));
            SetBtnTooltip(NewTabTopBtn, loc.T("NewTab"));
            SetBtnTooltip(BackBtn, loc.T("Back"));
            SetBtnTooltip(ForwardBtn, loc.T("Forward"));
            SetBtnTooltip(ReloadBtn, loc.T("Reload"));
            SetBtnTooltip(HomeBtn, loc.T("Home"));
            SetBtnTooltip(SiteInfoBtn, loc.T("ConnectionSecure"));
            SetBtnTooltip(BookmarkStarBtn, loc.T("BookmarkPage"));
            SetBtnTooltip(ExtensionsToolbarBtn, loc.T("Extensions"));
            SetBtnTooltip(DownloadsToolbarBtn, loc.T("Downloads"));
            SetBtnTooltip(BrowserMenuBtn, loc.T("AppName"));
            SetBtnTooltip(RailBookmarksBtn, loc.T("Bookmarks"));
            SetBtnTooltip(RailHistoryBtn, loc.T("History"));
            SetBtnTooltip(RailDownloadsBtn, loc.T("Downloads"));
            SetBtnTooltip(RailNotesBtn, loc.T("Notes"));
            SetBtnTooltip(RailExtensionsBtn, loc.T("Extensions"));
            SetBtnTooltip(RailSettingsBtn, loc.T("Settings"));

            BuildMainMenuFlyout();
            UpdateAdBlockStatusText();
            UpdateDrawerTitle();
        }

        private static void SetBtnTooltip(DependencyObject obj, string text)
        {
            ToolTipService.SetToolTip(obj, text);
            AutomationProperties.SetName(obj, text);
        }

        private void RenderAllChrome()
        {
            RenderWorkspaceButton();
            RenderTabs();
            RenderBookmarksBarAndDrawer();
            RenderHistoryDrawer();
            RenderDownloadsDrawer();
            RenderNotesDrawer();
            RenderPinnedExtensions();
            UpdateToolbarForActiveTab();
            UpdateLayoutModeButtons();
        }

        private void UpdateAdBlockStatusText()
        {
            AdBlockStatusText.Text = string.Format(App.State.Loc.T("BlockedCountFormat"), App.State.AdBlocker.TotalBlockedCount);
        }

        private async void MainWindow_Closed(object sender, WindowEventArgs args)
        {
            _isWindowClosing = true;
            _hibernateTimer?.Stop();
            App.State.SaveSession();

            if (App.State.Settings.ClearCookiesAndCacheOnExit)
            {
                foreach (var wv in _tabWebViews.Values.ToList())
                {
                    try
                    {
                        if (wv.CoreWebView2 != null)
                        {
                            await wv.CoreWebView2.Profile.ClearBrowsingDataAsync();
                        }
                    }
                    catch
                    {
                    }
                }
            }

            foreach (var wv in _tabWebViews.Values.ToList())
            {
                DetachFromParent(wv);
                try { wv.Close(); } catch { }
            }
            _tabWebViews.Clear();
            try { _backgroundProfileController?.Close(); } catch { }
            _backgroundProfileController = null;
        }

        private void RootGrid_KeyDown(object sender, KeyRoutedEventArgs e)
        {
            var ctrl = Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control)
                .HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);
            var shift = Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Shift)
                .HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);

            if (ctrl && shift && e.Key == VirtualKey.P)
            {
                e.Handled = true;
                ToggleQuickCommands();
            }
            else if (ctrl && shift && e.Key == VirtualKey.T)
            {
                e.Handled = true;
                ReopenClosedTab();
            }
            else if (ctrl && e.Key == VirtualKey.T)
            {
                e.Handled = true;
                OpenNewTab("aura://speeddial");
            }
            else if (ctrl && e.Key == VirtualKey.W)
            {
                e.Handled = true;
                var active = GetActiveTab();
                if (active != null) CloseTab(active.Id);
            }
            else if (ctrl && e.Key == VirtualKey.L)
            {
                e.Handled = true;
                AddressBar.Focus(FocusState.Programmatic);
                AddressBar.SelectAll();
            }
            else if (ctrl && e.Key == VirtualKey.F)
            {
                e.Handled = true;
                OpenFindBar();
            }
            else if (ctrl && e.Key == VirtualKey.F9)
            {
                e.Handled = true;
                CycleSplitMode();
            }
            else if (e.Key == VirtualKey.F5)
            {
                e.Handled = true;
                ReloadActiveTab();
            }
            else if (e.Key == VirtualKey.F12)
            {
                e.Handled = true;
                OpenDevToolsForActiveTab();
            }
            else if (e.Key == VirtualKey.Escape)
            {
                FindBar.Visibility = Visibility.Collapsed;
                QuickCommandsOverlay.Visibility = Visibility.Collapsed;
                OmniboxPopup.IsOpen = false;
                ExtensionPopupOverlay.Visibility = Visibility.Collapsed;
                ShowDragDropOverlay(false);
            }
        }

        private void ContentArea_PointerPressed(object sender, PointerRoutedEventArgs e)
        {
            if (!App.State.Settings.EnableMouseGestures) return;
            var props = e.GetCurrentPoint(ContentFrameBorder).Properties;
            if (props.IsRightButtonPressed)
            {
                _isTrackingRightGesture = true;
                _gestureStartPoint = e.GetCurrentPoint(ContentFrameBorder).Position;
            }
        }

        private void ContentArea_PointerReleased(object sender, PointerRoutedEventArgs e)
        {
            if (!_isTrackingRightGesture || !App.State.Settings.EnableMouseGestures) return;
            _isTrackingRightGesture = false;

            var end = e.GetCurrentPoint(ContentFrameBorder).Position;
            var dx = end.X - _gestureStartPoint.X;
            var dy = end.Y - _gestureStartPoint.Y;
            if (Math.Abs(dx) < 60 && Math.Abs(dy) < 60) return;

            if (Math.Abs(dx) > Math.Abs(dy))
            {
                if (dx < 0) BackBtn_Click(this, new RoutedEventArgs());
                else ForwardBtn_Click(this, new RoutedEventArgs());
            }
            else
            {
                if (dy < 0) OpenNewTab("aura://speeddial");
                else ReloadActiveTab();
            }
        }
    }
}
