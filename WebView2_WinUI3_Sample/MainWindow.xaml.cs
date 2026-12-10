using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using Microsoft.UI;
using Microsoft.UI.Input;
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
        private int _remoteDebugPort;
        private bool _bookmarksAutoHovered;
        private bool _sidebarAutoHovered;
        private bool _statusAutoHovered;

        // Extra dynamic toolbar buttons created for customizable toolbars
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
            Activated += (_, _) => UpdateTitleBarPassthroughRegions();
            TitleBarGrid.Loaded += (_, _) => UpdateTitleBarPassthroughRegions();
            TitleBarGrid.SizeChanged += (_, _) => UpdateTitleBarPassthroughRegions();
            TopTabsContainerGrid.SizeChanged += (_, _) => UpdateTitleBarPassthroughRegions();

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

        private static int FindFreeLoopbackPort()
        {
            using var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            return ((IPEndPoint)listener.LocalEndpoint).Port;
        }

        private async Task<CoreWebView2Profile?> EnsureBackgroundProfileAsync()
        {
            if (_isWindowClosing) return null;
            if (_webViewEnv == null)
            {
                if (_remoteDebugPort == 0)
                {
                    _remoteDebugPort = FindFreeLoopbackPort();
                }
                var browserArgs = $"--remote-debugging-port={_remoteDebugPort} --enable-smooth-scrolling";
                var options = new CoreWebView2EnvironmentOptions
                {
                    AreBrowserExtensionsEnabled = true,
                    AdditionalBrowserArguments = browserArgs
                };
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

            // Workspace button, Search engine icon, Quick panel toggles
            WorkspaceBtn.Visibility = s.EnableWorkspacesInTabStrip ? Visibility.Visible : Visibility.Collapsed;
            SearchEnginePillBtn.Visibility = s.ShowSearchEnginePickerInOmnibox ? Visibility.Visible : Visibility.Collapsed;
            QuickPanelTogglesPanel.Visibility = s.ShowPanelToggleButtons ? Visibility.Visible : Visibility.Collapsed;

            // Bookmarks bar, Sidebar rail, Status bar (with Auto-Hide support)
            UpdateAutoHidePanelsVisibility();

            // Hide AI Assistant & Notes unless explicitly enabled
            RailAiBtn.Visibility = s.EnableAiAssistant ? Visibility.Visible : Visibility.Collapsed;
            if (!s.EnableAiAssistant && _activeDrawer == SidebarSection.AiAssistant)
            {
                SetDrawer(SidebarSection.None);
            }
            RailNotesBtn.Visibility = s.EnableNotes && tb.ShowSidebarNotes ? Visibility.Visible : Visibility.Collapsed;
            if (!s.EnableNotes && _activeDrawer == SidebarSection.Notes)
            {
                SetDrawer(SidebarSection.None);
            }

            if (s.DevToolsDockRight && App.State.Settings.DevToolsPaneWidth >= 260)
            {
                DevToolsDockPanel.Width = Math.Clamp(s.DevToolsPaneWidth, 260, 900);
            }

            RebuildToolbarsFromConfig();
            ApplyCornerRadiusAndDensityToShell(s);
            UpdateSearchEnginePill();
        }

        private void UpdateAutoHidePanelsVisibility()
        {
            var s = App.State.Settings;
            var tb = s.Toolbar;

            bool showBm = tb.ShowBookmarksBar && (!s.AutoHideBookmarksBar || _bookmarksAutoHovered);
            BookmarksBar.Visibility = showBm ? Visibility.Visible : Visibility.Collapsed;
            BookmarksHotzone.Visibility = tb.ShowBookmarksBar && s.AutoHideBookmarksBar && !showBm ? Visibility.Visible : Visibility.Collapsed;

            bool showSb = tb.ShowSidebarRail && (!s.AutoHideSidebarRail || _sidebarAutoHovered || _activeDrawer != SidebarSection.None);
            SidebarRail.Visibility = showSb ? Visibility.Visible : Visibility.Collapsed;
            SidebarHotzone.Visibility = tb.ShowSidebarRail && s.AutoHideSidebarRail && !showSb ? Visibility.Visible : Visibility.Collapsed;
            if (!tb.ShowSidebarRail && _activeDrawer != SidebarSection.None)
            {
                SetDrawer(SidebarSection.None);
            }

            bool showSt = tb.ShowStatusBar && (!s.AutoHideStatusBar || _statusAutoHovered);
            StatusBarGrid.Visibility = showSt ? Visibility.Visible : Visibility.Collapsed;
            StatusHotzone.Visibility = tb.ShowStatusBar && s.AutoHideStatusBar && !showSt ? Visibility.Visible : Visibility.Collapsed;
            AdBlockStatusText.Visibility = tb.ShowStatusAdBlockCount ? Visibility.Visible : Visibility.Collapsed;

            var res = Application.Current.Resources;
            var activeFg = (Brush)res["AuraPrimaryBrush"];
            var mutedFg = (Brush)res["AuraOnSurfaceVariantBrush"];
            QuickToggleSidebarBtn.Foreground = tb.ShowSidebarRail ? activeFg : mutedFg;
            QuickToggleBookmarksBtn.Foreground = tb.ShowBookmarksBar ? activeFg : mutedFg;
            QuickToggleStatusBtn.Foreground = tb.ShowStatusBar ? activeFg : mutedFg;
        }

        private void QuickToggleSidebarBtn_Click(object sender, RoutedEventArgs e)
        {
            App.State.Settings.Toolbar.ShowSidebarRail = !App.State.Settings.Toolbar.ShowSidebarRail;
            App.State.SaveSettings();
        }

        private void QuickToggleBookmarksBtn_Click(object sender, RoutedEventArgs e)
        {
            App.State.Settings.Toolbar.ShowBookmarksBar = !App.State.Settings.Toolbar.ShowBookmarksBar;
            App.State.SaveSettings();
        }

        private void QuickToggleStatusBtn_Click(object sender, RoutedEventArgs e)
        {
            App.State.Settings.Toolbar.ShowStatusBar = !App.State.Settings.Toolbar.ShowStatusBar;
            App.State.SaveSettings();
        }

        private void BookmarksHotzone_PointerEntered(object sender, PointerRoutedEventArgs e)
        {
            _bookmarksAutoHovered = true;
            UpdateAutoHidePanelsVisibility();
        }

        private void BookmarksRegion_PointerExited(object sender, PointerRoutedEventArgs e)
        {
            if (App.State.Settings.AutoHideBookmarksBar)
            {
                _bookmarksAutoHovered = false;
                UpdateAutoHidePanelsVisibility();
            }
        }

        private void SidebarHotzone_PointerEntered(object sender, PointerRoutedEventArgs e)
        {
            _sidebarAutoHovered = true;
            UpdateAutoHidePanelsVisibility();
        }

        private void SidebarRegion_PointerExited(object sender, PointerRoutedEventArgs e)
        {
            if (App.State.Settings.AutoHideSidebarRail && _activeDrawer == SidebarSection.None)
            {
                _sidebarAutoHovered = false;
                UpdateAutoHidePanelsVisibility();
            }
        }

        private void StatusHotzone_PointerEntered(object sender, PointerRoutedEventArgs e)
        {
            _statusAutoHovered = true;
            UpdateAutoHidePanelsVisibility();
        }

        private void StatusRegion_PointerExited(object sender, PointerRoutedEventArgs e)
        {
            if (App.State.Settings.AutoHideStatusBar)
            {
                _statusAutoHovered = false;
                UpdateAutoHidePanelsVisibility();
            }
        }

        private void ApplyCornerRadiusAndDensityToShell(BrowserSettings s)
        {
            int btnR = s.RoundButtons ? Math.Clamp(s.ButtonsCornerRadius, 0, 18) : 0;
            int tabR = s.RoundTabs ? Math.Clamp(s.TabsCornerRadius, 0, 18) : 0;
            int omniR = s.RoundOmnibox ? Math.Clamp(s.OmniboxCornerRadius, 0, 22) : 0;
            int cardR = s.RoundPopupsAndCards ? Math.Clamp(s.CardsCornerRadius, 0, 24) : 0;
            int vpR = s.ApplyCornerRadiusToViewport ? Math.Clamp(s.ViewportCornerRadius, 0, 24) : 0;

            var btnCorner = new CornerRadius(btnR);
            var cardCorner = new CornerRadius(cardR);

            OmniboxBorder.CornerRadius = new CornerRadius(omniR);
            SearchEnginePillBtn.CornerRadius = new CornerRadius(omniR > 0 ? Math.Max(4, omniR - 4) : 0);
            SiteInfoBtn.CornerRadius = btnCorner;
            BookmarkStarBtn.CornerRadius = btnCorner;
            OmniboxZoomBtn.CornerRadius = new CornerRadius(omniR > 0 ? Math.Min(11, omniR) : 0);

            BackBtn.CornerRadius = btnCorner;
            ForwardBtn.CornerRadius = btnCorner;
            ReloadBtn.CornerRadius = btnCorner;
            HomeBtn.CornerRadius = btnCorner;
            ExtensionsToolbarBtn.CornerRadius = btnCorner;
            DownloadsToolbarBtn.CornerRadius = btnCorner;
            BrowserMenuBtn.CornerRadius = btnCorner;
            QuickToggleSidebarBtn.CornerRadius = btnCorner;
            QuickToggleBookmarksBtn.CornerRadius = btnCorner;
            QuickToggleStatusBtn.CornerRadius = btnCorner;

            TabSearchBtn.CornerRadius = new CornerRadius(tabR);
            WorkspaceBtn.CornerRadius = new CornerRadius(tabR);
            NewTabTopBtn.CornerRadius = new CornerRadius(tabR);
            NewTabLeftBtn.CornerRadius = new CornerRadius(tabR);

            RailBookmarksBtn.CornerRadius = btnCorner;
            RailHistoryBtn.CornerRadius = btnCorner;
            RailDownloadsBtn.CornerRadius = btnCorner;
            RailNotesBtn.CornerRadius = btnCorner;
            RailExtensionsBtn.CornerRadius = btnCorner;
            RailSettingsBtn.CornerRadius = btnCorner;

            FindBar.CornerRadius = cardCorner;
            QuickCommandsOverlay.CornerRadius = cardCorner;
            ExtensionPopupOverlay.CornerRadius = cardCorner;
            OmniboxPopupBorder.CornerRadius = cardCorner;
            WebStoreInstallBanner.CornerRadius = new CornerRadius(cardR > 0 ? Math.Min(20, cardR + 4) : 0);

            // Granular 4-corner viewport radius
            if (vpR > 0 && (s.ViewportRoundTopLeft || s.ViewportRoundTopRight || s.ViewportRoundBottomRight || s.ViewportRoundBottomLeft))
            {
                ContentFrameBorder.CornerRadius = new CornerRadius(
                    s.ViewportRoundTopLeft ? vpR : 0,
                    s.ViewportRoundTopRight ? vpR : 0,
                    s.ViewportRoundBottomRight ? vpR : 0,
                    s.ViewportRoundBottomLeft ? vpR : 0);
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
            UpdateTitleBarPassthroughRegions();
        }

        private void UpdateTitleBarPassthroughRegions()
        {
            try
            {
                if (TitleBarGrid.XamlRoot == null || TitleBarGrid.ActualWidth <= 0) return;
                double scale = TitleBarGrid.XamlRoot.RasterizationScale;
                var nonClient = InputNonClientPointerSource.GetForWindowId(AppWindow.Id);

                var rects = new List<RectInt32>();
                void AddElementRect(FrameworkElement el)
                {
                    if (el.Visibility != Visibility.Visible || el.ActualWidth <= 0 || el.ActualHeight <= 0) return;
                    var pt = el.TransformToVisual(null).TransformPoint(new Point(0, 0));
                    rects.Add(new RectInt32(
                        (int)Math.Floor(pt.X * scale),
                        (int)Math.Floor(pt.Y * scale),
                        (int)Math.Ceiling(el.ActualWidth * scale),
                        (int)Math.Ceiling(el.ActualHeight * scale)));
                }

                AddElementRect(TabSearchBtn);
                AddElementRect(WorkspaceBtn);
                AddElementRect(TopTabsContainerGrid);

                nonClient.SetRegionRects(NonClientRegionKind.Passthrough, rects.ToArray());
            }
            catch
            {
            }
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
                ["Notes"] = (RailNotesBtn, App.State.Settings.EnableNotes && tb.ShowSidebarNotes),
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
                    Style = (Style)Application.Current.Resources["AuraIconBtnStyle"],
                    Width = 30,
                    Height = 30
                };
                field.Click += (_, _) => onClick();
            }
            field.Foreground = fg;
            var s = App.State.Settings;
            field.CornerRadius = new CornerRadius(s.RoundButtons ? Math.Clamp(s.ButtonsCornerRadius, 0, 18) : 0);
            SetBtnTooltip(field, tooltip);
            return field;
        }

        private void AttachPanelContextMenus()
        {
            void AddToggle(MenuFlyout menu, string text, Func<bool> getVal, Action<bool> setVal)
            {
                var item = new ToggleMenuFlyoutItem { Text = text, IsChecked = getVal() };
                item.Click += (_, _) =>
                {
                    setVal(!getVal());
                    App.State.SaveSettings();
                };
                menu.Items.Add(item);
            }

            void AddAction(MenuFlyout menu, string text, string glyph, Action onClick)
            {
                var item = new MenuFlyoutItem { Text = text, Icon = new FontIcon { Glyph = glyph } };
                item.Click += (_, _) => onClick();
                menu.Items.Add(item);
            }

            // 1. Tab Bar Context Menu (ONLY tab bar options!)
            MenuFlyout BuildTabBarMenu()
            {
                var menu = new MenuFlyout();
                menu.Opening += (_, _) =>
                {
                    menu.Items.Clear();
                    var loc = App.State.Loc;
                    var s = App.State.Settings;

                    AddAction(menu, loc.T("NewTab"), "\uE710", () => OpenNewTab("aura://speeddial"));
                    if (_closedTabsHistory.Count > 0)
                    {
                        AddAction(menu, loc.T("ReopenClosedTab"), "\uE7A7", ReopenClosedTab);
                    }
                    menu.Items.Add(new MenuFlyoutSeparator());

                    var posSub = new MenuFlyoutSubItem { Text = loc.T("TabBarPosition"), Icon = new FontIcon { Glyph = "\uE8A9" } };
                    foreach (var pos in new[] { TabBarPositionOption.Top, TabBarPositionOption.Left, TabBarPositionOption.Bottom })
                    {
                        var pi = new ToggleMenuFlyoutItem { Text = loc.T(pos.ToString()), IsChecked = s.TabBarPosition == pos };
                        pi.Click += (_, _) => { s.TabBarPosition = pos; App.State.SaveSettings(); };
                        posSub.Items.Add(pi);
                    }
                    menu.Items.Add(posSub);

                    AddToggle(menu, loc.T("CompactTabs"), () => s.CompactTabs, v => s.CompactTabs = v);
                    AddToggle(menu, loc.T("EnableWorkspaces"), () => s.EnableWorkspacesInTabStrip, v => s.EnableWorkspacesInTabStrip = v);
                    menu.Items.Add(new MenuFlyoutSeparator());
                    AddAction(menu, loc.T("TabSettingsMenu"), "\uE713", () => OpenNewTab("aura://settings#tabs"));
                };
                return menu;
            }

            // 2. Address Bar Context Menu (ONLY address bar options!)
            var addressMenu = new MenuFlyout();
            addressMenu.Opening += (_, _) =>
            {
                addressMenu.Items.Clear();
                var loc = App.State.Loc;
                var s = App.State.Settings;
                var tb = s.Toolbar;

                AddToggle(addressMenu, loc.T("ShowBackForwardMenu"), () => tb.ShowBackForward, v => tb.ShowBackForward = v);
                AddToggle(addressMenu, loc.T("ShowHomeMenu"), () => tb.ShowHomeButton, v => tb.ShowHomeButton = v);
                AddToggle(addressMenu, loc.T("ShowDownloadsMenu"), () => tb.ShowDownloadsButton, v => tb.ShowDownloadsButton = v);
                AddToggle(addressMenu, loc.T("SearchPickerOmnibox"), () => s.ShowSearchEnginePickerInOmnibox, v => s.ShowSearchEnginePickerInOmnibox = v);
                AddToggle(addressMenu, loc.T("TransparentOmnibox"), () => s.TransparentOmnibox, v => s.TransparentOmnibox = v);
                AddToggle(addressMenu, loc.T("ShowBookmarksBar"), () => tb.ShowBookmarksBar, v => tb.ShowBookmarksBar = v);
                addressMenu.Items.Add(new MenuFlyoutSeparator());
                AddAction(addressMenu, loc.T("CustomizeThisPanel"), "\uE70F", () => OpenNewTab("aura://settings#toolbar:address"));
            };

            // 3. Bookmarks Bar Context Menu (ONLY bookmarks bar options!)
            var bookmarksMenu = new MenuFlyout();
            bookmarksMenu.Opening += (_, _) =>
            {
                bookmarksMenu.Items.Clear();
                var loc = App.State.Loc;
                var s = App.State.Settings;

                AddAction(bookmarksMenu, loc.T("BookmarkCurrentPage"), "\uE734", () =>
                {
                    var tab = GetActiveTab();
                    if (tab != null) App.State.ToggleBookmark(tab.Title, tab.Url);
                });
                AddToggle(bookmarksMenu, loc.T("BookmarksIconsOnly"), () => s.BookmarksBarIconsOnly, v => s.BookmarksBarIconsOnly = v);
                AddAction(bookmarksMenu, loc.T("ShowBookmarksSidePanel"), "\uE728", () => SetDrawer(SidebarSection.Bookmarks));
                bookmarksMenu.Items.Add(new MenuFlyoutSeparator());
                AddAction(bookmarksMenu, loc.T("HideThisPanel"), "\uED1A", () => { s.Toolbar.ShowBookmarksBar = false; App.State.SaveSettings(); });
            };

            // 4. Sidebar Rail Context Menu (ONLY sidebar options!)
            var sidebarMenu = new MenuFlyout();
            sidebarMenu.Opening += (_, _) =>
            {
                sidebarMenu.Items.Clear();
                var loc = App.State.Loc;
                var s = App.State.Settings;
                var tb = s.Toolbar;

                AddToggle(sidebarMenu, loc.T("ToggleBookmarksItem"), () => tb.ShowSidebarBookmarks, v => tb.ShowSidebarBookmarks = v);
                AddToggle(sidebarMenu, loc.T("ToggleHistoryItem"), () => tb.ShowSidebarHistory, v => tb.ShowSidebarHistory = v);
                AddToggle(sidebarMenu, loc.T("ToggleDownloadsItem"), () => tb.ShowSidebarDownloads, v => tb.ShowSidebarDownloads = v);
                if (s.EnableNotes)
                {
                    AddToggle(sidebarMenu, loc.T("ToggleNotesItem"), () => tb.ShowSidebarNotes, v => tb.ShowSidebarNotes = v);
                }
                AddToggle(sidebarMenu, loc.T("IconTileOpacity"), () => s.IconTileOpacityPercent > 0, v => s.IconTileOpacityPercent = v ? 35 : 0);
                sidebarMenu.Items.Add(new MenuFlyoutSeparator());
                AddAction(sidebarMenu, loc.T("CustomizeThisPanel"), "\uE70F", () => OpenNewTab("aura://settings#toolbar:sidebar"));
                AddAction(sidebarMenu, loc.T("HideThisPanel"), "\uED1A", () => { tb.ShowSidebarRail = false; App.State.SaveSettings(); });
            };

            // 5. Status Bar Context Menu (ONLY status bar options!)
            var statusMenu = new MenuFlyout();
            statusMenu.Opening += (_, _) =>
            {
                statusMenu.Items.Clear();
                var loc = App.State.Loc;
                var tb = App.State.Settings.Toolbar;

                AddToggle(statusMenu, loc.T("ShowPageTiling"), () => tb.ShowPageTiling, v => tb.ShowPageTiling = v);
                AddToggle(statusMenu, loc.T("ShowScreenshotBtn"), () => tb.ShowScreenshotButton, v => tb.ShowScreenshotButton = v);
                AddToggle(statusMenu, loc.T("ShowZoomControls"), () => tb.ShowZoomControls, v => tb.ShowZoomControls = v);
                AddToggle(statusMenu, loc.T("StatusAdBlock"), () => tb.ShowStatusAdBlockCount, v => tb.ShowStatusAdBlockCount = v);
                statusMenu.Items.Add(new MenuFlyoutSeparator());
                AddAction(statusMenu, loc.T("CustomizeThisPanel"), "\uE70F", () => OpenNewTab("aura://settings#toolbar:status"));
                AddAction(statusMenu, loc.T("HideThisPanel"), "\uED1A", () => { tb.ShowStatusBar = false; App.State.SaveSettings(); });
            };

            TitleBarGrid.ContextFlyout = BuildTabBarMenu();
            LeftTabsRail.ContextFlyout = BuildTabBarMenu();
            BottomTabsBar.ContextFlyout = BuildTabBarMenu();
            AddressToolbarGrid.ContextFlyout = addressMenu;
            BookmarksBar.ContextFlyout = bookmarksMenu;
            SidebarRail.ContextFlyout = sidebarMenu;
            StatusBarGrid.ContextFlyout = statusMenu;
        }

        private void ApplyLocalizedTexts()
        {
            var loc = App.State.Loc;
            AddressBar.PlaceholderText = loc.T("SearchPlaceholder");
            TabSearchInput.PlaceholderText = loc.T("TabSearchPlaceholder");
            WorkspacesFlyoutTitle.Text = loc.T("Workspaces");
            ShowCreateWorkspaceBtnText.Text = loc.T("CreateWorkspaceBtn");
            WorkspaceEditorNameBox.PlaceholderText = loc.T("WorkspaceName");
            WorkspaceEditorSaveBtn.Content = loc.T("SaveWorkspace");
            WorkspaceEditorCancelBtn.Content = loc.T("CancelEdit");
            NewTabLeftBtnText.Text = loc.T("NewTab");
            DevToolsTitleText.Text = loc.T("DevToolsTitle");
            SetBtnTooltip(UndockDevToolsBtn, loc.T("UndockDevTools"));
            SetBtnTooltip(CloseDevToolsBtn, loc.T("CloseDevTools"));
            SetBtnTooltip(QuickToggleSidebarBtn, loc.T("ToggleSidebarRail"));
            SetBtnTooltip(QuickToggleBookmarksBtn, loc.T("ToggleBookmarksBar"));
            SetBtnTooltip(QuickToggleStatusBtn, loc.T("ToggleStatusBar"));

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
            try { DevToolsWebView.Close(); } catch { }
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
