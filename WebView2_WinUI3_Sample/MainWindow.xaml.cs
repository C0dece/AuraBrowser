using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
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
using WinRT.Interop;

namespace WebView2_WinUI3_Sample
{
    public sealed partial class MainWindow : Window
    {
        private CoreWebView2Environment? _webViewEnv;
        private CoreWebView2Controller? _backgroundProfileController;
        private readonly Dictionary<string, WebView2> _tabWebViews = new();
        private readonly Dictionary<string, SpeedDialView> _tabSpeedDials = new();
        private SettingsView? _settingsView;
        private ExtensionsView? _extensionsView;

        private readonly List<string> _paneTabIds = new() { string.Empty, string.Empty, string.Empty, string.Empty };
        private int _activePaneIndex;
        private SidebarSection _activeDrawer = SidebarSection.None;
        private bool _isUpdatingOmniboxText;
        private bool _isLoadingPermToggles;
        private Point _gestureStartPoint;
        private bool _isTrackingRightGesture;
        private DispatcherTimer? _hibernateTimer;
        private string? _detectedWebStoreId;

        public MainWindow()
        {
            this.InitializeComponent();
            Title = "Aura Browser";

            try
            {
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

            Closed += MainWindow_Closed;

            App.State.Extensions.ProfileInitializer = EnsureBackgroundProfileAsync;

            InitializeEnvironmentAndSession();
            ApplyThemeAndSettings();
            ApplyLocalizedTexts();
            StartHibernateTimer();
        }

        private async Task<CoreWebView2Profile?> EnsureBackgroundProfileAsync()
        {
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

        private void HibernateTab(Models.BrowserTabModel tab)
        {
            tab.IsHibernated = true;
            if (_tabWebViews.Remove(tab.Id, out var wv))
            {
                try { wv.Close(); } catch { }
            }
            RenderTabs();
        }

        private void OnSettingsChanged()
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                ApplyThemeAndSettings();
                RenderAllChrome();
            });
        }

        private void OnLanguageChanged()
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                ApplyLocalizedTexts();
                RenderAllChrome();
            });
        }

        private void ApplyThemeAndSettings()
        {
            var s = App.State.Settings;
            App.State.Theme.ApplyToWindow(this, s);

            // Tab bar placement (Top / Left / Bottom)
            TopTabsScroller.Visibility = s.TabBarPosition == TabBarPositionOption.Top ? Visibility.Visible : Visibility.Collapsed;
            NewTabTopBtn.Visibility = s.TabBarPosition == TabBarPositionOption.Top ? Visibility.Visible : Visibility.Collapsed;
            LeftTabsRail.Visibility = s.TabBarPosition == TabBarPositionOption.Left ? Visibility.Visible : Visibility.Collapsed;
            BottomTabsBar.Visibility = s.TabBarPosition == TabBarPositionOption.Bottom ? Visibility.Visible : Visibility.Collapsed;

            // Workspace button visibility
            WorkspaceBtn.Visibility = s.EnableWorkspacesInTabStrip ? Visibility.Visible : Visibility.Collapsed;

            // Search engine pill visibility
            SearchEnginePillBtn.Visibility = s.ShowSearchEnginePickerInOmnibox ? Visibility.Visible : Visibility.Collapsed;

            // Toolbar customization
            var tb = s.Toolbar;
            BackBtn.Visibility = tb.ShowBackForward ? Visibility.Visible : Visibility.Collapsed;
            ForwardBtn.Visibility = tb.ShowBackForward ? Visibility.Visible : Visibility.Collapsed;
            HomeBtn.Visibility = tb.ShowHomeButton ? Visibility.Visible : Visibility.Collapsed;
            DownloadsToolbarBtn.Visibility = tb.ShowDownloadsButton ? Visibility.Visible : Visibility.Collapsed;
            BookmarksBar.Visibility = tb.ShowBookmarksBar ? Visibility.Visible : Visibility.Collapsed;

            SidebarRail.Visibility = tb.ShowSidebarRail ? Visibility.Visible : Visibility.Collapsed;
            if (!tb.ShowSidebarRail && _activeDrawer != SidebarSection.None)
            {
                SetDrawer(SidebarSection.None);
            }

            StatusBarGrid.Visibility = tb.ShowStatusBar ? Visibility.Visible : Visibility.Collapsed;
            TilingSwitcherPanel.Visibility = tb.ShowPageTiling ? Visibility.Visible : Visibility.Collapsed;
            ScreenshotStatusBtn.Visibility = tb.ShowScreenshotButton ? Visibility.Visible : Visibility.Collapsed;
            StatusZoomPanel.Visibility = tb.ShowZoomControls ? Visibility.Visible : Visibility.Collapsed;

            UpdateSearchEnginePill();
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
            SetBtnTooltip(RailAiBtn, loc.T("AiAssistant"));
            SetBtnTooltip(RailExtensionsBtn, loc.T("Extensions"));
            SetBtnTooltip(RailSettingsBtn, loc.T("Settings"));

            BuildMainMenuFlyout();
            BuildSearchEngineMenu();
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
            _hibernateTimer?.Stop();
            App.State.SaveSession();

            if (App.State.Settings.ClearCookiesAndCacheOnExit)
            {
                foreach (var wv in _tabWebViews.Values)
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

            foreach (var wv in _tabWebViews.Values)
            {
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
            }
        }

        private void RootGrid_PointerPressed(object sender, PointerRoutedEventArgs e)
        {
            if (!App.State.Settings.EnableMouseGestures) return;
            var props = e.GetCurrentPoint(RootGrid).Properties;
            if (props.IsRightButtonPressed)
            {
                _isTrackingRightGesture = true;
                _gestureStartPoint = e.GetCurrentPoint(RootGrid).Position;
            }
        }

        private void RootGrid_PointerReleased(object sender, PointerRoutedEventArgs e)
        {
            if (!_isTrackingRightGesture || !App.State.Settings.EnableMouseGestures) return;
            _isTrackingRightGesture = false;

            var end = e.GetCurrentPoint(RootGrid).Position;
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
