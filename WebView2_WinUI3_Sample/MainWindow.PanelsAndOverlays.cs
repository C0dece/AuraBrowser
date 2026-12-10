using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using WebView2_WinUI3_Sample.Models;
using WebView2_WinUI3_Sample.Services;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;
using Windows.UI;

namespace WebView2_WinUI3_Sample
{
    public sealed class TabSearchItemVm
    {
        public string TabId { get; init; } = string.Empty;
        public string Title { get; init; } = string.Empty;
        public string Url { get; init; } = string.Empty;
        public string WorkspaceName { get; init; } = string.Empty;
    }

    public sealed class WorkspaceIconOptionVm
    {
        public string Glyph { get; init; } = "\uE80F";
        public Brush CardBackground { get; init; } = new SolidColorBrush(Colors.Transparent);
        public Brush CardBorder { get; init; } = new SolidColorBrush(Colors.Transparent);
    }

    public sealed class WorkspaceItemVm
    {
        public string Id { get; init; } = string.Empty;
        public string Name { get; init; } = string.Empty;
        public string IconGlyph { get; init; } = "\uE80F";
        public string TabCountText { get; init; } = "0";
        public SolidColorBrush AccentBrush { get; init; } = new(Colors.DodgerBlue);
        public Brush CardBackground { get; init; } = new SolidColorBrush(Colors.Transparent);
        public Brush CardBorder { get; init; } = new SolidColorBrush(Colors.Transparent);
        public Visibility DefaultBadgeVisibility { get; init; } = Visibility.Collapsed;
        public string DefaultBadgeText { get; init; } = string.Empty;
        public Visibility MoveVisibility { get; init; } = Visibility.Visible;
        public Visibility DeleteVisibility { get; init; } = Visibility.Visible;
        public Visibility DividerAfterVisibility { get; init; } = Visibility.Collapsed;
        public string MoveUpTooltip { get; init; } = string.Empty;
        public string MoveDownTooltip { get; init; } = string.Empty;
        public string EditTooltip { get; init; } = string.Empty;
    }

    public sealed class DownloadItemVm
    {
        public string FileName { get; init; } = string.Empty;
        public string FilePath { get; init; } = string.Empty;
        public string StatusDisplay { get; init; } = string.Empty;
        public string OpenButtonText { get; init; } = "Открыть";
        public Visibility OpenVisibility { get; init; } = Visibility.Collapsed;
    }

    public sealed class PinnedExtensionVm
    {
        public string Id { get; init; } = string.Empty;
        public string Name { get; init; } = string.Empty;
        public string Initial { get; init; } = "E";
    }

    public sealed class QuickCommandVm
    {
        public string Id { get; init; } = string.Empty;
        public string Label { get; init; } = string.Empty;
        public string Shortcut { get; init; } = string.Empty;
        public Action Execute { get; init; } = () => { };
    }

    public sealed class ChatMessageVm
    {
        public string Text { get; init; } = string.Empty;
        public Brush BubbleBrush { get; init; } = new SolidColorBrush(Colors.Transparent);
        public Brush TextBrush { get; init; } = new SolidColorBrush(Colors.White);
        public HorizontalAlignment Alignment { get; init; } = HorizontalAlignment.Left;
    }

    public sealed partial class MainWindow
    {
        private readonly List<ChatMessageModel> _chatHistory = new();
        private string? _activePopupExtensionId;
        private string? _editingWorkspaceId;
        private string _editorWorkspaceGlyph = "\uE80F";
        private string _editorWorkspaceColorHex = "#1A73E8";
        private string? _draggingTabId;
        private string? _draggingBookmarkId;
        private string? _draggingUrl;

        private static readonly string[] WorkspaceGlyphOptions =
        {
            "\uE80F", "\uE821", "\uE943", "\uE774",
            "\uE734", "\uE7FC", "\uE82D", "\uE790",
            "\uE8D6", "\uE7BF", "\uE722", "\uE724",
            "\uE72E", "\uEA80", "\uE8B7", "\uE716"
        };

        private void RenderWorkspaceButton()
        {
            var ordered = App.State.Session.Workspaces
                .OrderByDescending(w => w.IsDefault || w.Id == "main")
                .ToList();
            if (ordered.Count > 0 && ordered.Count == App.State.Session.Workspaces.Count)
            {
                App.State.Session.Workspaces.Clear();
                App.State.Session.Workspaces.AddRange(ordered);
            }

            var activeWs = App.State.Session.Workspaces.FirstOrDefault(w => w.Id == App.State.Session.ActiveWorkspaceId)
                           ?? App.State.Session.Workspaces[0];
            WorkspaceNameText.Text = activeWs.Name;
            WorkspaceTabCountText.Text = GetWorkspaceTabs(activeWs.Id).Count.ToString();
            WorkspaceIcon.Glyph = string.IsNullOrWhiteSpace(activeWs.IconGlyph) ? "\uE80F" : activeWs.IconGlyph;
            WorkspaceIcon.Foreground = new SolidColorBrush(ThemeService.ParseHex(activeWs.AccentHex, Color.FromArgb(255, 26, 115, 232)));

            var res = Application.Current.Resources;
            var activeBg = (Brush)res["AuraSecondaryContainerBrush"];
            var normalBg = (Brush)res["AuraIconTileBrush"];
            var activeBorder = (Brush)res["AuraPrimaryBrush"];
            var normalBorder = new SolidColorBrush(Colors.Transparent);
            var loc = App.State.Loc;

            WorkspacesListControl.ItemsSource = App.State.Session.Workspaces.Select((w, idx) =>
            {
                bool isBase = w.IsDefault || w.Id == "main";
                return new WorkspaceItemVm
                {
                    Id = w.Id,
                    Name = w.Name,
                    IconGlyph = string.IsNullOrWhiteSpace(w.IconGlyph) ? "\uE80F" : w.IconGlyph,
                    TabCountText = GetWorkspaceTabs(w.Id).Count.ToString(),
                    AccentBrush = new SolidColorBrush(ThemeService.ParseHex(w.AccentHex, Color.FromArgb(255, 26, 115, 232))),
                    CardBackground = w.Id == activeWs.Id ? activeBg : normalBg,
                    CardBorder = w.Id == activeWs.Id ? activeBorder : normalBorder,
                    DefaultBadgeVisibility = isBase ? Visibility.Visible : Visibility.Collapsed,
                    DefaultBadgeText = loc.T("BaseWorkspaceTag"),
                    MoveVisibility = !isBase && App.State.Session.Workspaces.Count > 2 ? Visibility.Visible : Visibility.Collapsed,
                    DeleteVisibility = !isBase && App.State.Session.Workspaces.Count > 1 ? Visibility.Visible : Visibility.Collapsed,
                    DividerAfterVisibility = isBase && App.State.Session.Workspaces.Count > 1 ? Visibility.Visible : Visibility.Collapsed,
                    MoveUpTooltip = loc.T("MoveWorkspaceUp"),
                    MoveDownTooltip = loc.T("MoveWorkspaceDown"),
                    EditTooltip = loc.T("EditWorkspace")
                };
            }).ToList();
        }

        private void RefreshWorkspaceEditorPickers()
        {
            var res = Application.Current.Resources;
            var activeBg = (Brush)res["AuraSecondaryContainerBrush"];
            var activeBorder = (Brush)res["AuraPrimaryBrush"];
            var normalBg = (Brush)res["AuraSurfaceLowBrush"];
            var normalBorder = (Brush)res["AuraOutlineVariantBrush"];

            WorkspaceIconPickerControl.ItemsSource = WorkspaceGlyphOptions.Select(g => new WorkspaceIconOptionVm
            {
                Glyph = g,
                CardBackground = g == _editorWorkspaceGlyph ? activeBg : normalBg,
                CardBorder = g == _editorWorkspaceGlyph ? activeBorder : normalBorder
            }).ToList();

            var selBorder = (Brush)res["AuraOnSurfaceBrush"];
            var transparent = new SolidColorBrush(Colors.Transparent);
            foreach (var btn in WorkspaceColorPickerPanel.Children.OfType<Button>())
            {
                bool isSel = string.Equals(btn.Tag?.ToString(), _editorWorkspaceColorHex, StringComparison.OrdinalIgnoreCase);
                btn.BorderBrush = isSel ? selBorder : transparent;
            }
        }

        private void ShowCreateWorkspaceBtn_Click(object sender, RoutedEventArgs e)
        {
            var loc = App.State.Loc;
            _editingWorkspaceId = null;
            _editorWorkspaceGlyph = "\uE821";
            var palette = new[] { "#1A73E8", "#007B83", "#8430CE", "#D56E0C", "#D93025", "#137333", "#E91E63", "#607D8B" };
            _editorWorkspaceColorHex = palette[App.State.Session.Workspaces.Count % palette.Length];
            WorkspaceEditorTitleText.Text = loc.T("CreateWorkspaceBtn");
            WorkspaceEditorNameBox.Text = string.Empty;
            WorkspaceEditorSaveBtn.Content = loc.T("Create");
            WorkspaceEditorPanel.Visibility = Visibility.Visible;
            RefreshWorkspaceEditorPickers();
            WorkspaceEditorNameBox.Focus(FocusState.Programmatic);
        }

        private void EditWorkspace_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string wsId)
            {
                var ws = App.State.Session.Workspaces.FirstOrDefault(w => w.Id == wsId);
                if (ws == null) return;
                var loc = App.State.Loc;
                _editingWorkspaceId = ws.Id;
                _editorWorkspaceGlyph = string.IsNullOrWhiteSpace(ws.IconGlyph) ? "\uE80F" : ws.IconGlyph;
                _editorWorkspaceColorHex = string.IsNullOrWhiteSpace(ws.AccentHex) ? "#1A73E8" : ws.AccentHex;
                WorkspaceEditorTitleText.Text = loc.T("EditWorkspace");
                WorkspaceEditorNameBox.Text = ws.Name;
                WorkspaceEditorSaveBtn.Content = loc.T("SaveWorkspace");
                WorkspaceEditorPanel.Visibility = Visibility.Visible;
                RefreshWorkspaceEditorPickers();
                WorkspaceEditorNameBox.Focus(FocusState.Programmatic);
                WorkspaceEditorNameBox.SelectAll();
            }
        }

        private void WorkspaceEditorIcon_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string glyph)
            {
                _editorWorkspaceGlyph = glyph;
                RefreshWorkspaceEditorPickers();
            }
        }

        private void WorkspaceEditorColor_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string hex)
            {
                _editorWorkspaceColorHex = hex;
                RefreshWorkspaceEditorPickers();
            }
        }

        private void WorkspaceEditorCancelBtn_Click(object sender, RoutedEventArgs e)
        {
            WorkspaceEditorPanel.Visibility = Visibility.Collapsed;
            _editingWorkspaceId = null;
        }

        private void WorkspaceEditorSaveBtn_Click(object sender, RoutedEventArgs e)
        {
            var name = WorkspaceEditorNameBox.Text.Trim();
            if (string.IsNullOrEmpty(name)) return;

            if (!string.IsNullOrEmpty(_editingWorkspaceId))
            {
                var existing = App.State.Session.Workspaces.FirstOrDefault(w => w.Id == _editingWorkspaceId);
                if (existing != null)
                {
                    existing.Name = name;
                    existing.IconGlyph = _editorWorkspaceGlyph;
                    existing.AccentHex = _editorWorkspaceColorHex;
                }
                WorkspaceEditorPanel.Visibility = Visibility.Collapsed;
                _editingWorkspaceId = null;
                App.State.SaveSession();
                RenderWorkspaceButton();
                return;
            }

            var ws = new WorkspaceModel
            {
                Id = Guid.NewGuid().ToString("N"),
                Name = name,
                AccentHex = _editorWorkspaceColorHex,
                IconGlyph = _editorWorkspaceGlyph,
                IsDefault = false
            };
            App.State.Session.Workspaces.Add(ws);
            App.State.Session.ActiveWorkspaceId = ws.Id;
            WorkspaceEditorPanel.Visibility = Visibility.Collapsed;
            WorkspacesFlyout.Hide();
            RestoreActiveWorkspacePanes();
            RenderAllChrome();
        }

        private void MoveWorkspaceUp_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string wsId)
            {
                var list = App.State.Session.Workspaces;
                int idx = list.FindIndex(w => w.Id == wsId);
                if (idx > 1) // index 0 is pinned base workspace
                {
                    (list[idx - 1], list[idx]) = (list[idx], list[idx - 1]);
                    App.State.SaveSession();
                    RenderWorkspaceButton();
                }
            }
        }

        private void MoveWorkspaceDown_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string wsId)
            {
                var list = App.State.Session.Workspaces;
                int idx = list.FindIndex(w => w.Id == wsId);
                if (idx >= 1 && idx + 1 < list.Count)
                {
                    (list[idx], list[idx + 1]) = (list[idx + 1], list[idx]);
                    App.State.SaveSession();
                    RenderWorkspaceButton();
                }
            }
        }

        private void SwitchWorkspace_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string wsId)
            {
                App.State.Session.ActiveWorkspaceId = wsId;
                WorkspacesFlyout.Hide();
                RestoreActiveWorkspacePanes();
                RenderAllChrome();
            }
        }

        private void DeleteWorkspace_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string wsId && App.State.Session.Workspaces.Count > 1)
            {
                var target = App.State.Session.Workspaces.FirstOrDefault(w => w.Id == wsId);
                if (target == null || target.IsDefault || target.Id == "main") return;

                var tabsToRemove = App.State.Session.Tabs.Where(t => t.WorkspaceId == wsId).ToList();
                foreach (var t in tabsToRemove)
                {
                    t.IsClosed = true;
                    if (_tabWebViews.Remove(t.Id, out var wv))
                    {
                        DetachFromParent(wv);
                        try { wv.Close(); } catch { }
                    }
                    _tabSpeedDials.Remove(t.Id);
                    _tabSettingsViews.Remove(t.Id);
                    _tabExtensionsViews.Remove(t.Id);
                    App.State.Session.Tabs.Remove(t);
                }

                App.State.Session.Workspaces.RemoveAll(w => w.Id == wsId);
                if (App.State.Session.ActiveWorkspaceId == wsId)
                {
                    App.State.Session.ActiveWorkspaceId = App.State.Session.Workspaces[0].Id;
                }
                App.State.SaveSession();
                RestoreActiveWorkspacePanes();
                RenderAllChrome();
            }
        }

        private void WorkspacesFlyout_Opening(object? sender, object e)
        {
            WorkspaceEditorPanel.Visibility = Visibility.Collapsed;
            _editingWorkspaceId = null;
            RenderWorkspaceButton();
        }

        private void TabSearchFlyout_Opening(object? sender, object e)
        {
            TabSearchInput.Text = string.Empty;
            PopulateTabSearchResults(string.Empty);
        }

        private void TabSearchBtn_Click(object sender, RoutedEventArgs e)
        {
            TabSearchInput.Text = string.Empty;
            PopulateTabSearchResults(string.Empty);
        }

        private void TabSearchInput_TextChanged(object sender, TextChangedEventArgs e)
        {
            PopulateTabSearchResults(TabSearchInput.Text);
        }

        private void PopulateTabSearchResults(string query)
        {
            var wsMap = App.State.Session.Workspaces.ToDictionary(w => w.Id, w => w.Name);
            var results = App.State.Session.Tabs
                .Where(t => !t.IsClosed && (string.IsNullOrWhiteSpace(query) ||
                            t.Title.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                            t.Url.Contains(query, StringComparison.OrdinalIgnoreCase)))
                .Select(t => new TabSearchItemVm
                {
                    TabId = t.Id,
                    Title = t.Title,
                    Url = t.Url,
                    WorkspaceName = wsMap.GetValueOrDefault(t.WorkspaceId, "Main")
                })
                .ToList();

            TabSearchResultsList.ItemsSource = results;
        }

        private void TabSearchResultsList_ItemClick(object sender, ItemClickEventArgs e)
        {
            if (e.ClickedItem is TabSearchItemVm vm)
            {
                TabSearchFlyout.Hide();
                ActivateTab(vm.TabId);
            }
        }

        private void SearchEngineFlyout_Opening(object? sender, object e)
        {
            SearchEngineFlyoutPanel.Children.Clear();
            var activeId = App.State.GetDefaultSearchEngine().Id;
            var res = Application.Current.Resources;
            var activeBg = (Brush)res["AuraSecondaryContainerBrush"];
            var normalBg = new SolidColorBrush(Colors.Transparent);
            var fg = (Brush)res["AuraOnSurfaceBrush"];

            foreach (var eng in SearchEngineInfo.GetBuiltIn())
            {
                bool isSel = eng.Id == activeId;
                var row = new Grid { ColumnSpacing = 10 };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var icon = SearchEngineIconFactory.CreateIcon(eng.Id, 18);
                Grid.SetColumn(icon, 0);

                var label = new TextBlock
                {
                    Text = eng.Name,
                    FontSize = 13,
                    FontWeight = isSel ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal,
                    Foreground = fg,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(label, 1);

                row.Children.Add(icon);
                row.Children.Add(label);

                if (isSel)
                {
                    var check = new FontIcon
                    {
                        Glyph = "\uE73E",
                        FontSize = 12,
                        Foreground = (Brush)res["AuraPrimaryBrush"],
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    Grid.SetColumn(check, 2);
                    row.Children.Add(check);
                }

                var btn = new Button
                {
                    Content = row,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    Padding = new Thickness(10, 7, 10, 7),
                    CornerRadius = new CornerRadius(8),
                    BorderThickness = new Thickness(0),
                    Background = isSel ? activeBg : normalBg
                };
                btn.Click += (_, _) =>
                {
                    App.State.Settings.DefaultSearchEngineId = eng.Id;
                    App.State.SaveSettings();
                    UpdateSearchEnginePill();
                    SearchEngineFlyout.Hide();
                };
                SearchEngineFlyoutPanel.Children.Add(btn);
            }
        }

        private void UpdateSearchEnginePill()
        {
            var eng = App.State.GetDefaultSearchEngine();
            SearchEngineIconHost.Content = SearchEngineIconFactory.CreateIcon(eng.Id, 16);
            SetBtnTooltip(SearchEnginePillBtn, eng.Name);
        }

        private void SiteInfoFlyout_Opening(object? sender, object e)
        {
            SiteInfoBtn_Click(this, new RoutedEventArgs());
        }

        private void SiteInfoBtn_Click(object sender, RoutedEventArgs e)
        {
            var tab = GetActiveTab();
            if (tab == null) return;

            var loc = App.State.Loc;
            bool isInternal = tab.Url.StartsWith("aura://", StringComparison.OrdinalIgnoreCase);
            var host = Uri.TryCreate(tab.Url, UriKind.Absolute, out var u) ? u.Host : string.Empty;

            PopoverSecurityText.Text = isInternal
                ? loc.T("InternalPage")
                : (tab.IsSecure ? loc.T("ConnectionSecure") : loc.T("ConnectionNotSecure"));
            PopoverHostText.Text = string.IsNullOrEmpty(host) ? tab.Url : host;
            PopoverLockIcon.Glyph = isInternal ? "\uE946" : (tab.IsSecure ? "\uE72E" : "\uE785");

            _isLoadingPermToggles = true;
            try
            {
                var rule = App.State.GetPermissionRule(host);
                PermCameraToggle.IsOn = rule.AllowCamera;
                PermMicToggle.IsOn = rule.AllowMicrophone;
                PermLocToggle.IsOn = rule.AllowLocation;
                PermNotifToggle.IsOn = rule.AllowNotifications;
                PermCookiesToggle.IsOn = rule.AllowCookies;
            }
            finally
            {
                _isLoadingPermToggles = false;
            }
        }

        private void SitePermToggle_Toggled(object sender, RoutedEventArgs e)
        {
            if (_isLoadingPermToggles) return;
            var tab = GetActiveTab();
            if (tab == null) return;
            var host = Uri.TryCreate(tab.Url, UriKind.Absolute, out var u) ? u.Host : string.Empty;
            if (string.IsNullOrEmpty(host)) return;

            var rule = App.State.GetPermissionRule(host);
            rule.AllowCamera = PermCameraToggle.IsOn;
            rule.AllowMicrophone = PermMicToggle.IsOn;
            rule.AllowLocation = PermLocToggle.IsOn;
            rule.AllowNotifications = PermNotifToggle.IsOn;
            rule.AllowCookies = PermCookiesToggle.IsOn;
            App.State.SavePermissions();
        }

        private async void ClearSiteDataBtn_Click(object sender, RoutedEventArgs e)
        {
            var tab = GetActiveTab();
            if (tab != null && _tabWebViews.TryGetValue(tab.Id, out var wv) && wv.CoreWebView2 != null)
            {
                await wv.CoreWebView2.Profile.ClearBrowsingDataAsync();
                SiteInfoFlyout.Hide();
                ReloadActiveTab();
            }
        }

        private void BookmarkStarBtn_Click(object sender, RoutedEventArgs e)
        {
            var tab = GetActiveTab();
            if (tab == null) return;
            App.State.ToggleBookmark(tab.Title, tab.Url);
            UpdateToolbarForActiveTab();
        }

        private void RenderBookmarksBarAndDrawer()
        {
            BookmarksBarPanel.Children.Clear();
            var res = Application.Current.Resources;
            var fg = (Brush)res["AuraOnSurfaceBrush"];
            var hoverBg = (Brush)res["AuraSurfaceHighBrush"];
            var normalBg = new SolidColorBrush(Colors.Transparent);
            var settings = App.State.Settings;
            var btnCorner = new CornerRadius(settings.RoundButtons ? Math.Clamp(settings.ButtonsCornerRadius, 0, 18) : 0);

            foreach (var bm in App.State.Bookmarks.Where(b => b.ShowOnBar))
            {
                var row = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 5,
                    VerticalAlignment = VerticalAlignment.Center
                };
                row.Children.Add(new FontIcon
                {
                    Glyph = "\uE734",
                    FontSize = 10,
                    Foreground = (Brush)res["AuraPrimaryBrush"],
                    VerticalAlignment = VerticalAlignment.Center
                });
                if (!settings.BookmarksBarIconsOnly)
                {
                    row.Children.Add(new TextBlock
                    {
                        Text = bm.Title,
                        FontSize = 11,
                        Foreground = fg,
                        TextTrimming = TextTrimming.CharacterEllipsis,
                        MaxWidth = 140,
                        VerticalAlignment = VerticalAlignment.Center
                    });
                }

                var chip = new Border
                {
                    Child = row,
                    Tag = bm.Url,
                    Height = 22,
                    Padding = new Thickness(settings.BookmarksBarIconsOnly ? 6 : 8, 0, settings.BookmarksBarIconsOnly ? 6 : 8, 0),
                    CornerRadius = btnCorner,
                    Background = normalBg,
                    CanDrag = true,
                    AllowDrop = true
                };

                chip.PointerEntered += (_, _) => chip.Background = hoverBg;
                chip.PointerExited += (_, _) => chip.Background = normalBg;
                chip.Tapped += (_, args) =>
                {
                    args.Handled = true;
                    var tab = GetActiveTab();
                    if (tab != null) NavigateActiveOrPane(tab, bm.Url);
                };

                chip.DragStarting += (_, args) =>
                {
                    _draggingBookmarkId = bm.Id;
                    _draggingTabId = null;
                    _draggingUrl = bm.Url;
                    args.Data.RequestedOperation = DataPackageOperation.Link | DataPackageOperation.Move;
                    args.Data.Properties["AuraUrl"] = bm.Url;
                    args.Data.Properties["AuraTitle"] = bm.Title;
                    args.Data.Properties["AuraBookmarkId"] = bm.Id;
                    DispatcherQueue.TryEnqueue(() => ShowDragDropOverlay(true));
                };
                chip.DropCompleted += (_, _) =>
                {
                    _draggingBookmarkId = null;
                    _draggingUrl = null;
                    ShowDragDropOverlay(false);
                };
                chip.DragOver += (_, args) =>
                {
                    if (!string.IsNullOrEmpty(_draggingBookmarkId) && _draggingBookmarkId != bm.Id)
                    {
                        args.AcceptedOperation = DataPackageOperation.Move;
                    }
                };
                chip.Drop += (_, _) =>
                {
                    if (!string.IsNullOrEmpty(_draggingBookmarkId) && _draggingBookmarkId != bm.Id)
                    {
                        App.State.ReorderBookmark(_draggingBookmarkId, bm.Id);
                    }
                    _draggingBookmarkId = null;
                    _draggingUrl = null;
                    ShowDragDropOverlay(false);
                };

                ToolTipService.SetToolTip(chip, $"{bm.Title}\n{bm.Url}");
                var menu = new MenuFlyout();
                var openNew = new MenuFlyoutItem { Text = App.State.Loc.T("OpenInNewTab"), Icon = new FontIcon { Glyph = "\uE710" } };
                openNew.Click += (_, _) => OpenNewTab(bm.Url);
                var openSplit = new MenuFlyoutItem { Text = App.State.Loc.T("OpenInSplit"), Icon = new FontIcon { Glyph = "\uE8A9" } };
                openSplit.Click += (_, _) => OpenUrlInSplitPane(bm.Url, 1);
                var del = new MenuFlyoutItem { Text = App.State.Loc.T("Delete"), Icon = new FontIcon { Glyph = "\uE74D" } };
                del.Click += (_, _) => App.State.RemoveBookmark(bm.Id);
                menu.Items.Add(openNew);
                menu.Items.Add(openSplit);
                menu.Items.Add(new MenuFlyoutSeparator());
                menu.Items.Add(del);
                chip.ContextFlyout = menu;
                chip.RightTapped += (_, args) =>
                {
                    args.Handled = true;
                    menu.ShowAt(chip, args.GetPosition(chip));
                };

                BookmarksBarPanel.Children.Add(chip);
            }

            ApplyBookmarksFilter();
        }

        private void ContentArea_DragOver(object sender, DragEventArgs e)
        {
            if (!string.IsNullOrEmpty(_draggingUrl) || !string.IsNullOrEmpty(_draggingTabId) || e.DataView.Properties.ContainsKey("AuraUrl"))
            {
                e.AcceptedOperation = DataPackageOperation.Link | DataPackageOperation.Move;
                if (DragDropOverlay.Visibility != Visibility.Visible)
                {
                    ShowDragDropOverlay(true);
                }
            }
        }

        private void ContentArea_Drop(object sender, DragEventArgs e)
        {
            ShowDragDropOverlay(false);
            _draggingUrl = null;
            _draggingTabId = null;
            _draggingBookmarkId = null;
        }

        private void BookmarkItem_DragStarting(UIElement sender, DragStartingEventArgs args)
        {
            if (sender is FrameworkElement fe && fe.Tag is string url)
            {
                _draggingUrl = url;
                _draggingTabId = null;
                args.Data.RequestedOperation = DataPackageOperation.Link;
                args.Data.Properties["AuraUrl"] = url;
                DispatcherQueue.TryEnqueue(() => ShowDragDropOverlay(true));
            }
        }

        private void BookmarkItem_DropCompleted(UIElement sender, DropCompletedEventArgs args)
        {
            _draggingUrl = null;
            ShowDragDropOverlay(false);
        }

        private void TabBar_DragOver(object sender, DragEventArgs e)
        {
            if (!string.IsNullOrEmpty(_draggingTabId) || !string.IsNullOrEmpty(_draggingUrl) || e.DataView.Properties.ContainsKey("AuraUrl"))
            {
                e.AcceptedOperation = DataPackageOperation.Link | DataPackageOperation.Move;
            }
        }

        private void TabBar_Drop(object sender, DragEventArgs e)
        {
            ShowDragDropOverlay(false);
            var tabId = e.DataView.Properties.TryGetValue("AuraTabId", out var tidVal) && tidVal is string tid ? tid : _draggingTabId;
            var url = e.DataView.Properties.TryGetValue("AuraUrl", out var val) && val is string s ? s : _draggingUrl;
            if (!string.IsNullOrWhiteSpace(tabId) && App.State.Session.SplitMode != LayoutSplitMode.Single)
            {
                DetachTabFromSplit(tabId, url ?? string.Empty);
            }
            else if (!string.IsNullOrWhiteSpace(url) && string.IsNullOrWhiteSpace(tabId))
            {
                OpenNewTab(url);
            }
            _draggingTabId = null;
            _draggingUrl = null;
        }

        private void ShowDragDropOverlay(bool show)
        {
            if (!show)
            {
                DragDropOverlay.Visibility = Visibility.Collapsed;
                DragDropOverlay.Children.Clear();
                return;
            }

            DragDropOverlay.Children.Clear();
            DragDropOverlay.RowDefinitions.Clear();
            DragDropOverlay.ColumnDefinitions.Clear();

            var res = Application.Current.Resources;
            var loc = App.State.Loc;
            var zoneBg = (Brush)res["AuraSurfaceLowBrush"];
            var primary = (Brush)res["AuraPrimaryBrush"];
            var fg = (Brush)res["AuraOnSurfaceBrush"];

            Border MakeDropZone(string title, string glyph, Action<string?, string> onDropItem)
            {
                var zone = new Border
                {
                    Background = zoneBg,
                    BorderBrush = primary,
                    BorderThickness = new Thickness(2),
                    CornerRadius = new CornerRadius(14),
                    Opacity = 0.92,
                    AllowDrop = true,
                    Child = new StackPanel
                    {
                        VerticalAlignment = VerticalAlignment.Center,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        Spacing = 8,
                        Children =
                        {
                            new FontIcon { Glyph = glyph, FontSize = 24, Foreground = primary },
                            new TextBlock { Text = title, FontSize = 14, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = fg, TextAlignment = TextAlignment.Center }
                        }
                    }
                };
                zone.DragOver += (_, args) =>
                {
                    args.AcceptedOperation = DataPackageOperation.Link | DataPackageOperation.Move;
                    zone.Opacity = 1.0;
                };
                zone.DragLeave += (_, _) => zone.Opacity = 0.92;
                zone.Drop += (_, args) =>
                {
                    args.Handled = true;
                    var tabId = args.DataView.Properties.TryGetValue("AuraTabId", out var tVal) && tVal is string tid ? tid : _draggingTabId;
                    var url = args.DataView.Properties.TryGetValue("AuraUrl", out var v) && v is string u ? u : _draggingUrl;
                    ShowDragDropOverlay(false);
                    _draggingUrl = null;
                    _draggingTabId = null;
                    _draggingBookmarkId = null;
                    if (!string.IsNullOrWhiteSpace(url)) onDropItem(tabId, url);
                };
                return zone;
            }

            void DropIntoPane(string? tabId, string url, int paneIdx)
            {
                if (!string.IsNullOrWhiteSpace(tabId)) OpenExistingTabInSplitPane(tabId, paneIdx);
                else OpenUrlInSplitPane(url, paneIdx);
            }

            var mode = App.State.Session.SplitMode;
            if (mode == LayoutSplitMode.Grid2x2)
            {
                DragDropOverlay.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
                DragDropOverlay.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
                DragDropOverlay.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                DragDropOverlay.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                for (int i = 0; i < 4; i++)
                {
                    int paneIdx = i;
                    var z = MakeDropZone(string.Format(loc.T("DropTileLabel"), i + 1), "\uE8A9", (tid, url) => DropIntoPane(tid, url, paneIdx));
                    Grid.SetRow(z, i / 2);
                    Grid.SetColumn(z, i % 2);
                    DragDropOverlay.Children.Add(z);
                }
            }
            else
            {
                DragDropOverlay.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
                DragDropOverlay.RowDefinitions.Add(new RowDefinition { Height = new GridLength(110, GridUnitType.Pixel) });
                DragDropOverlay.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                DragDropOverlay.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                var leftZone = MakeDropZone(loc.T("DropLeftSplit"), "\uE8A9", (tid, url) => DropIntoPane(tid, url, 0));
                var rightZone = MakeDropZone(loc.T("DropRightSplit"), "\uE8A9", (tid, url) => DropIntoPane(tid, url, 1));
                var bottomAction = mode == LayoutSplitMode.Single
                    ? MakeDropZone(loc.T("DropNewTab"), "\uE710", (tid, url) => { if (!string.IsNullOrWhiteSpace(tid)) ActivateTab(tid); else OpenNewTab(url); })
                    : MakeDropZone(loc.T("DropDetachSplit"), "\uE8A7", (tid, url) => DetachTabFromSplit(tid, url));

                Grid.SetRow(leftZone, 0); Grid.SetColumn(leftZone, 0);
                Grid.SetRow(rightZone, 0); Grid.SetColumn(rightZone, 1);
                Grid.SetRow(bottomAction, 1); Grid.SetColumn(bottomAction, 0); Grid.SetColumnSpan(bottomAction, 2);

                DragDropOverlay.Children.Add(leftZone);
                DragDropOverlay.Children.Add(rightZone);
                DragDropOverlay.Children.Add(bottomAction);
            }

            DragDropOverlay.Visibility = Visibility.Visible;
        }

        private void BookmarksFilterBox_TextChanged(object sender, TextChangedEventArgs e) => ApplyBookmarksFilter();

        private void ApplyBookmarksFilter()
        {
            var q = BookmarksFilterBox.Text?.Trim() ?? string.Empty;
            DrawerBookmarksList.ItemsSource = string.IsNullOrEmpty(q)
                ? App.State.Bookmarks.ToList()
                : App.State.Bookmarks.Where(b => b.Title.Contains(q, StringComparison.OrdinalIgnoreCase) || b.Url.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        private void RenderHistoryDrawer() => ApplyHistoryFilter();

        private void HistoryFilterBox_TextChanged(object sender, TextChangedEventArgs e) => ApplyHistoryFilter();

        private void ApplyHistoryFilter()
        {
            var q = HistoryFilterBox.Text?.Trim() ?? string.Empty;
            DrawerHistoryList.ItemsSource = (string.IsNullOrEmpty(q)
                ? App.State.History
                : App.State.History.Where(h => h.Title.Contains(q, StringComparison.OrdinalIgnoreCase) || h.Url.Contains(q, StringComparison.OrdinalIgnoreCase)))
                .Take(100)
                .ToList();
        }

        private List<DownloadItemVm> BuildDownloadVms()
        {
            var openLabel = App.State.Loc.T("OpenFile");
            return App.State.Downloads.Select(d =>
            {
                string status = d.State == "InProgress" && d.TotalBytes > 0
                    ? $"{d.ReceivedBytes * 100 / d.TotalBytes}% ({d.ReceivedBytes / 1024} KB)"
                    : (d.State == "Completed" ? $"{d.ReceivedBytes / 1024} KB • OK" : d.State);
                return new DownloadItemVm
                {
                    FileName = d.FileName,
                    FilePath = d.FilePath,
                    StatusDisplay = status,
                    OpenButtonText = openLabel,
                    OpenVisibility = d.State == "Completed" && File.Exists(d.FilePath) ? Visibility.Visible : Visibility.Collapsed
                };
            }).ToList();
        }

        private void RenderDownloadsDrawer()
        {
            var list = BuildDownloadVms();
            DrawerDownloadsList.ItemsSource = list;
            FlyoutDownloadsList.ItemsSource = list;
            DownloadsFlyoutEmptyText.Visibility = list.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void DownloadsFlyout_Opening(object? sender, object e)
        {
            RenderDownloadsDrawer();
        }

        private void RenderNotesDrawer()
        {
            DrawerNotesList.ItemsSource = App.State.Notes.ToList();
        }

        private void RenderPinnedExtensions()
        {
            PinnedExtensionsPanel.ItemsSource = App.State.Extensions.Extensions
                .Where(e => e.IsPinned && e.IsEnabled)
                .Take(6)
                .Select(e => new PinnedExtensionVm
                {
                    Id = e.Id,
                    Name = e.Name,
                    Initial = string.IsNullOrWhiteSpace(e.Name) ? "E" : e.Name.Trim()[..1].ToUpperInvariant()
                })
                .ToList();
        }

        private void PinnedExtensionBtn_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string id)
            {
                if (ExtensionPopupOverlay.Visibility == Visibility.Visible && _activePopupExtensionId == id)
                {
                    ExtensionPopupOverlay.Visibility = Visibility.Collapsed;
                    _activePopupExtensionId = null;
                    return;
                }
                var ext = App.State.Extensions.Extensions.FirstOrDefault(x => x.Id == id);
                if (ext != null) OpenExtensionPopup(ext);
            }
        }

        private async void OpenExtensionPopup(InstalledExtensionMeta ext)
        {
            if (string.IsNullOrWhiteSpace(ext.PopupRelativePath) || string.IsNullOrWhiteSpace(ext.WebView2ExtensionId))
            {
                OpenNewTab("aura://extensions");
                return;
            }

            _activePopupExtensionId = ext.Id;
            ExtensionPopupTitleText.Text = ext.Name;
            ExtensionPopupOverlay.Visibility = Visibility.Visible;

            try
            {
                if (_webViewEnv != null)
                {
                    await ExtensionPopupWebView.EnsureCoreWebView2Async(_webViewEnv);
                }
                else
                {
                    await ExtensionPopupWebView.EnsureCoreWebView2Async();
                }

                var rel = ext.PopupRelativePath.TrimStart('/');
                var popupUrl = $"chrome-extension://{ext.WebView2ExtensionId}/{rel}";
                if (ExtensionPopupWebView.CoreWebView2 != null)
                {
                    ExtensionPopupWebView.CoreWebView2.Navigate(popupUrl);
                }
                else
                {
                    ExtensionPopupWebView.Source = new Uri(popupUrl);
                }
            }
            catch (Exception ex)
            {
                StatusText.Text = ex.Message;
            }
        }

        private void CloseExtensionPopup_Click(object sender, RoutedEventArgs e)
        {
            ExtensionPopupOverlay.Visibility = Visibility.Collapsed;
            _activePopupExtensionId = null;
        }

        private void RailBtn_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && Enum.TryParse<SidebarSection>(btn.Tag?.ToString(), out var section))
            {
                SetDrawer(_activeDrawer == section ? SidebarSection.None : section);
            }
        }

        private void CloseDrawerBtn_Click(object sender, RoutedEventArgs e) => SetDrawer(SidebarSection.None);

        private void SetDrawer(SidebarSection section)
        {
            _activeDrawer = section;
            SidebarDrawer.Visibility = section == SidebarSection.None ? Visibility.Collapsed : Visibility.Visible;

            DrawerBookmarks.Visibility = section == SidebarSection.Bookmarks ? Visibility.Visible : Visibility.Collapsed;
            DrawerHistory.Visibility = section == SidebarSection.History ? Visibility.Visible : Visibility.Collapsed;
            DrawerDownloads.Visibility = section == SidebarSection.Downloads ? Visibility.Visible : Visibility.Collapsed;
            DrawerNotes.Visibility = section == SidebarSection.Notes ? Visibility.Visible : Visibility.Collapsed;
            DrawerAi.Visibility = section == SidebarSection.AiAssistant && App.State.Settings.EnableAiAssistant ? Visibility.Visible : Visibility.Collapsed;

            UpdateDrawerTitle();
            UpdateRailButtonHighlight();
        }

        private void UpdateDrawerTitle()
        {
            var loc = App.State.Loc;
            DrawerTitleText.Text = _activeDrawer switch
            {
                SidebarSection.Bookmarks => loc.T("Bookmarks"),
                SidebarSection.History => loc.T("History"),
                SidebarSection.Downloads => loc.T("Downloads"),
                SidebarSection.Notes => loc.T("Notes"),
                SidebarSection.AiAssistant => loc.T("AiAssistant"),
                _ => string.Empty
            };
        }

        private void UpdateRailButtonHighlight()
        {
            var res = Application.Current.Resources;
            var activeBg = (Brush)res["AuraSecondaryContainerBrush"];
            var activeFg = (Brush)res["AuraOnSecondaryContainerBrush"];
            var normalBg = (Brush)res["AuraIconTileBrush"];
            var normalFg = (Brush)res["AuraOnSurfaceVariantBrush"];

            void StyleRail(Button btn, SidebarSection sec)
            {
                bool active = _activeDrawer == sec;
                btn.Background = active ? activeBg : normalBg;
                btn.Foreground = active ? activeFg : normalFg;
            }

            StyleRail(RailBookmarksBtn, SidebarSection.Bookmarks);
            StyleRail(RailHistoryBtn, SidebarSection.History);
            StyleRail(RailDownloadsBtn, SidebarSection.Downloads);
            StyleRail(RailNotesBtn, SidebarSection.Notes);
            StyleRail(RailAiBtn, SidebarSection.AiAssistant);
        }

        private void DrawerUrl_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string url)
            {
                var tab = GetActiveTab();
                if (tab != null) NavigateActiveOrPane(tab, url);
            }
        }

        private void DeleteBookmark_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string id) App.State.RemoveBookmark(id);
        }

        private void DrawerClearHistoryBtn_Click(object sender, RoutedEventArgs e) => App.State.ClearHistory();

        private void DrawerOpenDownloadsFolderBtn_Click(object sender, RoutedEventArgs e)
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            if (Directory.Exists(dir))
            {
                Process.Start(new ProcessStartInfo { FileName = dir, UseShellExecute = true });
            }
        }

        private void DrawerClearDownloadsBtn_Click(object sender, RoutedEventArgs e) => App.State.ClearDownloads();

        private void OpenDownloadedFile_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string path && File.Exists(path))
            {
                Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });
            }
        }

        private void SaveNoteBtn_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(NoteTitleBox.Text) && string.IsNullOrWhiteSpace(NoteContentBox.Text)) return;
            var tab = GetActiveTab();
            App.State.AddNote(NoteTitleBox.Text, NoteContentBox.Text, tab?.Url ?? string.Empty);
            NoteTitleBox.Text = string.Empty;
            NoteContentBox.Text = string.Empty;
        }

        private void DeleteNote_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string id) App.State.RemoveNote(id);
        }

        private async void AiQuickSummarizeBtn_Click(object sender, RoutedEventArgs e)
        {
            await SendAiPromptAsync(App.State.Loc.T("AiSummarizePage"));
        }

        private async void AiSendBtn_Click(object sender, RoutedEventArgs e)
        {
            var text = AiPromptBox.Text.Trim();
            if (string.IsNullOrEmpty(text)) return;
            AiPromptBox.Text = string.Empty;
            await SendAiPromptAsync(text);
        }

        private async void AiPromptBox_KeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == VirtualKey.Enter && !string.IsNullOrWhiteSpace(AiPromptBox.Text))
            {
                e.Handled = true;
                var text = AiPromptBox.Text.Trim();
                AiPromptBox.Text = string.Empty;
                await SendAiPromptAsync(text);
            }
        }

        private async System.Threading.Tasks.Task SendAiPromptAsync(string prompt)
        {
            _chatHistory.Add(new ChatMessageModel { Role = "user", Text = prompt });
            RenderAiChat();

            var tab = GetActiveTab();
            string? snippet = null;
            if (tab != null && _tabWebViews.TryGetValue(tab.Id, out var wv) && wv.CoreWebView2 != null)
            {
                try
                {
                    var raw = await wv.CoreWebView2.ExecuteScriptAsync("document.body ? document.body.innerText.slice(0, 1500) : ''");
                    snippet = System.Text.Json.JsonSerializer.Deserialize<string>(raw);
                }
                catch
                {
                }
            }

            var reply = await App.State.Ai.AskAsync(
                prompt,
                App.State.Settings,
                tab?.Title,
                tab?.Url,
                snippet,
                App.State.Loc.CurrentLanguage);

            _chatHistory.Add(new ChatMessageModel { Role = "assistant", Text = reply });
            RenderAiChat();
        }

        private void RenderAiChat()
        {
            var res = Application.Current.Resources;
            var userBrush = (Brush)res["AuraPrimaryBrush"];
            var userText = (Brush)res["AuraOnPrimaryBrush"];
            var botBrush = (Brush)res["AuraSurfaceHighBrush"];
            var botText = (Brush)res["AuraOnSurfaceBrush"];

            AiChatList.ItemsSource = _chatHistory.Select(m => new ChatMessageVm
            {
                Text = m.Text,
                BubbleBrush = m.Role == "user" ? userBrush : botBrush,
                TextBrush = m.Role == "user" ? userText : botText,
                Alignment = m.Role == "user" ? HorizontalAlignment.Right : HorizontalAlignment.Left
            }).ToList();

            DispatcherQueue.TryEnqueue(() =>
            {
                AiChatScroller.ChangeView(null, AiChatScroller.ScrollableHeight, null);
            });
        }

        private void ExtensionsToolbarBtn_Click(object sender, RoutedEventArgs e) => OpenNewTab("aura://extensions");
        private void SettingsBtn_Click(object sender, RoutedEventArgs e) => OpenNewTab("aura://settings");

        private void BuildMainMenuFlyout()
        {
            var loc = App.State.Loc;
            BrowserMainMenuFlyout.Items.Clear();

            void AddItem(string text, string glyph, Action action)
            {
                var item = new MenuFlyoutItem { Text = text, Icon = new FontIcon { Glyph = glyph } };
                item.Click += (_, _) => action();
                BrowserMainMenuFlyout.Items.Add(item);
            }

            AddItem(loc.T("NewTab"), "\uE710", () => OpenNewTab("aura://speeddial"));
            AddItem(loc.T("ReopenClosedTab"), "\uE7A7", ReopenClosedTab);
            AddItem(loc.T("Bookmarks"), "\uE728", () => SetDrawer(SidebarSection.Bookmarks));
            AddItem(loc.T("History"), "\uE81C", () => SetDrawer(SidebarSection.History));
            AddItem(loc.T("Downloads"), "\uE896", () => DownloadsFlyout.ShowAt(DownloadsToolbarBtn));
            if (App.State.Settings.EnableNotes)
            {
                AddItem(loc.T("Notes"), "\uE70B", () => SetDrawer(SidebarSection.Notes));
            }
            BrowserMainMenuFlyout.Items.Add(new MenuFlyoutSeparator());
            AddItem(loc.T("FindInPage"), "\uE721", OpenFindBar);
            AddItem(loc.T("QuickCommands"), "\uE756", ToggleQuickCommands);
            AddItem(loc.T("EditToolbar"), "\uE70F", () => OpenNewTab("aura://settings#toolbar"));
            AddItem(loc.T("NewIncognitoNote"), "\uE943", OpenDevToolsForActiveTab);
            BrowserMainMenuFlyout.Items.Add(new MenuFlyoutSeparator());
            AddItem(loc.T("ExtensionsMenu"), "\uEA86", () => OpenNewTab("aura://extensions"));
            AddItem(loc.T("SettingsMenu"), "\uE713", () => OpenNewTab("aura://settings"));
            AddItem(loc.T("CheckUpdates"), "\uE895", () => OpenNewTab("aura://settings#updates"));
        }

        private List<QuickCommandVm> BuildQuickCommands()
        {
            var loc = App.State.Loc;
            return new List<QuickCommandVm>
            {
                new() { Id = "new_tab", Label = loc.T("NewTab"), Shortcut = "Ctrl+T", Execute = () => OpenNewTab("aura://speeddial") },
                new() { Id = "reopen_tab", Label = loc.T("ReopenClosedTab"), Shortcut = "Ctrl+Shift+T", Execute = ReopenClosedTab },
                new() { Id = "split", Label = loc.T("Shortcut_TileTabs"), Shortcut = "Ctrl+F9", Execute = CycleSplitMode },
                new() { Id = "find", Label = loc.T("FindInPage"), Shortcut = "Ctrl+F", Execute = OpenFindBar },
                new() { Id = "toolbar_edit", Label = loc.T("EditToolbar"), Shortcut = "", Execute = () => OpenNewTab("aura://settings#toolbar") },
                new() { Id = "theme_toggle", Label = $"{loc.T("ThemeMode")}: Light / Dark", Shortcut = "", Execute = () =>
                    {
                        App.State.Settings.ThemeMode = App.State.Settings.ThemeMode == ThemeModeOption.Dark ? ThemeModeOption.Light : ThemeModeOption.Dark;
                        App.State.SaveSettings();
                    }
                },
                new() { Id = "ext", Label = loc.T("ExtensionsMenu"), Shortcut = "", Execute = () => OpenNewTab("aura://extensions") },
                new() { Id = "settings", Label = loc.T("SettingsMenu"), Shortcut = "", Execute = () => OpenNewTab("aura://settings") },
                new() { Id = "updates", Label = loc.T("CheckUpdates"), Shortcut = "", Execute = () => OpenNewTab("aura://settings#updates") },
                new() { Id = "devtools", Label = loc.T("NewIncognitoNote"), Shortcut = "F12", Execute = OpenDevToolsForActiveTab }
            };
        }

        private void ToggleQuickCommands()
        {
            if (QuickCommandsOverlay.Visibility == Visibility.Visible)
            {
                QuickCommandsOverlay.Visibility = Visibility.Collapsed;
                return;
            }
            QuickCommandInput.Text = string.Empty;
            QuickCommandsList.ItemsSource = BuildQuickCommands();
            QuickCommandsOverlay.Visibility = Visibility.Visible;
            QuickCommandInput.Focus(FocusState.Programmatic);
        }

        private void QuickCommandInput_TextChanged(object sender, TextChangedEventArgs e)
        {
            var q = QuickCommandInput.Text.Trim();
            var all = BuildQuickCommands();
            QuickCommandsList.ItemsSource = string.IsNullOrEmpty(q)
                ? all
                : all.Where(c => c.Label.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        private void QuickCommandInput_KeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == VirtualKey.Enter && QuickCommandsList.ItemsSource is IEnumerable<QuickCommandVm> list)
            {
                var first = list.FirstOrDefault();
                if (first != null)
                {
                    QuickCommandsOverlay.Visibility = Visibility.Collapsed;
                    first.Execute();
                }
            }
            else if (e.Key == VirtualKey.Escape)
            {
                QuickCommandsOverlay.Visibility = Visibility.Collapsed;
            }
        }

        private void QuickCommandsList_ItemClick(object sender, ItemClickEventArgs e)
        {
            if (e.ClickedItem is QuickCommandVm cmd)
            {
                QuickCommandsOverlay.Visibility = Visibility.Collapsed;
                cmd.Execute();
            }
        }

        private void CloseQuickCommandsBtn_Click(object sender, RoutedEventArgs e)
        {
            QuickCommandsOverlay.Visibility = Visibility.Collapsed;
        }
    }
}
