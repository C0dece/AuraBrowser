using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.Web.WebView2.Core;
using WebView2_WinUI3_Sample.Models;
using WebView2_WinUI3_Sample.Services;
using WebView2_WinUI3_Sample.Views;
using Windows.Storage.Streams;
using Windows.System;
using Windows.UI;

namespace WebView2_WinUI3_Sample
{
    public sealed class OmniboxSuggestionVm
    {
        public string Title { get; init; } = string.Empty;
        public string Subtitle { get; init; } = string.Empty;
        public string Badge { get; init; } = string.Empty;
        public string IconGlyph { get; init; } = "\uE721";
        public string ActionType { get; init; } = "navigate"; // navigate, switch_tab, search
        public string TargetValue { get; init; } = string.Empty;
    }

    public sealed partial class MainWindow
    {
        private List<BrowserTabModel> GetWorkspaceTabs(string workspaceId) =>
            App.State.Session.Tabs.Where(t => t.WorkspaceId == workspaceId).ToList();

        private BrowserTabModel? GetActiveTab()
        {
            var id = _paneTabIds.ElementAtOrDefault(_activePaneIndex);
            if (!string.IsNullOrEmpty(id))
            {
                var found = App.State.Session.Tabs.FirstOrDefault(t => t.Id == id);
                if (found != null) return found;
            }
            return GetWorkspaceTabs(App.State.Session.ActiveWorkspaceId).FirstOrDefault();
        }

        private void EnsureWorkspaceHasTabs(string workspaceId)
        {
            if (GetWorkspaceTabs(workspaceId).Count == 0)
            {
                var tab = new BrowserTabModel
                {
                    Id = Guid.NewGuid().ToString("N"),
                    WorkspaceId = workspaceId,
                    Title = App.State.Loc.T("SpeedDial"),
                    Url = App.State.Settings.HomePageUrl
                };
                App.State.Session.Tabs.Add(tab);
                App.State.Session.ActiveTabPerWorkspace[workspaceId] = tab.Id;
                App.State.SaveSession();
            }
        }

        private void RestoreActiveWorkspacePanes()
        {
            var wsId = App.State.Session.ActiveWorkspaceId;
            EnsureWorkspaceHasTabs(wsId);
            var wsTabs = GetWorkspaceTabs(wsId);

            App.State.Session.ActiveTabPerWorkspace.TryGetValue(wsId, out var activeTabId);
            var primary = wsTabs.FirstOrDefault(t => t.Id == activeTabId) ?? wsTabs[0];

            _paneTabIds[0] = primary.Id;
            for (int i = 1; i < 4; i++)
            {
                _paneTabIds[i] = wsTabs.ElementAtOrDefault(i)?.Id ?? primary.Id;
            }
            _activePaneIndex = 0;

            RebuildTilingContent();
        }

        public void OpenNewTab(string url = "aura://speeddial", bool activate = true)
        {
            var wsId = App.State.Session.ActiveWorkspaceId;
            var tab = new BrowserTabModel
            {
                Id = Guid.NewGuid().ToString("N"),
                WorkspaceId = wsId,
                Title = url.StartsWith("aura://", StringComparison.OrdinalIgnoreCase) ? ResolveInternalTitle(url) : url,
                Url = url
            };

            if (App.State.Settings.OpenNewTabNextToActive)
            {
                var current = GetActiveTab();
                var idx = current != null ? App.State.Session.Tabs.IndexOf(current) : -1;
                if (idx >= 0) App.State.Session.Tabs.Insert(idx + 1, tab);
                else App.State.Session.Tabs.Add(tab);
            }
            else
            {
                App.State.Session.Tabs.Add(tab);
            }

            if (activate)
            {
                ActivateTab(tab.Id);
            }
            else
            {
                App.State.SaveSession();
                RenderTabs();
                RenderWorkspaceButton();
            }
        }

        private void ActivateTab(string tabId)
        {
            var tab = App.State.Session.Tabs.FirstOrDefault(t => t.Id == tabId);
            if (tab == null) return;

            if (tab.WorkspaceId != App.State.Session.ActiveWorkspaceId)
            {
                App.State.Session.ActiveWorkspaceId = tab.WorkspaceId;
            }

            tab.IsHibernated = false;
            tab.LastActiveUtc = DateTime.UtcNow;
            ExtensionPopupOverlay.Visibility = Visibility.Collapsed;

            _paneTabIds[_activePaneIndex] = tab.Id;
            App.State.Session.ActiveTabPerWorkspace[tab.WorkspaceId] = tab.Id;
            App.State.SaveSession();

            RenderWorkspaceButton();
            RenderTabs();
            RebuildTilingContent();
            UpdateToolbarForActiveTab();
        }

        private void CloseTab(string tabId)
        {
            var tab = App.State.Session.Tabs.FirstOrDefault(t => t.Id == tabId);
            if (tab == null) return;

            var wsId = tab.WorkspaceId;
            App.State.Session.Tabs.Remove(tab);

            if (_tabWebViews.Remove(tabId, out var wv))
            {
                try { wv.Close(); } catch { }
            }
            _tabSpeedDials.Remove(tabId);

            EnsureWorkspaceHasTabs(wsId);
            var wsTabs = GetWorkspaceTabs(wsId);
            for (int i = 0; i < 4; i++)
            {
                if (_paneTabIds[i] == tabId)
                {
                    _paneTabIds[i] = wsTabs[0].Id;
                }
            }

            if (wsId == App.State.Session.ActiveWorkspaceId)
            {
                App.State.Session.ActiveTabPerWorkspace[wsId] = _paneTabIds[_activePaneIndex];
            }

            App.State.SaveSession();
            RenderWorkspaceButton();
            RenderTabs();
            RebuildTilingContent();
            UpdateToolbarForActiveTab();
        }

        private void RenderTabs()
        {
            var wsTabs = GetWorkspaceTabs(App.State.Session.ActiveWorkspaceId);
            var activeId = _paneTabIds.ElementAtOrDefault(_activePaneIndex) ?? string.Empty;

            var targetPanel = App.State.Settings.TabBarPosition switch
            {
                TabBarPositionOption.Left => LeftTabsPanel,
                TabBarPositionOption.Bottom => BottomTabsPanel,
                _ => TopTabsPanel
            };

            TopTabsPanel.Children.Clear();
            LeftTabsPanel.Children.Clear();
            BottomTabsPanel.Children.Clear();

            var res = Application.Current.Resources;
            var activeBg = (Brush)res["AuraSurfaceHighestBrush"];
            var inactiveBg = (Brush)res["AuraTabInactiveBrush"];
            var activeBorder = (Brush)res["AuraPrimaryBrush"];
            var transparentBorder = new SolidColorBrush(Colors.Transparent);
            var fgBrush = (Brush)res["AuraOnSurfaceBrush"];
            var fgMuted = (Brush)res["AuraOnSurfaceVariantBrush"];

            bool vertical = App.State.Settings.TabBarPosition == TabBarPositionOption.Left;

            foreach (var tab in wsTabs)
            {
                bool isActive = tab.Id == activeId;

                var card = new Border
                {
                    Background = isActive ? activeBg : inactiveBg,
                    BorderBrush = isActive ? activeBorder : transparentBorder,
                    BorderThickness = new Thickness(isActive ? 1 : 0),
                    CornerRadius = new CornerRadius(8),
                    Height = 28,
                    Padding = new Thickness(10, 0, 6, 0),
                    MinWidth = vertical ? 186 : (tab.IsPinned ? 84 : 136),
                    MaxWidth = vertical ? 194 : 210,
                    Opacity = tab.IsHibernated ? 0.55 : 1.0
                };
                card.PointerPressed += (_, args) =>
                {
                    if (args.GetCurrentPoint(card).Properties.IsMiddleButtonPressed)
                    {
                        args.Handled = true;
                        CloseTab(tab.Id);
                    }
                };

                var grid = new Grid { ColumnSpacing = 6 };
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                FrameworkElement indicator;
                if (!tab.IsLoading && tab.FaviconSource is ImageSource favImg)
                {
                    indicator = new Image
                    {
                        Source = favImg,
                        Width = 14,
                        Height = 14,
                        VerticalAlignment = VerticalAlignment.Center
                    };
                }
                else
                {
                    indicator = new TextBlock
                    {
                        Text = tab.IsLoading ? "⟳" : (tab.IsMuted ? "🔇" : GetTabInitial(tab)),
                        FontSize = 11,
                        FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                        Foreground = isActive ? (Brush)res["AuraPrimaryBrush"] : fgMuted,
                        VerticalAlignment = VerticalAlignment.Center
                    };
                }
                Grid.SetColumn(indicator, 0);

                var titleBtn = new Button
                {
                    Content = new TextBlock
                    {
                        Text = string.IsNullOrWhiteSpace(tab.Title) ? tab.Url : tab.Title,
                        FontSize = 12,
                        Foreground = isActive ? fgBrush : fgMuted,
                        TextTrimming = TextTrimming.CharacterEllipsis
                    },
                    Tag = tab.Id,
                    Background = new SolidColorBrush(Colors.Transparent),
                    BorderThickness = new Thickness(0),
                    Padding = new Thickness(0),
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Center
                };
                titleBtn.Click += (s, _) =>
                {
                    if (s is Button b && b.Tag is string id) ActivateTab(id);
                };
                Grid.SetColumn(titleBtn, 1);

                var closeBtn = new Button
                {
                    Content = new FontIcon { Glyph = "\uE711", FontSize = 9 },
                    Tag = tab.Id,
                    Width = 18,
                    Height = 18,
                    Padding = new Thickness(0),
                    CornerRadius = new CornerRadius(9),
                    Background = new SolidColorBrush(Colors.Transparent),
                    BorderThickness = new Thickness(0),
                    Foreground = fgMuted,
                    VerticalAlignment = VerticalAlignment.Center
                };
                closeBtn.Click += (s, _) =>
                {
                    if (s is Button b && b.Tag is string id) CloseTab(id);
                };
                Grid.SetColumn(closeBtn, 2);

                grid.Children.Add(indicator);
                grid.Children.Add(titleBtn);
                grid.Children.Add(closeBtn);
                card.Child = grid;

                card.ContextFlyout = BuildTabContextMenu(tab);
                targetPanel.Children.Add(card);
            }
        }

        private MenuFlyout BuildTabContextMenu(BrowserTabModel tab)
        {
            var loc = App.State.Loc;
            var menu = new MenuFlyout();

            var pinItem = new MenuFlyoutItem { Text = tab.IsPinned ? loc.T("UnpinTab") : loc.T("PinTab") };
            pinItem.Click += (_, _) => { tab.IsPinned = !tab.IsPinned; App.State.SaveSession(); RenderTabs(); };

            var muteItem = new MenuFlyoutItem { Text = tab.IsMuted ? loc.T("UnmuteTab") : loc.T("MuteTab") };
            muteItem.Click += (_, _) =>
            {
                tab.IsMuted = !tab.IsMuted;
                if (_tabWebViews.TryGetValue(tab.Id, out var wv) && wv.CoreWebView2 != null)
                {
                    wv.CoreWebView2.IsMuted = tab.IsMuted;
                }
                App.State.SaveSession();
                RenderTabs();
            };

            var dupItem = new MenuFlyoutItem { Text = loc.T("DuplicateTab") };
            dupItem.Click += (_, _) => OpenNewTab(tab.Url);

            var speedDialItem = new MenuFlyoutItem { Text = loc.T("AddToSpeedDial") };
            speedDialItem.Click += (_, _) => App.State.AddSpeedDialTile(tab.WorkspaceId, tab.Title, tab.Url, "#1A73E8");

            var sleepItem = new MenuFlyoutItem { Text = loc.T("HibernateTab") };
            sleepItem.Click += (_, _) => HibernateTab(tab);

            var closeOthersItem = new MenuFlyoutItem { Text = loc.T("CloseOtherTabs") };
            closeOthersItem.Click += (_, _) =>
            {
                var others = GetWorkspaceTabs(tab.WorkspaceId).Where(t => t.Id != tab.Id && !t.IsPinned).Select(t => t.Id).ToList();
                foreach (var oid in others) CloseTab(oid);
            };

            var closeItem = new MenuFlyoutItem { Text = loc.T("Close") };
            closeItem.Click += (_, _) => CloseTab(tab.Id);

            menu.Items.Add(pinItem);
            menu.Items.Add(muteItem);
            menu.Items.Add(dupItem);
            menu.Items.Add(speedDialItem);
            menu.Items.Add(sleepItem);
            menu.Items.Add(new MenuFlyoutSeparator());
            menu.Items.Add(closeOthersItem);
            menu.Items.Add(closeItem);
            return menu;
        }

        private static string GetTabInitial(BrowserTabModel tab)
        {
            if (tab.Url.StartsWith("aura://", StringComparison.OrdinalIgnoreCase)) return "A";
            if (Uri.TryCreate(tab.Url, UriKind.Absolute, out var u) && !string.IsNullOrEmpty(u.Host))
            {
                return u.Host.Replace("www.", "", StringComparison.OrdinalIgnoreCase)[..1].ToUpperInvariant();
            }
            return "W";
        }

        private void RebuildTilingContent()
        {
            ContentTilingGrid.Children.Clear();
            ContentTilingGrid.RowDefinitions.Clear();
            ContentTilingGrid.ColumnDefinitions.Clear();

            var mode = App.State.Session.SplitMode;
            int paneCount = mode switch
            {
                LayoutSplitMode.Split => 2,
                LayoutSplitMode.Grid2x2 => 4,
                _ => 1
            };

            if (mode == LayoutSplitMode.Single)
            {
                ContentTilingGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
                ContentTilingGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            }
            else if (mode == LayoutSplitMode.Split)
            {
                ContentTilingGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
                ContentTilingGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                ContentTilingGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            }
            else
            {
                ContentTilingGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
                ContentTilingGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
                ContentTilingGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                ContentTilingGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            }

            var res = Application.Current.Resources;
            var primaryBrush = (Brush)res["AuraPrimaryBrush"];
            var borderMuted = (Brush)res["AuraOutlineVariantBrush"];

            for (int i = 0; i < paneCount; i++)
            {
                int paneIdx = i;
                var tabId = _paneTabIds[paneIdx];
                var tab = App.State.Session.Tabs.FirstOrDefault(t => t.Id == tabId) ?? GetWorkspaceTabs(App.State.Session.ActiveWorkspaceId).First();
                _paneTabIds[paneIdx] = tab.Id;

                var paneBorder = new Border
                {
                    BorderThickness = new Thickness(paneCount > 1 ? (paneIdx == _activePaneIndex ? 2 : 1) : 0),
                    BorderBrush = paneIdx == _activePaneIndex ? primaryBrush : borderMuted,
                    Margin = new Thickness(paneCount > 1 ? 2 : 0),
                    CornerRadius = new CornerRadius(paneCount > 1 ? 8 : 0)
                };
                paneBorder.PointerPressed += (_, _) =>
                {
                    if (_activePaneIndex != paneIdx)
                    {
                        _activePaneIndex = paneIdx;
                        UpdateToolbarForActiveTab();
                        RenderTabs();
                        RebuildTilingContent();
                    }
                };

                paneBorder.Child = GetOrCreateTabContent(tab, paneIdx);

                if (mode == LayoutSplitMode.Split)
                {
                    Grid.SetColumn(paneBorder, i);
                }
                else if (mode == LayoutSplitMode.Grid2x2)
                {
                    Grid.SetRow(paneBorder, i / 2);
                    Grid.SetColumn(paneBorder, i % 2);
                }

                ContentTilingGrid.Children.Add(paneBorder);
            }
        }

        private UIElement GetOrCreateTabContent(BrowserTabModel tab, int paneIdx)
        {
            if (tab.Url.StartsWith("aura://speeddial", StringComparison.OrdinalIgnoreCase))
            {
                if (!_tabSpeedDials.TryGetValue(tab.Id, out var sd))
                {
                    sd = new SpeedDialView();
                    sd.NavigateRequested += url => NavigateActiveOrPane(tab, url);
                    _tabSpeedDials[tab.Id] = sd;
                }
                sd.Refresh();
                return DetachFromParent(sd);
            }

            if (tab.Url.StartsWith("aura://settings", StringComparison.OrdinalIgnoreCase))
            {
                _settingsView ??= CreateSettingsView();
                if (tab.Url.Contains("#toolbar", StringComparison.OrdinalIgnoreCase))
                {
                    _settingsView.SelectCategory(3);
                }
                else if (tab.Url.Contains("#updates", StringComparison.OrdinalIgnoreCase))
                {
                    _settingsView.SelectCategory(7);
                }
                _settingsView.Refresh();
                return DetachFromParent(_settingsView);
            }

            if (tab.Url.StartsWith("aura://extensions", StringComparison.OrdinalIgnoreCase))
            {
                _extensionsView ??= CreateExtensionsView();
                _extensionsView.Refresh();
                return DetachFromParent(_extensionsView);
            }

            if (!_tabWebViews.TryGetValue(tab.Id, out var wv))
            {
                wv = CreateWebViewForTab(tab);
                _tabWebViews[tab.Id] = wv;
            }
            return DetachFromParent(wv);
        }

        private static FrameworkElement DetachFromParent(FrameworkElement element)
        {
            if (element.Parent is Border b)
            {
                b.Child = null;
            }
            else if (element.Parent is Panel p)
            {
                p.Children.Remove(element);
            }
            return element;
        }

        private SettingsView CreateSettingsView()
        {
            var view = new SettingsView();
            view.OpenUrlRequested += url => OpenNewTab(url);
            view.ClearBrowsingDataRequested += async () =>
            {
                var profile = _backgroundProfileController?.CoreWebView2?.Profile;
                if (profile != null)
                {
                    await profile.ClearBrowsingDataAsync();
                }
            };
            return view;
        }

        private ExtensionsView CreateExtensionsView()
        {
            var view = new ExtensionsView
            {
                GetWindowHandle = () => WinRT.Interop.WindowNative.GetWindowHandle(this)
            };
            view.OpenUrlRequested += url => OpenNewTab(url);
            view.OpenExtensionPopupRequested += OpenExtensionPopup;
            return view;
        }

        private WebView2 CreateWebViewForTab(BrowserTabModel tab)
        {
            var wv = new WebView2();
            _ = InitializeWebViewInstanceAsync(wv, tab);
            return wv;
        }

        private async Task InitializeWebViewInstanceAsync(WebView2 wv, BrowserTabModel tab)
        {
            try
            {
                if (_webViewEnv != null)
                {
                    await wv.EnsureCoreWebView2Async(_webViewEnv);
                }
                else
                {
                    await wv.EnsureCoreWebView2Async();
                }

                var core = wv.CoreWebView2;
                if (core == null) return;

                await App.State.Extensions.AttachProfileAsync(core.Profile);

                core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
                core.WebResourceRequested += (_, args) =>
                {
                    if (App.State.AdBlocker.ShouldBlock(args.Request.Uri, App.State.Settings.AdBlocker))
                    {
                        if (_webViewEnv != null)
                        {
                            args.Response = _webViewEnv.CreateWebResourceResponse(null, 403, "Blocked by Aura", "");
                        }
                    }
                };

                core.NavigationStarting += (_, args) =>
                {
                    if (App.State.Settings.HttpsOnlyMode &&
                        args.Uri.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                        !args.Uri.StartsWith("http://localhost", StringComparison.OrdinalIgnoreCase) &&
                        !args.Uri.StartsWith("http://127.0.0.1", StringComparison.OrdinalIgnoreCase))
                    {
                        var upgraded = "https://" + args.Uri[7..];
                        args.Cancel = true;
                        DispatcherQueue.TryEnqueue(() => core.Navigate(upgraded));
                        return;
                    }

                    tab.IsLoading = true;
                    tab.Url = args.Uri;
                    tab.IsSecure = args.Uri.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
                    DispatcherQueue.TryEnqueue(() =>
                    {
                        RenderTabs();
                        UpdateToolbarForActiveTab();
                    });
                };

                core.NavigationCompleted += (_, _) =>
                {
                    tab.IsLoading = false;
                    tab.CanGoBack = core.CanGoBack;
                    tab.CanGoForward = core.CanGoForward;
                    tab.Title = string.IsNullOrWhiteSpace(core.DocumentTitle) ? core.Source : core.DocumentTitle;
                    tab.Url = core.Source;
                    tab.IsSecure = tab.Url.StartsWith("https://", StringComparison.OrdinalIgnoreCase);

                    ApplyWebViewZoom(core, tab.ZoomFactor);
                    App.State.RecordHistory(tab.Title, tab.Url);
                    App.State.SaveSession();

                    DispatcherQueue.TryEnqueue(() =>
                    {
                        RenderTabs();
                        UpdateToolbarForActiveTab();
                        CheckWebStoreUrl(tab.Url);
                    });
                };

                core.DocumentTitleChanged += (_, _) =>
                {
                    tab.Title = string.IsNullOrWhiteSpace(core.DocumentTitle) ? core.Source : core.DocumentTitle;
                    DispatcherQueue.TryEnqueue(RenderTabs);
                };

                core.SourceChanged += (_, _) =>
                {
                    tab.Url = core.Source;
                    tab.IsSecure = tab.Url.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
                    DispatcherQueue.TryEnqueue(() =>
                    {
                        UpdateToolbarForActiveTab();
                        CheckWebStoreUrl(tab.Url);
                    });
                };

                core.StatusBarTextChanged += (_, _) =>
                {
                    DispatcherQueue.TryEnqueue(() =>
                    {
                        var st = core.StatusBarText;
                        StatusText.Text = string.IsNullOrWhiteSpace(st) ? App.State.Loc.T("Ready") : st;
                    });
                };

                core.WindowCloseRequested += (_, _) =>
                {
                    DispatcherQueue.TryEnqueue(() => CloseTab(tab.Id));
                };

                core.FaviconChanged += async (_, _) =>
                {
                    try
                    {
                        using var stream = await core.GetFaviconAsync(CoreWebView2FaviconImageFormat.Png);
                        if (stream != null && stream.Size > 0)
                        {
                            var bmp = new BitmapImage();
                            await bmp.SetSourceAsync(stream);
                            tab.FaviconSource = bmp;
                            DispatcherQueue.TryEnqueue(RenderTabs);
                        }
                    }
                    catch
                    {
                    }
                };

                core.IsMuted = tab.IsMuted;

                core.NewWindowRequested += (_, args) =>
                {
                    args.Handled = true;
                    var uri = args.Uri;
                    DispatcherQueue.TryEnqueue(() => OpenNewTab(uri));
                };

                core.PermissionRequested += (_, args) =>
                {
                    var host = Uri.TryCreate(args.Uri, UriKind.Absolute, out var u) ? u.Host : string.Empty;
                    var rule = App.State.GetPermissionRule(host);
                    args.State = args.PermissionKind switch
                    {
                        CoreWebView2PermissionKind.Camera => rule.AllowCamera ? CoreWebView2PermissionState.Allow : CoreWebView2PermissionState.Deny,
                        CoreWebView2PermissionKind.Microphone => rule.AllowMicrophone ? CoreWebView2PermissionState.Allow : CoreWebView2PermissionState.Deny,
                        CoreWebView2PermissionKind.Geolocation => rule.AllowLocation ? CoreWebView2PermissionState.Allow : CoreWebView2PermissionState.Deny,
                        CoreWebView2PermissionKind.Notifications => rule.AllowNotifications ? CoreWebView2PermissionState.Allow : CoreWebView2PermissionState.Deny,
                        _ => CoreWebView2PermissionState.Default
                    };
                };

                core.DownloadStarting += (_, args) =>
                {
                    var dl = args.DownloadOperation;
                    var item = new DownloadItemModel
                    {
                        FileName = Path.GetFileName(args.ResultFilePath),
                        FilePath = args.ResultFilePath,
                        SourceUrl = dl.Uri,
                        TotalBytes = (long)dl.TotalBytesToReceive,
                        ReceivedBytes = dl.BytesReceived,
                        State = "InProgress"
                    };

                    DispatcherQueue.TryEnqueue(() => App.State.UpsertDownload(item));

                    dl.BytesReceivedChanged += (_, _) =>
                    {
                        item.ReceivedBytes = dl.BytesReceived;
                        item.TotalBytes = (long)dl.TotalBytesToReceive;
                        DispatcherQueue.TryEnqueue(() => App.State.UpsertDownload(item));
                    };

                    dl.StateChanged += (_, _) =>
                    {
                        item.State = dl.State.ToString();
                        item.ReceivedBytes = dl.BytesReceived;
                        DispatcherQueue.TryEnqueue(() => App.State.UpsertDownload(item));
                    };
                };

                if (Uri.TryCreate(tab.Url, UriKind.Absolute, out var initialUri))
                {
                    core.Navigate(initialUri.AbsoluteUri);
                }
            }
            catch (Exception ex)
            {
                DispatcherQueue.TryEnqueue(() => StatusText.Text = $"WebView2 error: {ex.Message}");
            }
        }

        private void NavigateActiveOrPane(BrowserTabModel tab, string rawInput, bool recordBackHistory = true)
        {
            ExtensionPopupOverlay.Visibility = Visibility.Collapsed;
            var resolved = ResolveUserInputToUrl(rawInput);
            if (recordBackHistory && !string.IsNullOrWhiteSpace(tab.Url) && !string.Equals(tab.Url, resolved, StringComparison.OrdinalIgnoreCase))
            {
                tab.InternalBackStack.Push(tab.Url);
                tab.InternalForwardStack.Clear();
            }
            tab.Url = resolved;

            if (resolved.StartsWith("aura://", StringComparison.OrdinalIgnoreCase))
            {
                tab.Title = ResolveInternalTitle(resolved);
                tab.IsLoading = false;
                tab.IsSecure = true;
                tab.FaviconSource = null;
                App.State.SaveSession();
                RenderTabs();
                RebuildTilingContent();
                UpdateToolbarForActiveTab();
                WebStoreInstallBanner.Visibility = Visibility.Collapsed;
                return;
            }

            if (_tabWebViews.TryGetValue(tab.Id, out var wv) && wv.CoreWebView2 != null)
            {
                wv.CoreWebView2.Navigate(resolved);
            }
            else
            {
                RebuildTilingContent();
            }

            UpdateToolbarForActiveTab();
            CheckWebStoreUrl(resolved);
        }

        private static string ResolveInternalTitle(string auraUrl)
        {
            if (auraUrl.StartsWith("aura://settings", StringComparison.OrdinalIgnoreCase)) return App.State.Loc.T("Settings");
            if (auraUrl.StartsWith("aura://extensions", StringComparison.OrdinalIgnoreCase)) return App.State.Loc.T("Extensions");
            return App.State.Loc.T("SpeedDial");
        }

        private static string ResolveUserInputToUrl(string input)
        {
            var trimmed = input.Trim();
            if (trimmed.StartsWith("aura://", StringComparison.OrdinalIgnoreCase))
            {
                return trimmed.ToLowerInvariant();
            }

            if (Uri.TryCreate(trimmed, UriKind.Absolute, out var abs) &&
                (abs.Scheme == Uri.UriSchemeHttp || abs.Scheme == Uri.UriSchemeHttps || abs.Scheme == Uri.UriSchemeFile))
            {
                return abs.AbsoluteUri;
            }

            if (!trimmed.Contains(' ') && trimmed.Contains('.'))
            {
                var scheme = App.State.Settings.HttpsOnlyMode ? "https://" : "http://";
                if (Uri.TryCreate(scheme + trimmed, UriKind.Absolute, out var guessed))
                {
                    return guessed.AbsoluteUri;
                }
            }

            var engine = App.State.GetDefaultSearchEngine();
            return string.Format(engine.SearchUrlTemplate, Uri.EscapeDataString(trimmed));
        }

        private void UpdateToolbarForActiveTab()
        {
            var tab = GetActiveTab();
            if (tab == null) return;

            _isUpdatingOmniboxText = true;
            try
            {
                if (AddressBar.FocusState == FocusState.Unfocused)
                {
                    AddressBar.Text = tab.Url;
                }
            }
            finally
            {
                _isUpdatingOmniboxText = false;
            }

            bool isInternal = tab.Url.StartsWith("aura://", StringComparison.OrdinalIgnoreCase);
            bool hasWebBack = !isInternal && _tabWebViews.TryGetValue(tab.Id, out var wvBack) && wvBack.CanGoBack;
            bool hasWebForward = !isInternal && _tabWebViews.TryGetValue(tab.Id, out var wvFwd) && wvFwd.CanGoForward;

            BackBtn.IsEnabled = hasWebBack || tab.InternalBackStack.Count > 0;
            ForwardBtn.IsEnabled = hasWebForward || tab.InternalForwardStack.Count > 0;
            ReloadIcon.Glyph = tab.IsLoading ? "\uE711" : "\uE72C";
            PageLoadProgressBar.Visibility = tab.IsLoading ? Visibility.Visible : Visibility.Collapsed;

            SiteInfoIcon.Glyph = isInternal ? "\uE946" : (tab.IsSecure ? "\uE72E" : "\uE785");

            bool bookmarked = App.State.IsBookmarked(tab.Url);
            BookmarkStarIcon.Glyph = bookmarked ? "\uE735" : "\uE734";
            BookmarkStarIcon.Foreground = (Brush)Application.Current.Resources[bookmarked ? "AuraPrimaryBrush" : "AuraOnSurfaceVariantBrush"];

            int zoomPct = (int)Math.Round(tab.ZoomFactor * 100);
            StatusZoomText.Text = $"{zoomPct}%";
            OmniboxZoomBtn.Content = $"{zoomPct}%";
            OmniboxZoomBtn.Visibility = zoomPct != 100 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void CheckWebStoreUrl(string url)
        {
            if (url.Contains("chromewebstore.google.com", StringComparison.OrdinalIgnoreCase) ||
                url.Contains("chrome.google.com/webstore", StringComparison.OrdinalIgnoreCase) ||
                url.Contains("microsoftedge.microsoft.com/addons", StringComparison.OrdinalIgnoreCase))
            {
                var id = ExtensionService.ExtractChromeStoreId(url);
                if (!string.IsNullOrEmpty(id))
                {
                    _detectedWebStoreId = id;
                    WebStoreBannerText.Text = $"Chrome Web Store ({id[..8]}...)";
                    WebStoreInstallBanner.Visibility = Visibility.Visible;
                    return;
                }
            }
            _detectedWebStoreId = null;
            WebStoreInstallBanner.Visibility = Visibility.Collapsed;
        }

        private async void WebStoreInstallNowBtn_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(_detectedWebStoreId)) return;
            WebStoreInstallNowBtn.IsEnabled = false;
            try
            {
                var meta = await App.State.Extensions.InstallFromChromeWebStoreAsync(_detectedWebStoreId);
                StatusText.Text = App.State.Loc.T("ExtInstallSuccess") + meta.Name;
                WebStoreInstallBanner.Visibility = Visibility.Collapsed;
            }
            catch (Exception ex)
            {
                StatusText.Text = App.State.Loc.T("ExtInstallFailed") + ex.Message;
            }
            finally
            {
                WebStoreInstallNowBtn.IsEnabled = true;
            }
        }

        private void BackBtn_Click(object sender, RoutedEventArgs e)
        {
            var tab = GetActiveTab();
            if (tab == null) return;

            bool isInternal = tab.Url.StartsWith("aura://", StringComparison.OrdinalIgnoreCase);
            if (!isInternal && _tabWebViews.TryGetValue(tab.Id, out var wv) && wv.CanGoBack)
            {
                wv.GoBack();
                return;
            }

            if (tab.InternalBackStack.Count > 0)
            {
                tab.InternalForwardStack.Push(tab.Url);
                var prev = tab.InternalBackStack.Pop();
                NavigateActiveOrPane(tab, prev, recordBackHistory: false);
            }
        }

        private void ForwardBtn_Click(object sender, RoutedEventArgs e)
        {
            var tab = GetActiveTab();
            if (tab == null) return;

            bool isInternal = tab.Url.StartsWith("aura://", StringComparison.OrdinalIgnoreCase);
            if (!isInternal && _tabWebViews.TryGetValue(tab.Id, out var wv) && wv.CanGoForward)
            {
                wv.GoForward();
                return;
            }

            if (tab.InternalForwardStack.Count > 0)
            {
                tab.InternalBackStack.Push(tab.Url);
                var next = tab.InternalForwardStack.Pop();
                NavigateActiveOrPane(tab, next, recordBackHistory: false);
            }
        }

        private void ReloadBtn_Click(object sender, RoutedEventArgs e) => ReloadActiveTab();

        private void ReloadActiveTab()
        {
            var tab = GetActiveTab();
            if (tab == null) return;
            if (tab.Url.StartsWith("aura://", StringComparison.OrdinalIgnoreCase))
            {
                RebuildTilingContent();
                return;
            }
            if (_tabWebViews.TryGetValue(tab.Id, out var wv) && wv.CoreWebView2 != null)
            {
                if (tab.IsLoading) wv.CoreWebView2.Stop();
                else wv.Reload();
            }
        }

        private void HomeBtn_Click(object sender, RoutedEventArgs e)
        {
            var tab = GetActiveTab();
            if (tab != null) NavigateActiveOrPane(tab, App.State.Settings.HomePageUrl);
        }

        private void NewTabBtn_Click(object sender, RoutedEventArgs e) => OpenNewTab("aura://speeddial");

        private void AddressBar_GotFocus(object sender, RoutedEventArgs e)
        {
            DispatcherQueue.TryEnqueue(() => AddressBar.SelectAll());
        }

        private void AddressBar_LostFocus(object sender, RoutedEventArgs e)
        {
            DispatcherQueue.TryEnqueue(async () =>
            {
                await Task.Delay(220);
                if (AddressBar.FocusState == FocusState.Unfocused)
                {
                    OmniboxPopup.IsOpen = false;
                }
            });
        }

        private void AddressBar_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (!OmniboxPopup.IsOpen || OmniboxSuggestionsList.Items.Count == 0) return;

            if (e.Key == VirtualKey.Down)
            {
                e.Handled = true;
                int next = OmniboxSuggestionsList.SelectedIndex + 1;
                if (next >= OmniboxSuggestionsList.Items.Count) next = 0;
                OmniboxSuggestionsList.SelectedIndex = next;
            }
            else if (e.Key == VirtualKey.Up)
            {
                e.Handled = true;
                int prev = OmniboxSuggestionsList.SelectedIndex - 1;
                if (prev < 0) prev = OmniboxSuggestionsList.Items.Count - 1;
                OmniboxSuggestionsList.SelectedIndex = prev;
            }
        }

        private void AddressBar_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_isUpdatingOmniboxText || AddressBar.FocusState == FocusState.Unfocused) return;
            if (!App.State.Settings.SuggestHistoryBookmarksTabs)
            {
                OmniboxPopup.IsOpen = false;
                return;
            }

            var q = AddressBar.Text.Trim();
            if (string.IsNullOrEmpty(q))
            {
                OmniboxPopup.IsOpen = false;
                return;
            }

            var suggestions = new List<OmniboxSuggestionVm>();
            var engine = App.State.GetDefaultSearchEngine();
            var loc = App.State.Loc;

            suggestions.Add(new OmniboxSuggestionVm
            {
                Title = q,
                Subtitle = $"{loc.T("SearchWith")} {engine.Name}",
                Badge = engine.Name,
                IconGlyph = "\uE721",
                ActionType = "navigate",
                TargetValue = q
            });

            foreach (var tab in App.State.Session.Tabs
                .Where(t => t.Title.Contains(q, StringComparison.OrdinalIgnoreCase) || t.Url.Contains(q, StringComparison.OrdinalIgnoreCase))
                .Take(3))
            {
                suggestions.Add(new OmniboxSuggestionVm
                {
                    Title = tab.Title,
                    Subtitle = tab.Url,
                    Badge = loc.T("SwitchToTab"),
                    IconGlyph = "\uE7C4",
                    ActionType = "switch_tab",
                    TargetValue = tab.Id
                });
            }

            foreach (var bm in App.State.Bookmarks
                .Where(b => b.Title.Contains(q, StringComparison.OrdinalIgnoreCase) || b.Url.Contains(q, StringComparison.OrdinalIgnoreCase))
                .Take(3))
            {
                suggestions.Add(new OmniboxSuggestionVm
                {
                    Title = bm.Title,
                    Subtitle = bm.Url,
                    Badge = loc.T("BookmarkBadge"),
                    IconGlyph = "\uE728",
                    ActionType = "navigate",
                    TargetValue = bm.Url
                });
            }

            foreach (var h in App.State.History
                .Where(x => x.Title.Contains(q, StringComparison.OrdinalIgnoreCase) || x.Url.Contains(q, StringComparison.OrdinalIgnoreCase))
                .Take(3))
            {
                if (suggestions.Any(s => s.TargetValue == h.Url)) continue;
                suggestions.Add(new OmniboxSuggestionVm
                {
                    Title = h.Title,
                    Subtitle = h.Url,
                    Badge = loc.T("HistoryBadge"),
                    IconGlyph = "\uE81C",
                    ActionType = "navigate",
                    TargetValue = h.Url
                });
            }

            OmniboxSuggestionsList.ItemsSource = suggestions;
            OmniboxSuggestionsList.SelectedIndex = -1;
            OmniboxPopupBorder.Width = Math.Max(360, AddressBar.ActualWidth + 64);
            OmniboxPopup.VerticalOffset = 34;
            OmniboxPopup.IsOpen = suggestions.Count > 0;
        }

        private void AddressBar_KeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == VirtualKey.Enter && !string.IsNullOrWhiteSpace(AddressBar.Text))
            {
                e.Handled = true;
                var selected = OmniboxPopup.IsOpen ? OmniboxSuggestionsList.SelectedItem as OmniboxSuggestionVm : null;
                OmniboxPopup.IsOpen = false;
                if (selected != null)
                {
                    ExecuteOmniboxSuggestion(selected);
                    return;
                }

                var tab = GetActiveTab();
                if (tab != null)
                {
                    NavigateActiveOrPane(tab, AddressBar.Text);
                    _isUpdatingOmniboxText = true;
                    AddressBar.Text = tab.Url;
                    _isUpdatingOmniboxText = false;
                    ContentTilingGrid.Focus(FocusState.Programmatic);
                }
            }
            else if (e.Key == VirtualKey.Escape)
            {
                OmniboxPopup.IsOpen = false;
            }
        }

        private void OmniboxSuggestionsList_ItemClick(object sender, ItemClickEventArgs e)
        {
            if (e.ClickedItem is not OmniboxSuggestionVm item) return;
            OmniboxPopup.IsOpen = false;
            ExecuteOmniboxSuggestion(item);
        }

        private void ExecuteOmniboxSuggestion(OmniboxSuggestionVm item)
        {
            if (item.ActionType == "switch_tab")
            {
                ActivateTab(item.TargetValue);
            }
            else
            {
                var tab = GetActiveTab();
                if (tab != null)
                {
                    NavigateActiveOrPane(tab, item.TargetValue);
                    _isUpdatingOmniboxText = true;
                    AddressBar.Text = tab.Url;
                    _isUpdatingOmniboxText = false;
                    ContentTilingGrid.Focus(FocusState.Programmatic);
                }
            }
        }

        private void LayoutModeBtn_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && Enum.TryParse<LayoutSplitMode>(btn.Tag?.ToString(), out var mode))
            {
                App.State.Session.SplitMode = mode;
                App.State.SaveSession();
                UpdateLayoutModeButtons();
                RebuildTilingContent();
            }
        }

        private void CycleSplitMode()
        {
            App.State.Session.SplitMode = App.State.Session.SplitMode switch
            {
                LayoutSplitMode.Single => LayoutSplitMode.Split,
                LayoutSplitMode.Split => LayoutSplitMode.Grid2x2,
                _ => LayoutSplitMode.Single
            };
            App.State.SaveSession();
            UpdateLayoutModeButtons();
            RebuildTilingContent();
        }

        private void UpdateLayoutModeButtons()
        {
            var mode = App.State.Session.SplitMode;
            var res = Application.Current.Resources;
            var activeBg = (Brush)res["AuraSecondaryContainerBrush"];
            var activeFg = (Brush)res["AuraOnSecondaryContainerBrush"];
            var normalBg = new SolidColorBrush(Colors.Transparent);
            var normalFg = (Brush)res["AuraOnSurfaceVariantBrush"];

            void StyleBtn(Button b, bool active)
            {
                b.Background = active ? activeBg : normalBg;
                b.Foreground = active ? activeFg : normalFg;
            }

            StyleBtn(LayoutSingleBtn, mode == LayoutSplitMode.Single);
            StyleBtn(LayoutSplitBtn, mode == LayoutSplitMode.Split);
            StyleBtn(LayoutGridBtn, mode == LayoutSplitMode.Grid2x2);
        }

        private void SetActiveZoom(double factor)
        {
            var tab = GetActiveTab();
            if (tab == null) return;
            tab.ZoomFactor = Math.Clamp(factor, 0.5, 2.5);
            if (_tabWebViews.TryGetValue(tab.Id, out var wv) && wv.CoreWebView2 != null)
            {
                ApplyWebViewZoom(wv.CoreWebView2, tab.ZoomFactor);
            }
            App.State.SaveSession();
            UpdateToolbarForActiveTab();
        }

        private static async void ApplyWebViewZoom(CoreWebView2 core, double zoomFactor)
        {
            try
            {
                var zoomStr = zoomFactor.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
                await core.ExecuteScriptAsync($"if (document.documentElement) document.documentElement.style.zoom = '{zoomStr}';");
            }
            catch
            {
            }
        }

        private void ZoomInBtn_Click(object sender, RoutedEventArgs e)
        {
            var tab = GetActiveTab();
            if (tab != null) SetActiveZoom(tab.ZoomFactor + 0.1);
        }

        private void ZoomOutBtn_Click(object sender, RoutedEventArgs e)
        {
            var tab = GetActiveTab();
            if (tab != null) SetActiveZoom(tab.ZoomFactor - 0.1);
        }

        private void QuickZoomBtn_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && double.TryParse(btn.Tag?.ToString(), System.Globalization.CultureInfo.InvariantCulture, out var val))
            {
                SetActiveZoom(val);
            }
        }

        private void OmniboxZoomBtn_Click(object sender, RoutedEventArgs e) => SetActiveZoom(1.0);

        private async void ScreenshotBtn_Click(object sender, RoutedEventArgs e)
        {
            var tab = GetActiveTab();
            if (tab == null || !_tabWebViews.TryGetValue(tab.Id, out var wv) || wv.CoreWebView2 == null)
            {
                return;
            }

            try
            {
                var fileName = $"Aura_{DateTime.Now:yyyyMMdd_HHmmss}.png";
                var fullPath = Path.Combine(App.State.Persistence.ScreenshotsDir, fileName);
                using var stream = new InMemoryRandomAccessStream();
                await wv.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, stream);
                stream.Seek(0);
                using var reader = new DataReader(stream);
                var bytes = new byte[stream.Size];
                await reader.LoadAsync((uint)stream.Size);
                reader.ReadBytes(bytes);
                await File.WriteAllBytesAsync(fullPath, bytes);

                StatusText.Text = App.State.Loc.T("ScreenshotSaved") + fullPath;
            }
            catch (Exception ex)
            {
                StatusText.Text = ex.Message;
            }
        }

        private void OpenDevToolsForActiveTab()
        {
            var tab = GetActiveTab();
            if (tab != null && _tabWebViews.TryGetValue(tab.Id, out var wv) && wv.CoreWebView2 != null)
            {
                wv.CoreWebView2.OpenDevToolsWindow();
            }
        }

        private void OpenFindBar()
        {
            FindBar.Visibility = Visibility.Visible;
            FindInputBox.Focus(FocusState.Programmatic);
            FindInputBox.SelectAll();
        }

        private async void ExecuteFindOnPage(bool forward)
        {
            var tab = GetActiveTab();
            var query = FindInputBox.Text;
            if (tab == null || string.IsNullOrEmpty(query) || !_tabWebViews.TryGetValue(tab.Id, out var wv) || wv.CoreWebView2 == null)
            {
                return;
            }
            var escaped = System.Text.Json.JsonSerializer.Serialize(query);
            var backward = forward ? "false" : "true";
            await wv.CoreWebView2.ExecuteScriptAsync($"window.find({escaped}, false, {backward}, true);");
        }

        private void FindInputBox_KeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == VirtualKey.Enter)
            {
                e.Handled = true;
                ExecuteFindOnPage(forward: true);
            }
            else if (e.Key == VirtualKey.Escape)
            {
                FindBar.Visibility = Visibility.Collapsed;
            }
        }

        private void FindNextBtn_Click(object sender, RoutedEventArgs e) => ExecuteFindOnPage(forward: true);
        private void FindPrevBtn_Click(object sender, RoutedEventArgs e) => ExecuteFindOnPage(forward: false);
        private void CloseFindBarBtn_Click(object sender, RoutedEventArgs e) => FindBar.Visibility = Visibility.Collapsed;
    }
}
