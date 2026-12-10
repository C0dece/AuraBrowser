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

    public sealed class WorkspaceItemVm
    {
        public string Id { get; init; } = string.Empty;
        public string Name { get; init; } = string.Empty;
        public string TabCountText { get; init; } = "0";
        public SolidColorBrush DotBrush { get; init; } = new(Colors.DodgerBlue);
        public Brush CardBackground { get; init; } = new SolidColorBrush(Colors.Transparent);
        public Visibility DeleteVisibility { get; init; } = Visibility.Visible;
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

        private void RenderWorkspaceButton()
        {
            var activeWs = App.State.Session.Workspaces.FirstOrDefault(w => w.Id == App.State.Session.ActiveWorkspaceId)
                           ?? App.State.Session.Workspaces[0];
            WorkspaceNameText.Text = activeWs.Name;
            WorkspaceTabCountText.Text = GetWorkspaceTabs(activeWs.Id).Count.ToString();
            WorkspaceDot.Fill = new SolidColorBrush(ThemeService.ParseHex(activeWs.AccentHex, Color.FromArgb(255, 26, 115, 232)));

            var res = Application.Current.Resources;
            var activeBg = (Brush)res["AuraSecondaryContainerBrush"];
            var normalBg = (Brush)res["AuraSurfaceHighBrush"];

            WorkspacesListControl.ItemsSource = App.State.Session.Workspaces.Select(w => new WorkspaceItemVm
            {
                Id = w.Id,
                Name = w.Name,
                TabCountText = GetWorkspaceTabs(w.Id).Count.ToString(),
                DotBrush = new SolidColorBrush(ThemeService.ParseHex(w.AccentHex, Color.FromArgb(255, 26, 115, 232))),
                CardBackground = w.Id == activeWs.Id ? activeBg : normalBg,
                DeleteVisibility = App.State.Session.Workspaces.Count > 1 ? Visibility.Visible : Visibility.Collapsed
            }).ToList();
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
                var tabsToRemove = App.State.Session.Tabs.Where(t => t.WorkspaceId == wsId).ToList();
                foreach (var t in tabsToRemove)
                {
                    if (_tabWebViews.Remove(t.Id, out var wv))
                    {
                        try { wv.Close(); } catch { }
                    }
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

        private void AddWorkspaceBtn_Click(object sender, RoutedEventArgs e)
        {
            var name = NewWorkspaceNameBox.Text.Trim();
            if (string.IsNullOrEmpty(name)) return;

            var palette = new[] { "#1A73E8", "#007B83", "#8430CE", "#D56E0C", "#D93025" };
            var ws = new WorkspaceModel
            {
                Id = Guid.NewGuid().ToString("N"),
                Name = name,
                AccentHex = palette[App.State.Session.Workspaces.Count % palette.Length]
            };
            App.State.Session.Workspaces.Add(ws);
            App.State.Session.ActiveWorkspaceId = ws.Id;
            NewWorkspaceNameBox.Text = string.Empty;
            WorkspacesFlyout.Hide();
            RestoreActiveWorkspacePanes();
            RenderAllChrome();
        }

        private void WorkspacesFlyout_Opening(object? sender, object e)
        {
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
                .Where(t => string.IsNullOrWhiteSpace(query) ||
                            t.Title.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                            t.Url.Contains(query, StringComparison.OrdinalIgnoreCase))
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

        private void BuildSearchEngineMenu()
        {
            SearchEngineMenuFlyout.Items.Clear();
            foreach (var eng in SearchEngineInfo.GetBuiltIn())
            {
                var item = new MenuFlyoutItem { Text = eng.Name };
                item.Click += (_, _) =>
                {
                    App.State.Settings.DefaultSearchEngineId = eng.Id;
                    App.State.SaveSettings();
                    UpdateSearchEnginePill();
                };
                SearchEngineMenuFlyout.Items.Add(item);
            }
        }

        private void UpdateSearchEnginePill()
        {
            var eng = App.State.GetDefaultSearchEngine();
            SearchEnginePillText.Text = eng.Name;
            SearchEngineDot.Fill = new SolidColorBrush(ThemeService.ParseHex(eng.BadgeHex, Color.FromArgb(255, 26, 115, 232)));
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
            var fg = (Brush)Application.Current.Resources["AuraOnSurfaceBrush"];

            foreach (var bm in App.State.Bookmarks.Where(b => b.ShowOnBar))
            {
                var btn = new Button
                {
                    Content = new TextBlock { Text = bm.Title, FontSize = 11, Foreground = fg, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 140 },
                    Tag = bm.Url,
                    Height = 22,
                    Padding = new Thickness(8, 0, 8, 0),
                    CornerRadius = new CornerRadius(6),
                    Background = new SolidColorBrush(Colors.Transparent),
                    BorderThickness = new Thickness(0)
                };
                btn.Click += (s, _) =>
                {
                    if (s is Button b && b.Tag is string url)
                    {
                        var tab = GetActiveTab();
                        if (tab != null) NavigateActiveOrPane(tab, url);
                    }
                };
                ToolTipService.SetToolTip(btn, $"{bm.Title}\n{bm.Url}");
                var menu = new MenuFlyout();
                var openNew = new MenuFlyoutItem { Text = App.State.Loc.T("OpenInNewTab") };
                openNew.Click += (_, _) => OpenNewTab(bm.Url);
                var del = new MenuFlyoutItem { Text = App.State.Loc.T("Delete") };
                del.Click += (_, _) => App.State.RemoveBookmark(bm.Id);
                menu.Items.Add(openNew);
                menu.Items.Add(del);
                btn.ContextFlyout = menu;

                BookmarksBarPanel.Children.Add(btn);
            }

            ApplyBookmarksFilter();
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

        private void RenderDownloadsDrawer()
        {
            var openLabel = App.State.Loc.T("OpenFile");
            DrawerDownloadsList.ItemsSource = App.State.Downloads.Select(d =>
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
            DrawerAi.Visibility = section == SidebarSection.AiAssistant ? Visibility.Visible : Visibility.Collapsed;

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
            var normalBg = new SolidColorBrush(Colors.Transparent);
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
        private void DownloadsToolbarBtn_Click(object sender, RoutedEventArgs e) => SetDrawer(SidebarSection.Downloads);

        private void BuildMainMenuFlyout()
        {
            var loc = App.State.Loc;
            BrowserMainMenuFlyout.Items.Clear();

            void AddItem(string text, Action action)
            {
                var item = new MenuFlyoutItem { Text = text };
                item.Click += (_, _) => action();
                BrowserMainMenuFlyout.Items.Add(item);
            }

            AddItem(loc.T("NewTab"), () => OpenNewTab("aura://speeddial"));
            AddItem(loc.T("Bookmarks"), () => SetDrawer(SidebarSection.Bookmarks));
            AddItem(loc.T("History"), () => SetDrawer(SidebarSection.History));
            AddItem(loc.T("Downloads"), () => SetDrawer(SidebarSection.Downloads));
            AddItem(loc.T("Notes"), () => SetDrawer(SidebarSection.Notes));
            AddItem(loc.T("AiAssistant"), () => SetDrawer(SidebarSection.AiAssistant));
            BrowserMainMenuFlyout.Items.Add(new MenuFlyoutSeparator());
            AddItem(loc.T("FindInPage"), OpenFindBar);
            AddItem(loc.T("QuickCommands"), ToggleQuickCommands);
            AddItem(loc.T("NewIncognitoNote"), OpenDevToolsForActiveTab);
            BrowserMainMenuFlyout.Items.Add(new MenuFlyoutSeparator());
            AddItem(loc.T("ExtensionsMenu"), () => OpenNewTab("aura://extensions"));
            AddItem(loc.T("SettingsMenu"), () => OpenNewTab("aura://settings"));
            AddItem(loc.T("CheckUpdates"), () => OpenNewTab("aura://settings#updates"));
        }

        private List<QuickCommandVm> BuildQuickCommands()
        {
            var loc = App.State.Loc;
            return new List<QuickCommandVm>
            {
                new() { Id = "new_tab", Label = loc.T("NewTab"), Shortcut = "Ctrl+T", Execute = () => OpenNewTab("aura://speeddial") },
                new() { Id = "split", Label = loc.T("Shortcut_TileTabs"), Shortcut = "Ctrl+F9", Execute = CycleSplitMode },
                new() { Id = "find", Label = loc.T("FindInPage"), Shortcut = "Ctrl+F", Execute = OpenFindBar },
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
