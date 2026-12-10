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
using Windows.ApplicationModel.DataTransfer;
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
        public string ActionType { get; init; } = "navigate";
        public string TargetValue { get; init; } = string.Empty;
    }

    public sealed partial class MainWindow
    {
        private List<BrowserTabModel> GetWorkspaceTabs(string workspaceId) =>
            App.State.Session.Tabs.Where(t => !t.IsClosed && t.WorkspaceId == workspaceId).ToList();

        private int GetRequiredPaneCount() => App.State.Session.SplitMode switch
        {
            LayoutSplitMode.Split => 2,
            LayoutSplitMode.Grid2x2 => 4,
            _ => 1
        };

        private BrowserTabModel? GetActiveTab()
        {
            var id = _paneTabIds.ElementAtOrDefault(_activePaneIndex);
            if (!string.IsNullOrEmpty(id))
            {
                var found = App.State.Session.Tabs.FirstOrDefault(t => !t.IsClosed && t.Id == id);
                if (found != null) return found;
            }
            return GetWorkspaceTabs(App.State.Session.ActiveWorkspaceId).FirstOrDefault();
        }

        private BrowserTabModel CreateTabModel(string workspaceId, string url = "aura://speeddial") => new()
        {
            Id = Guid.NewGuid().ToString("N"),
            WorkspaceId = workspaceId,
            Title = url.StartsWith("aura://", StringComparison.OrdinalIgnoreCase) ? ResolveInternalTitle(url) : url,
            Url = url
        };

        private void EnsureWorkspaceHasTabs(string workspaceId)
        {
            if (GetWorkspaceTabs(workspaceId).Count == 0)
            {
                var tab = CreateTabModel(workspaceId, App.State.Settings.HomePageUrl);
                App.State.Session.Tabs.Add(tab);
                App.State.Session.ActiveTabPerWorkspace[workspaceId] = tab.Id;
                App.State.SaveSession();
            }
        }

        private void EnsureUniquePaneTabs(string workspaceId, int paneCount)
        {
            EnsureWorkspaceHasTabs(workspaceId);
            var wsTabs = GetWorkspaceTabs(workspaceId);

            // Auto-create Speed Dial tabs when entering Split/Grid2x2 with fewer tabs so each pane has a unique WebView/View
            while (wsTabs.Count < paneCount)
            {
                var extra = CreateTabModel(workspaceId, "aura://speeddial");
                App.State.Session.Tabs.Add(extra);
                wsTabs.Add(extra);
            }

            var used = new HashSet<string>();
            for (int i = 0; i < paneCount; i++)
            {
                var cur = _paneTabIds[i];
                var valid = wsTabs.FirstOrDefault(t => t.Id == cur);
                if (valid != null && used.Add(valid.Id))
                {
                    continue;
                }

                var fallback = wsTabs.FirstOrDefault(t => !used.Contains(t.Id)) ?? wsTabs[0];
                _paneTabIds[i] = fallback.Id;
                used.Add(fallback.Id);
            }

            for (int i = paneCount; i < 4; i++)
            {
                _paneTabIds[i] = string.Empty;
            }
            if (_activePaneIndex >= paneCount)
            {
                _activePaneIndex = 0;
            }
        }

        private void RestoreActiveWorkspacePanes()
        {
            var wsId = App.State.Session.ActiveWorkspaceId;
            EnsureWorkspaceHasTabs(wsId);
            var wsTabs = GetWorkspaceTabs(wsId);

            App.State.Session.ActiveTabPerWorkspace.TryGetValue(wsId, out var activeTabId);
            var primary = wsTabs.FirstOrDefault(t => t.Id == activeTabId) ?? wsTabs[0];

            int paneCount = GetRequiredPaneCount();
            _paneTabIds[0] = primary.Id;
            for (int i = 1; i < 4; i++)
            {
                _paneTabIds[i] = string.Empty;
            }
            _activePaneIndex = 0;

            EnsureUniquePaneTabs(wsId, paneCount);
            RebuildTilingContent();
        }

        public void OpenNewTab(string url = "aura://speeddial", bool activate = true)
        {
            var wsId = App.State.Session.ActiveWorkspaceId;
            var tab = CreateTabModel(wsId, url);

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

        public void OpenExistingTabInSplitPane(string tabId, int targetPaneIndex)
        {
            var tab = App.State.Session.Tabs.FirstOrDefault(t => !t.IsClosed && t.Id == tabId);
            if (tab == null) return;
            var wsId = App.State.Session.ActiveWorkspaceId;
            if (tab.WorkspaceId != wsId)
            {
                tab.WorkspaceId = wsId;
            }
            if (App.State.Session.SplitMode == LayoutSplitMode.Single)
            {
                App.State.Session.SplitMode = LayoutSplitMode.Split;
            }
            else if (targetPaneIndex >= 2 && App.State.Session.SplitMode == LayoutSplitMode.Split)
            {
                App.State.Session.SplitMode = LayoutSplitMode.Grid2x2;
            }

            int paneCount = GetRequiredPaneCount();
            EnsureUniquePaneTabs(wsId, paneCount);
            targetPaneIndex = Math.Clamp(targetPaneIndex, 0, paneCount - 1);

            int existingPane = _paneTabIds.Take(paneCount).ToList().IndexOf(tab.Id);
            if (existingPane >= 0 && existingPane != targetPaneIndex)
            {
                (_paneTabIds[existingPane], _paneTabIds[targetPaneIndex]) = (_paneTabIds[targetPaneIndex], _paneTabIds[existingPane]);
            }
            else
            {
                _paneTabIds[targetPaneIndex] = tab.Id;
            }

            _activePaneIndex = targetPaneIndex;
            App.State.Session.ActiveTabPerWorkspace[wsId] = tab.Id;
            App.State.SaveSession();

            UpdateLayoutModeButtons();
            RenderWorkspaceButton();
            RenderTabs();
            RebuildTilingContent();
            UpdateToolbarForActiveTab();
        }

        public void OpenUrlInSplitPane(string url, int targetPaneIndex)
        {
            var wsId = App.State.Session.ActiveWorkspaceId;
            if (App.State.Session.SplitMode == LayoutSplitMode.Single)
            {
                App.State.Session.SplitMode = LayoutSplitMode.Split;
            }
            else if (targetPaneIndex >= 2 && App.State.Session.SplitMode == LayoutSplitMode.Split)
            {
                App.State.Session.SplitMode = LayoutSplitMode.Grid2x2;
            }

            var newTab = CreateTabModel(wsId, url);
            App.State.Session.Tabs.Add(newTab);

            int paneCount = GetRequiredPaneCount();
            EnsureUniquePaneTabs(wsId, paneCount);

            targetPaneIndex = Math.Clamp(targetPaneIndex, 0, paneCount - 1);
            _paneTabIds[targetPaneIndex] = newTab.Id;
            _activePaneIndex = targetPaneIndex;
            App.State.Session.ActiveTabPerWorkspace[wsId] = newTab.Id;
            App.State.SaveSession();

            UpdateLayoutModeButtons();
            RenderWorkspaceButton();
            RenderTabs();
            RebuildTilingContent();
            UpdateToolbarForActiveTab();
        }

        private void ActivateTab(string tabId)
        {
            var tab = App.State.Session.Tabs.FirstOrDefault(t => !t.IsClosed && t.Id == tabId);
            if (tab == null) return;

            bool switchedWorkspace = tab.WorkspaceId != App.State.Session.ActiveWorkspaceId;
            if (switchedWorkspace)
            {
                App.State.Session.ActiveWorkspaceId = tab.WorkspaceId;
            }

            tab.IsHibernated = false;
            tab.LastActiveUtc = DateTime.UtcNow;
            ExtensionPopupOverlay.Visibility = Visibility.Collapsed;

            int paneCount = GetRequiredPaneCount();
            if (switchedWorkspace)
            {
                _paneTabIds[0] = tab.Id;
                _activePaneIndex = 0;
                EnsureUniquePaneTabs(tab.WorkspaceId, paneCount);
                App.State.Session.ActiveTabPerWorkspace[tab.WorkspaceId] = tab.Id;
                App.State.SaveSession();
                RenderWorkspaceButton();
                RenderTabs();
                RebuildTilingContent();
                UpdateToolbarForActiveTab();
                return;
            }

            // If this tab is already visible in one of the split panes, just focus that pane without reparenting WebView2
            int existingPane = -1;
            for (int i = 0; i < paneCount; i++)
            {
                if (_paneTabIds[i] == tab.Id)
                {
                    existingPane = i;
                    break;
                }
            }

            if (existingPane >= 0)
            {
                _activePaneIndex = existingPane;
                App.State.Session.ActiveTabPerWorkspace[tab.WorkspaceId] = tab.Id;
                App.State.SaveSession();
                UpdatePaneHighlightBorders();
                RenderTabs();
                UpdateToolbarForActiveTab();
                return;
            }

            _paneTabIds[_activePaneIndex] = tab.Id;
            EnsureUniquePaneTabs(tab.WorkspaceId, paneCount);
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

            tab.IsClosed = true;
            var wsId = tab.WorkspaceId;

            if (!string.IsNullOrWhiteSpace(tab.Url) && !tab.Url.StartsWith("aura://speeddial", StringComparison.OrdinalIgnoreCase))
            {
                _closedTabsHistory.Push((tab.Title, tab.Url, wsId));
            }

            App.State.Session.Tabs.Remove(tab);

            // Detach UIElement from visual tree BEFORE calling WebView2.Close()
            if (_tabWebViews.Remove(tabId, out var wv))
            {
                DetachFromParent(wv);
                try { wv.Close(); } catch { }
            }
            if (_tabSpeedDials.Remove(tabId, out var sd))
            {
                DetachFromParent(sd);
            }
            if (_tabSettingsViews.Remove(tabId, out var sv))
            {
                DetachFromParent(sv);
            }
            if (_tabExtensionsViews.Remove(tabId, out var ev))
            {
                DetachFromParent(ev);
            }

            EnsureWorkspaceHasTabs(wsId);
            var remainingWsTabs = GetWorkspaceTabs(wsId);

            // Auto-step down Split/Grid mode if not enough tabs remain for unique panes
            if (wsId == App.State.Session.ActiveWorkspaceId)
            {
                if (App.State.Session.SplitMode == LayoutSplitMode.Grid2x2 && remainingWsTabs.Count < 4)
                {
                    App.State.Session.SplitMode = remainingWsTabs.Count >= 2 ? LayoutSplitMode.Split : LayoutSplitMode.Single;
                }
                else if (App.State.Session.SplitMode == LayoutSplitMode.Split && remainingWsTabs.Count < 2)
                {
                    App.State.Session.SplitMode = LayoutSplitMode.Single;
                }
            }

            int paneCount = GetRequiredPaneCount();
            for (int i = 0; i < 4; i++)
            {
                if (_paneTabIds[i] == tabId)
                {
                    _paneTabIds[i] = string.Empty;
                }
            }

            if (wsId == App.State.Session.ActiveWorkspaceId)
            {
                EnsureUniquePaneTabs(wsId, paneCount);
                App.State.Session.ActiveTabPerWorkspace[wsId] = _paneTabIds[_activePaneIndex];
            }

            App.State.SaveSession();
            UpdateLayoutModeButtons();
            RenderWorkspaceButton();
            RenderTabs();
            RebuildTilingContent();
            UpdateToolbarForActiveTab();
        }

        private void ReopenClosedTab()
        {
            while (_closedTabsHistory.Count > 0)
            {
                var item = _closedTabsHistory.Pop();
                if (!string.IsNullOrWhiteSpace(item.Url))
                {
                    if (App.State.Session.Workspaces.Any(w => w.Id == item.WorkspaceId))
                    {
                        App.State.Session.ActiveWorkspaceId = item.WorkspaceId;
                    }
                    OpenNewTab(item.Url);
                    return;
                }
            }
        }

        private void RenderTabs()
        {
            var wsTabs = GetWorkspaceTabs(App.State.Session.ActiveWorkspaceId);
            var activeId = _paneTabIds.ElementAtOrDefault(_activePaneIndex) ?? string.Empty;
            int paneCount = GetRequiredPaneCount();
            var visiblePaneIds = _paneTabIds.Take(paneCount).ToHashSet();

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
            var activeBg = App.State.Settings.AccentActiveTabAndHeader
                ? (Brush)res["AuraSecondaryContainerBrush"]
                : (Brush)res["AuraSurfaceHighestBrush"];
            var inactiveBg = (Brush)res["AuraTabInactiveBrush"];
            var activeBorder = (Brush)res["AuraPrimaryBrush"];
            var splitBorder = (Brush)res["AuraOutlineBrush"];
            var transparentBorder = new SolidColorBrush(Colors.Transparent);
            var fgBrush = App.State.Settings.AccentActiveTabAndHeader
                ? (Brush)res["AuraOnSecondaryContainerBrush"]
                : (Brush)res["AuraOnSurfaceBrush"];
            var fgMuted = (Brush)res["AuraOnSurfaceVariantBrush"];

            var settings = App.State.Settings;
            bool vertical = settings.TabBarPosition == TabBarPositionOption.Left;
            int r = Math.Clamp(settings.CornerRadius, 0, 20);
            var tabCorner = new CornerRadius(settings.RoundTabs && r > 0 ? Math.Min(12, Math.Max(4, (int)Math.Round(r * 0.7))) : 0);
            double tabHeight = settings.CompactTabs ? 24 : 28;

            foreach (var tab in wsTabs)
            {
                bool isActive = tab.Id == activeId;
                bool isInOtherSplitPane = !isActive && paneCount > 1 && visiblePaneIds.Contains(tab.Id);
                var tabMenu = BuildTabContextMenu(tab);

                var card = new Border
                {
                    Background = isActive ? activeBg : inactiveBg,
                    BorderBrush = isActive ? activeBorder : (isInOtherSplitPane ? splitBorder : transparentBorder),
                    BorderThickness = new Thickness(isActive || isInOtherSplitPane ? 1 : 0),
                    CornerRadius = tabCorner,
                    Height = tabHeight,
                    Margin = new Thickness(0, 1, 0, 1),
                    Padding = new Thickness(9, 0, 6, 0),
                    MinWidth = vertical ? 186 : (tab.IsPinned ? 80 : 132),
                    MaxWidth = vertical ? 194 : 210,
                    Opacity = tab.IsHibernated ? 0.55 : 1.0,
                    UseLayoutRounding = true,
                    CanDrag = true,
                    AllowDrop = true,
                    ContextFlyout = tabMenu
                };

                card.Tapped += (_, args) =>
                {
                    args.Handled = true;
                    ActivateTab(tab.Id);
                };

                card.RightTapped += (_, args) =>
                {
                    args.Handled = true;
                    tabMenu.ShowAt(card, args.GetPosition(card));
                };

                card.DragStarting += (_, args) =>
                {
                    _draggingTabId = tab.Id;
                    _draggingUrl = tab.Url;
                    args.Data.RequestedOperation = DataPackageOperation.Move | DataPackageOperation.Link;
                    args.Data.Properties["AuraUrl"] = tab.Url;
                    args.Data.Properties["AuraTitle"] = tab.Title;
                    args.Data.Properties["AuraTabId"] = tab.Id;
                    DispatcherQueue.TryEnqueue(() => ShowDragDropOverlay(true));
                };

                card.DragOver += (_, args) =>
                {
                    if ((!string.IsNullOrEmpty(_draggingTabId) && _draggingTabId != tab.Id) || !string.IsNullOrEmpty(_draggingUrl))
                    {
                        args.AcceptedOperation = DataPackageOperation.Move | DataPackageOperation.Link;
                    }
                };

                card.Drop += (_, args) =>
                {
                    args.Handled = true;
                    ShowDragDropOverlay(false);
                    if (!string.IsNullOrEmpty(_draggingTabId) && _draggingTabId != tab.Id)
                    {
                        ReorderTab(_draggingTabId, tab.Id);
                    }
                    else if (!string.IsNullOrEmpty(_draggingUrl) && string.IsNullOrEmpty(_draggingTabId))
                    {
                        OpenNewTab(_draggingUrl);
                    }
                    _draggingTabId = null;
                    _draggingUrl = null;
                };

                card.DropCompleted += (_, _) =>
                {
                    _draggingTabId = null;
                    _draggingUrl = null;
                    ShowDragDropOverlay(false);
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
                    indicator = new FontIcon
                    {
                        Glyph = tab.IsLoading ? "\uE895" : (tab.IsMuted ? "\uE74F" : (tab.Url.StartsWith("aura://", StringComparison.OrdinalIgnoreCase) ? "\uE80F" : "\uE774")),
                        FontSize = 11,
                        Foreground = isActive ? (Brush)res["AuraPrimaryBrush"] : fgMuted,
                        VerticalAlignment = VerticalAlignment.Center
                    };
                }
                Grid.SetColumn(indicator, 0);

                var titleBlock = new TextBlock
                {
                    Text = string.IsNullOrWhiteSpace(tab.Title) ? tab.Url : tab.Title,
                    FontSize = settings.CompactTabs ? 11 : 12,
                    Foreground = isActive ? fgBrush : fgMuted,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(titleBlock, 1);

                bool showClose = !tab.IsPinned && (isActive || settings.ShowCloseButtonOnInactiveTabs);
                var closeBtn = new Button
                {
                    Content = new FontIcon { Glyph = "\uE711", FontSize = 9 },
                    Style = (Style)res["AuraIconBtnStyle"],
                    Tag = tab.Id,
                    Width = 18,
                    Height = 18,
                    CornerRadius = new CornerRadius(settings.RoundButtons && r > 0 ? 9 : 0),
                    Foreground = fgMuted,
                    VerticalAlignment = VerticalAlignment.Center,
                    Visibility = showClose ? Visibility.Visible : Visibility.Collapsed
                };
                closeBtn.Tapped += (_, args) => args.Handled = true;
                closeBtn.Click += (s, _) =>
                {
                    if (s is Button b && b.Tag is string id) CloseTab(id);
                };
                Grid.SetColumn(closeBtn, 2);

                grid.Children.Add(indicator);
                grid.Children.Add(titleBlock);
                grid.Children.Add(closeBtn);
                card.Child = grid;

                targetPanel.Children.Add(card);
            }

            DispatcherQueue.TryEnqueue(UpdateTitleBarPassthroughRegions);
        }

        private void ReorderTab(string sourceTabId, string targetTabId)
        {
            var tabs = App.State.Session.Tabs;
            var srcIdx = tabs.FindIndex(t => t.Id == sourceTabId);
            var dstIdx = tabs.FindIndex(t => t.Id == targetTabId);
            if (srcIdx < 0 || dstIdx < 0 || srcIdx == dstIdx) return;

            var item = tabs[srcIdx];
            tabs.RemoveAt(srcIdx);
            tabs.Insert(dstIdx, item);
            App.State.SaveSession();
            RenderTabs();
        }

        private MenuFlyout BuildTabContextMenu(BrowserTabModel tab)
        {
            var loc = App.State.Loc;
            var menu = new MenuFlyout();

            var reloadItem = new MenuFlyoutItem { Text = loc.T("Reload"), Icon = new FontIcon { Glyph = "\uE72C" } };
            reloadItem.Click += (_, _) =>
            {
                if (tab.Url.StartsWith("aura://", StringComparison.OrdinalIgnoreCase)) RebuildTilingContent();
                else if (_tabWebViews.TryGetValue(tab.Id, out var wv) && wv.CoreWebView2 != null) wv.Reload();
            };

            var dupItem = new MenuFlyoutItem { Text = loc.T("DuplicateTab"), Icon = new FontIcon { Glyph = "\uE8C8" } };
            dupItem.Click += (_, _) => OpenNewTab(tab.Url);

            var splitItem = new MenuFlyoutItem { Text = loc.T("OpenInSplit"), Icon = new FontIcon { Glyph = "\uE8A9" } };
            splitItem.Click += (_, _) =>
            {
                if (App.State.Session.SplitMode == LayoutSplitMode.Single)
                {
                    App.State.Session.SplitMode = LayoutSplitMode.Split;
                }
                int targetPane = _activePaneIndex == 0 ? 1 : 0;
                EnsureUniquePaneTabs(tab.WorkspaceId, GetRequiredPaneCount());
                _paneTabIds[targetPane] = tab.Id;
                _activePaneIndex = targetPane;
                App.State.SaveSession();
                UpdateLayoutModeButtons();
                RenderTabs();
                RebuildTilingContent();
                UpdateToolbarForActiveTab();
            };

            var pinItem = new MenuFlyoutItem { Text = tab.IsPinned ? loc.T("UnpinTab") : loc.T("PinTab"), Icon = new FontIcon { Glyph = "\uE718" } };
            pinItem.Click += (_, _) => { tab.IsPinned = !tab.IsPinned; App.State.SaveSession(); RenderTabs(); };

            var muteItem = new MenuFlyoutItem { Text = tab.IsMuted ? loc.T("UnmuteTab") : loc.T("MuteTab"), Icon = new FontIcon { Glyph = tab.IsMuted ? "\uE767" : "\uE74F" } };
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

            var copyUrlItem = new MenuFlyoutItem { Text = loc.T("CopyUrl"), Icon = new FontIcon { Glyph = "\uE8C8" } };
            copyUrlItem.Click += (_, _) =>
            {
                var dp = new DataPackage();
                dp.SetText(tab.Url);
                Clipboard.SetContent(dp);
                StatusText.Text = $"{loc.T("CopyUrl")}: {tab.Url}";
            };

            var moveSub = new MenuFlyoutSubItem { Text = loc.T("MoveToWorkspace"), Icon = new FontIcon { Glyph = "\uE8DE" } };
            foreach (var ws in App.State.Session.Workspaces.Where(w => w.Id != tab.WorkspaceId))
            {
                var wi = new MenuFlyoutItem { Text = ws.Name, Icon = new FontIcon { Glyph = ws.IconGlyph } };
                wi.Click += (_, _) =>
                {
                    var oldWs = tab.WorkspaceId;
                    tab.WorkspaceId = ws.Id;
                    EnsureWorkspaceHasTabs(oldWs);
                    App.State.Session.ActiveWorkspaceId = ws.Id;
                    App.State.Session.ActiveTabPerWorkspace[ws.Id] = tab.Id;
                    App.State.SaveSession();
                    RestoreActiveWorkspacePanes();
                    RenderAllChrome();
                };
                moveSub.Items.Add(wi);
            }

            var bookmarkItem = new MenuFlyoutItem { Text = loc.T("BookmarkPage"), Icon = new FontIcon { Glyph = "\uE734" } };
            bookmarkItem.Click += (_, _) => { App.State.ToggleBookmark(tab.Title, tab.Url); UpdateToolbarForActiveTab(); };

            var speedDialItem = new MenuFlyoutItem { Text = loc.T("AddToSpeedDial"), Icon = new FontIcon { Glyph = "\uE80F" } };
            speedDialItem.Click += (_, _) => App.State.AddSpeedDialTile(tab.WorkspaceId, tab.Title, tab.Url, "#1A73E8");

            var sleepItem = new MenuFlyoutItem { Text = loc.T("HibernateTab"), Icon = new FontIcon { Glyph = "\uE708" } };
            sleepItem.Click += (_, _) => HibernateTab(tab);

            var reopenItem = new MenuFlyoutItem
            {
                Text = loc.T("ReopenClosedTab"),
                Icon = new FontIcon { Glyph = "\uE7A7" },
                IsEnabled = _closedTabsHistory.Count > 0
            };
            reopenItem.Click += (_, _) => ReopenClosedTab();

            var closeRightItem = new MenuFlyoutItem { Text = loc.T("CloseTabsToRight") };
            closeRightItem.Click += (_, _) =>
            {
                var wsTabs = GetWorkspaceTabs(tab.WorkspaceId);
                var idx = wsTabs.IndexOf(tab);
                if (idx >= 0)
                {
                    foreach (var rightTab in wsTabs.Skip(idx + 1).Where(t => !t.IsPinned).ToList())
                    {
                        CloseTab(rightTab.Id);
                    }
                }
            };

            var closeOthersItem = new MenuFlyoutItem { Text = loc.T("CloseOtherTabs") };
            closeOthersItem.Click += (_, _) =>
            {
                var others = GetWorkspaceTabs(tab.WorkspaceId).Where(t => t.Id != tab.Id && !t.IsPinned).Select(t => t.Id).ToList();
                foreach (var oid in others) CloseTab(oid);
            };

            var closeItem = new MenuFlyoutItem { Text = loc.T("Close"), Icon = new FontIcon { Glyph = "\uE711" } };
            closeItem.Click += (_, _) => CloseTab(tab.Id);

            menu.Items.Add(reloadItem);
            menu.Items.Add(dupItem);
            menu.Items.Add(splitItem);
            menu.Items.Add(pinItem);
            menu.Items.Add(muteItem);
            menu.Items.Add(new MenuFlyoutSeparator());
            menu.Items.Add(copyUrlItem);
            if (moveSub.Items.Count > 0) menu.Items.Add(moveSub);
            menu.Items.Add(bookmarkItem);
            menu.Items.Add(speedDialItem);
            menu.Items.Add(sleepItem);
            menu.Items.Add(reopenItem);
            menu.Items.Add(new MenuFlyoutSeparator());
            menu.Items.Add(closeRightItem);
            menu.Items.Add(closeOthersItem);
            menu.Items.Add(closeItem);
            return menu;
        }

        private void RebuildTilingContent()
        {
            if (_isWindowClosing) return;
            try
            {
                RebuildTilingContentCore();
            }
            catch (Exception ex)
            {
                App.LogCrash("RebuildTilingContent", ex);
                StatusText.Text = $"Layout error: {ex.Message}";
            }
        }

        private void RebuildTilingContentCore()
        {
            // Explicitly unmount every active WebView2 / View from its exact direct container first!
            foreach (var (host, content) in _mountedPaneContents)
            {
                if (host is Border b && ReferenceEquals(b.Child, content))
                {
                    b.Child = null;
                }
                else if (host is Panel p)
                {
                    p.Children.Remove(content);
                }
            }
            _mountedPaneContents.Clear();

            foreach (var oldBorder in _activePaneBorders)
            {
                oldBorder.Child = null;
            }
            _activePaneBorders.Clear();
            ContentTilingGrid.Children.Clear();
            ContentTilingGrid.RowDefinitions.Clear();
            ContentTilingGrid.ColumnDefinitions.Clear();

            var wsId = App.State.Session.ActiveWorkspaceId;
            int paneCount = GetRequiredPaneCount();
            EnsureUniquePaneTabs(wsId, paneCount);

            var mode = App.State.Session.SplitMode;
            if (mode == LayoutSplitMode.Single)
            {
                ContentTilingGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
                ContentTilingGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            }
            else if (mode == LayoutSplitMode.Split)
            {
                ContentTilingGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
                double leftStar = Math.Clamp(_splitRatio, 0.2, 0.8);
                double rightStar = 1.0 - leftStar;
                ContentTilingGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(leftStar, GridUnitType.Star) });
                ContentTilingGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6, GridUnitType.Pixel) });
                ContentTilingGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(rightStar, GridUnitType.Star) });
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
            var headerBg = (Brush)res["AuraSurfaceLowBrush"];
            var fgBrush = (Brush)res["AuraOnSurfaceBrush"];
            int r = Math.Clamp(App.State.Settings.CornerRadius, 0, 20);
            var tileRadius = new CornerRadius(paneCount > 1 ? Math.Min(12, r) : 0);

            for (int i = 0; i < paneCount; i++)
            {
                int paneIdx = i;
                var tabId = _paneTabIds[paneIdx];
                var tab = App.State.Session.Tabs.FirstOrDefault(t => !t.IsClosed && t.Id == tabId) ?? GetWorkspaceTabs(wsId).First();
                _paneTabIds[paneIdx] = tab.Id;

                var tabContent = GetOrCreateTabContent(tab);

                var paneBorder = new Border
                {
                    Tag = paneIdx,
                    BorderThickness = new Thickness(paneCount > 1 ? (paneIdx == _activePaneIndex ? 2 : 1) : 0),
                    BorderBrush = paneIdx == _activePaneIndex ? primaryBrush : borderMuted,
                    Margin = new Thickness(paneCount > 1 ? 2 : 0),
                    CornerRadius = tileRadius
                };

                if (paneCount > 1)
                {
                    var paneGrid = new Grid();
                    paneGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(24, GridUnitType.Pixel) });
                    paneGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

                    var paneHeader = new Grid
                    {
                        Background = headerBg,
                        Padding = new Thickness(8, 0, 4, 0),
                        ColumnSpacing = 6
                    };
                    paneHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    paneHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                    paneHeader.Children.Add(new TextBlock
                    {
                        Text = string.IsNullOrWhiteSpace(tab.Title) ? tab.Url : tab.Title,
                        FontSize = 11,
                        Foreground = fgBrush,
                        VerticalAlignment = VerticalAlignment.Center,
                        TextTrimming = TextTrimming.CharacterEllipsis
                    });

                    var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
                    if (paneCount == 2)
                    {
                        var swapBtn = new Button
                        {
                            Content = new FontIcon { Glyph = "\uE8AB", FontSize = 10 },
                            Width = 20, Height = 20, Padding = new Thickness(0),
                            Background = new SolidColorBrush(Colors.Transparent), BorderThickness = new Thickness(0)
                        };
                        SetBtnTooltip(swapBtn, App.State.Loc.T("SwapSplitPanes"));
                        swapBtn.Click += (_, _) =>
                        {
                            (_paneTabIds[0], _paneTabIds[1]) = (_paneTabIds[1], _paneTabIds[0]);
                            _activePaneIndex = _activePaneIndex == 0 ? 1 : 0;
                            RebuildTilingContent();
                            RenderTabs();
                            UpdateToolbarForActiveTab();
                        };
                        actions.Children.Add(swapBtn);
                    }

                    var closePaneBtn = new Button
                    {
                        Content = new FontIcon { Glyph = "\uE711", FontSize = 9 },
                        Width = 20, Height = 20, Padding = new Thickness(0),
                        Background = new SolidColorBrush(Colors.Transparent), BorderThickness = new Thickness(0)
                    };
                    SetBtnTooltip(closePaneBtn, App.State.Loc.T("CloseSplitPane"));
                    closePaneBtn.Click += (_, _) =>
                    {
                        var otherPane = paneIdx == 0 ? 1 : 0;
                        var keepId = _paneTabIds[otherPane];
                        if (mode == LayoutSplitMode.Split)
                        {
                            App.State.Session.SplitMode = LayoutSplitMode.Single;
                            _paneTabIds[0] = keepId;
                            _activePaneIndex = 0;
                        }
                        else
                        {
                            App.State.Session.SplitMode = LayoutSplitMode.Split;
                            var kept = _paneTabIds.Where((x, idx) => idx != paneIdx && !string.IsNullOrEmpty(x)).Take(2).ToList();
                            _paneTabIds[0] = kept.ElementAtOrDefault(0) ?? keepId;
                            _paneTabIds[1] = kept.ElementAtOrDefault(1) ?? keepId;
                            _activePaneIndex = 0;
                        }
                        App.State.SaveSession();
                        UpdateLayoutModeButtons();
                        RenderTabs();
                        RebuildTilingContent();
                        UpdateToolbarForActiveTab();
                    };
                    actions.Children.Add(closePaneBtn);
                    Grid.SetColumn(actions, 1);
                    paneHeader.Children.Add(actions);

                    Grid.SetRow(paneHeader, 0);
                    paneGrid.Children.Add(paneHeader);

                    if (tabContent is FrameworkElement fe)
                    {
                        Grid.SetRow(fe, 1);
                    }
                    paneGrid.Children.Add(tabContent);
                    _mountedPaneContents.Add((paneGrid, tabContent));
                    paneBorder.Child = paneGrid;
                }
                else
                {
                    paneBorder.Child = tabContent;
                    _mountedPaneContents.Add((paneBorder, tabContent));
                }

                // Clicking an inactive split pane ONLY switches highlight & active toolbar (never tears down WebView2!)
                paneBorder.PointerPressed += (_, _) =>
                {
                    if (_activePaneIndex != paneIdx)
                    {
                        _activePaneIndex = paneIdx;
                        App.State.Session.ActiveTabPerWorkspace[wsId] = _paneTabIds[paneIdx];
                        UpdatePaneHighlightBorders();
                        UpdateToolbarForActiveTab();
                        RenderTabs();
                    }
                };

                if (mode == LayoutSplitMode.Split)
                {
                    Grid.SetColumn(paneBorder, i == 0 ? 0 : 2);
                }
                else if (mode == LayoutSplitMode.Grid2x2)
                {
                    Grid.SetRow(paneBorder, i / 2);
                    Grid.SetColumn(paneBorder, i % 2);
                }

                _activePaneBorders.Add(paneBorder);
                ContentTilingGrid.Children.Add(paneBorder);
            }

            // Interactive resize splitter in Split mode
            if (mode == LayoutSplitMode.Split)
            {
                var splitter = new Border
                {
                    Width = 6,
                    Background = new SolidColorBrush(Colors.Transparent),
                    ManipulationMode = ManipulationModes.TranslateX,
                    VerticalAlignment = VerticalAlignment.Stretch
                };
                splitter.PointerEntered += (_, _) => splitter.Background = borderMuted;
                splitter.PointerExited += (_, _) => splitter.Background = new SolidColorBrush(Colors.Transparent);
                splitter.ManipulationDelta += (_, args) =>
                {
                    double totalW = Math.Max(300, ContentTilingGrid.ActualWidth);
                    _splitRatio = Math.Clamp(_splitRatio + args.Delta.Translation.X / totalW, 0.2, 0.8);
                    if (ContentTilingGrid.ColumnDefinitions.Count >= 3)
                    {
                        ContentTilingGrid.ColumnDefinitions[0].Width = new GridLength(_splitRatio, GridUnitType.Star);
                        ContentTilingGrid.ColumnDefinitions[2].Width = new GridLength(1.0 - _splitRatio, GridUnitType.Star);
                    }
                };
                Grid.SetColumn(splitter, 1);
                ContentTilingGrid.Children.Add(splitter);
            }
        }

        private void UpdatePaneHighlightBorders()
        {
            if (_activePaneBorders.Count == 0) return;
            var res = Application.Current.Resources;
            var primaryBrush = (Brush)res["AuraPrimaryBrush"];
            var borderMuted = (Brush)res["AuraOutlineVariantBrush"];
            int paneCount = _activePaneBorders.Count;
            int r = Math.Clamp(App.State.Settings.CornerRadius, 0, 20);
            var tileRadius = new CornerRadius(paneCount > 1 ? Math.Min(12, r) : 0);

            foreach (var b in _activePaneBorders)
            {
                if (b.Tag is int idx)
                {
                    b.BorderThickness = new Thickness(paneCount > 1 ? (idx == _activePaneIndex ? 2 : 1) : 0);
                    b.BorderBrush = idx == _activePaneIndex ? primaryBrush : borderMuted;
                    b.CornerRadius = tileRadius;
                }
            }
        }

        private UIElement GetOrCreateTabContent(BrowserTabModel tab)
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
                if (!_tabSettingsViews.TryGetValue(tab.Id, out var sv))
                {
                    sv = CreateSettingsView();
                    _tabSettingsViews[tab.Id] = sv;
                }
                if (tab.Url.Contains("#tabs", StringComparison.OrdinalIgnoreCase))
                {
                    sv.SelectCategory(1);
                }
                else if (tab.Url.Contains("#toolbar:status", StringComparison.OrdinalIgnoreCase))
                {
                    sv.SelectToolbarPanel("status");
                    sv.SelectCategory(3);
                }
                else if (tab.Url.Contains("#toolbar:sidebar", StringComparison.OrdinalIgnoreCase))
                {
                    sv.SelectToolbarPanel("sidebar");
                    sv.SelectCategory(3);
                }
                else if (tab.Url.Contains("#toolbar", StringComparison.OrdinalIgnoreCase))
                {
                    sv.SelectToolbarPanel("address");
                    sv.SelectCategory(3);
                }
                else if (tab.Url.Contains("#updates", StringComparison.OrdinalIgnoreCase))
                {
                    sv.SelectCategory(6);
                }
                sv.Refresh();
                return DetachFromParent(sv);
            }

            if (tab.Url.StartsWith("aura://extensions", StringComparison.OrdinalIgnoreCase))
            {
                if (!_tabExtensionsViews.TryGetValue(tab.Id, out var ev))
                {
                    ev = CreateExtensionsView();
                    _tabExtensionsViews[tab.Id] = ev;
                }
                ev.Refresh();
                return DetachFromParent(ev);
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
            var parent = element.Parent ?? VisualTreeHelper.GetParent(element);
            if (parent is Border b)
            {
                b.Child = null;
            }
            else if (parent is Panel p)
            {
                p.Children.Remove(element);
            }
            else if (parent is ContentControl cc)
            {
                cc.Content = null;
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
                if (tab.IsClosed || _isWindowClosing) return;

                if (_webViewEnv != null)
                {
                    await wv.EnsureCoreWebView2Async(_webViewEnv);
                }
                else
                {
                    await wv.EnsureCoreWebView2Async();
                }

                if (tab.IsClosed || _isWindowClosing)
                {
                    try { wv.Close(); } catch { }
                    return;
                }

                var core = wv.CoreWebView2;
                if (core == null) return;

                await App.State.Extensions.AttachProfileAsync(core.Profile);
                if (tab.IsClosed || _isWindowClosing) return;

                core.Settings.AreDefaultContextMenusEnabled = true;
                core.Settings.AreDevToolsEnabled = true;

                core.ProcessFailed += (_, args) =>
                {
                    if (tab.IsClosed || _isWindowClosing) return;
                    DispatcherQueue.TryEnqueue(() =>
                    {
                        StatusText.Text = $"Page process crashed ({args.ProcessFailedKind})";
                        tab.IsLoading = false;
                        RenderTabs();
                    });
                };

                core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
                core.WebResourceRequested += (_, args) =>
                {
                    if (tab.IsClosed || _isWindowClosing) return;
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
                    if (tab.IsClosed || _isWindowClosing) return;
                    if (App.State.Settings.HttpsOnlyMode &&
                        args.Uri.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                        !args.Uri.StartsWith("http://localhost", StringComparison.OrdinalIgnoreCase) &&
                        !args.Uri.StartsWith("http://127.0.0.1", StringComparison.OrdinalIgnoreCase))
                    {
                        var upgraded = "https://" + args.Uri[7..];
                        args.Cancel = true;
                        DispatcherQueue.TryEnqueue(() =>
                        {
                            if (!tab.IsClosed && !_isWindowClosing)
                            {
                                try { core.Navigate(upgraded); } catch { }
                            }
                        });
                        return;
                    }

                    tab.IsLoading = true;
                    tab.Url = args.Uri;
                    tab.IsSecure = args.Uri.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
                    DispatcherQueue.TryEnqueue(() =>
                    {
                        if (tab.IsClosed || _isWindowClosing) return;
                        RenderTabs();
                        UpdateToolbarForActiveTab();
                    });
                };

                core.NavigationCompleted += (_, _) =>
                {
                    if (tab.IsClosed || _isWindowClosing) return;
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
                        if (tab.IsClosed || _isWindowClosing) return;
                        RenderTabs();
                        UpdateToolbarForActiveTab();
                        CheckWebStoreUrl(tab.Url);
                    });
                };

                core.DocumentTitleChanged += (_, _) =>
                {
                    if (tab.IsClosed || _isWindowClosing) return;
                    tab.Title = string.IsNullOrWhiteSpace(core.DocumentTitle) ? core.Source : core.DocumentTitle;
                    DispatcherQueue.TryEnqueue(() =>
                    {
                        if (!tab.IsClosed && !_isWindowClosing) RenderTabs();
                    });
                };

                core.SourceChanged += (_, _) =>
                {
                    if (tab.IsClosed || _isWindowClosing) return;
                    tab.Url = core.Source;
                    tab.IsSecure = tab.Url.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
                    DispatcherQueue.TryEnqueue(() =>
                    {
                        if (tab.IsClosed || _isWindowClosing) return;
                        UpdateToolbarForActiveTab();
                        CheckWebStoreUrl(tab.Url);
                    });
                };

                core.StatusBarTextChanged += (_, _) =>
                {
                    if (tab.IsClosed || _isWindowClosing) return;
                    DispatcherQueue.TryEnqueue(() =>
                    {
                        if (tab.IsClosed || _isWindowClosing) return;
                        var st = core.StatusBarText;
                        StatusText.Text = string.IsNullOrWhiteSpace(st) ? App.State.Loc.T("Ready") : st;
                    });
                };

                core.WindowCloseRequested += (_, _) =>
                {
                    if (tab.IsClosed || _isWindowClosing) return;
                    DispatcherQueue.TryEnqueue(() =>
                    {
                        if (!tab.IsClosed && !_isWindowClosing) CloseTab(tab.Id);
                    });
                };

                core.FaviconChanged += async (_, _) =>
                {
                    if (tab.IsClosed || _isWindowClosing) return;
                    try
                    {
                        using var stream = await core.GetFaviconAsync(CoreWebView2FaviconImageFormat.Png);
                        if (stream == null || stream.Size == 0 || tab.IsClosed || _isWindowClosing) return;

                        var bytes = new byte[stream.Size];
                        using (var reader = new DataReader(stream.GetInputStreamAt(0)))
                        {
                            await reader.LoadAsync((uint)stream.Size);
                            reader.ReadBytes(bytes);
                        }

                        DispatcherQueue.TryEnqueue(async () =>
                        {
                            if (tab.IsClosed || _isWindowClosing) return;
                            try
                            {
                                using var ms = new InMemoryRandomAccessStream();
                                using (var writer = new DataWriter(ms))
                                {
                                    writer.WriteBytes(bytes);
                                    await writer.StoreAsync();
                                }
                                ms.Seek(0);
                                var bmp = new BitmapImage();
                                await bmp.SetSourceAsync(ms);
                                if (!tab.IsClosed)
                                {
                                    tab.FaviconSource = bmp;
                                    RenderTabs();
                                }
                            }
                            catch
                            {
                            }
                        });
                    }
                    catch
                    {
                    }
                };

                core.IsMuted = tab.IsMuted;

                core.NewWindowRequested += (_, args) =>
                {
                    if (tab.IsClosed || _isWindowClosing) return;
                    args.Handled = true;
                    if (App.State.Settings.BlockPopups) return;
                    var uri = args.Uri;
                    DispatcherQueue.TryEnqueue(() =>
                    {
                        if (!_isWindowClosing) OpenNewTab(uri);
                    });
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
                App.LogCrash("WebView2 Init", ex);
                DispatcherQueue.TryEnqueue(() =>
                {
                    if (!_isWindowClosing) StatusText.Text = $"WebView2 error: {ex.Message}";
                });
            }
        }

        private void NavigateActiveOrPane(BrowserTabModel tab, string rawInput, bool recordBackHistory = true)
        {
            if (tab.IsClosed || _isWindowClosing) return;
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
            if (App.State.Settings.SelectUrlOnFocus)
            {
                DispatcherQueue.TryEnqueue(() => AddressBar.SelectAll());
            }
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
                .Where(t => !t.IsClosed && (t.Title.Contains(q, StringComparison.OrdinalIgnoreCase) || t.Url.Contains(q, StringComparison.OrdinalIgnoreCase)))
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
                EnsureUniquePaneTabs(App.State.Session.ActiveWorkspaceId, GetRequiredPaneCount());
                App.State.SaveSession();
                UpdateLayoutModeButtons();
                RenderWorkspaceButton();
                RenderTabs();
                RebuildTilingContent();
                UpdateToolbarForActiveTab();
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
            EnsureUniquePaneTabs(App.State.Session.ActiveWorkspaceId, GetRequiredPaneCount());
            App.State.SaveSession();
            UpdateLayoutModeButtons();
            RenderWorkspaceButton();
            RenderTabs();
            RebuildTilingContent();
            UpdateToolbarForActiveTab();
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
