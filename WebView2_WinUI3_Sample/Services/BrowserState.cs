using System;
using System.Collections.Generic;
using System.Linq;
using WebView2_WinUI3_Sample.Models;

namespace WebView2_WinUI3_Sample.Services
{
    public sealed class BrowserState
    {
        public PersistenceService Persistence { get; }
        public LocalizationService Loc { get; }
        public ThemeService Theme { get; }
        public AdBlockerService AdBlocker { get; }
        public ExtensionService Extensions { get; }
        public AiAssistantService Ai { get; }
        public UpdateService Updates { get; }

        public BrowserSettings Settings { get; private set; }
        public SessionState Session { get; private set; }
        public List<BookmarkItem> Bookmarks { get; }
        public List<HistoryEntry> History { get; }
        public List<DownloadItemModel> Downloads { get; }
        public List<NoteItem> Notes { get; }
        public List<SpeedDialTile> SpeedDialTiles { get; }
        public Dictionary<string, SitePermissionRule> SitePermissions { get; }

        public event Action? SettingsChanged;
        public event Action? BookmarksChanged;
        public event Action? HistoryChanged;
        public event Action? DownloadsChanged;
        public event Action? NotesChanged;
        public event Action? SpeedDialChanged;

        public BrowserState()
        {
            Persistence = new PersistenceService();
            Loc = new LocalizationService();
            Theme = new ThemeService();
            AdBlocker = new AdBlockerService();
            Extensions = new ExtensionService(Persistence);
            Ai = new AiAssistantService();
            Updates = new UpdateService(Persistence);

            Settings = Persistence.LoadOrDefault("settings.json", () => new BrowserSettings());
            Settings.Toolbar ??= new ToolbarCustomization();
            if (Settings.Toolbar.AddressBarOrder == null || Settings.Toolbar.AddressBarOrder.Count == 0)
            {
                Settings.Toolbar.AddressBarOrder = ToolbarCustomization.DefaultAddressBarOrder();
            }
            if (Settings.Toolbar.StatusBarOrder == null || Settings.Toolbar.StatusBarOrder.Count == 0)
            {
                Settings.Toolbar.StatusBarOrder = ToolbarCustomization.DefaultStatusBarOrder();
            }
            if (Settings.Toolbar.SidebarRailOrder == null || Settings.Toolbar.SidebarRailOrder.Count == 0)
            {
                Settings.Toolbar.SidebarRailOrder = ToolbarCustomization.DefaultSidebarRailOrder();
            }
            Loc.SetLanguage(Settings.Language);

            Session = Persistence.LoadOrDefault("session.json", PersistenceService.CreateDefaultSession);
            if (Session.Workspaces.Count == 0)
            {
                Session = PersistenceService.CreateDefaultSession();
            }
            foreach (var ws in Session.Workspaces)
            {
                if (string.IsNullOrWhiteSpace(ws.IconGlyph))
                {
                    ws.IconGlyph = ws.Id == "work" ? "\uE821" : (ws.Id == "dev" ? "\uE943" : "\uE80F");
                }
                if (ws.Id == "main")
                {
                    ws.IsDefault = true;
                }
            }
            // Ensure default/main workspace is always first and non-deletable
            var defaultIdx = Session.Workspaces.FindIndex(w => w.IsDefault || w.Id == "main");
            if (defaultIdx > 0)
            {
                var def = Session.Workspaces[defaultIdx];
                def.IsDefault = true;
                Session.Workspaces.RemoveAt(defaultIdx);
                Session.Workspaces.Insert(0, def);
            }
            else if (defaultIdx == 0)
            {
                Session.Workspaces[0].IsDefault = true;
            }
            // Remove Notes from sidebar rail order if Notes are disabled
            if (!Settings.EnableNotes)
            {
                Settings.Toolbar.SidebarRailOrder.RemoveAll(x => x == "Notes");
            }
            if (string.IsNullOrEmpty(Session.ActiveWorkspaceId) || Session.Workspaces.All(w => w.Id != Session.ActiveWorkspaceId))
            {
                Session.ActiveWorkspaceId = Session.Workspaces[0].Id;
            }

            Bookmarks = Persistence.LoadOrDefault("bookmarks.json", PersistenceService.CreateDefaultBookmarks);
            History = Persistence.LoadOrDefault("history.json", () => new List<HistoryEntry>());
            Downloads = Persistence.LoadOrDefault("downloads.json", () => new List<DownloadItemModel>());
            Notes = Persistence.LoadOrDefault("notes.json", () => new List<NoteItem>());
            SpeedDialTiles = Persistence.LoadOrDefault("speeddial.json", PersistenceService.CreateDefaultSpeedDial);
            SitePermissions = Persistence.LoadOrDefault("permissions.json", () => new Dictionary<string, SitePermissionRule>(StringComparer.OrdinalIgnoreCase));
        }

        public void SaveSettings()
        {
            Loc.SetLanguage(Settings.Language);
            Persistence.Save("settings.json", Settings);
            SettingsChanged?.Invoke();
        }

        public void ResetToolbarDefaults()
        {
            Settings.Toolbar = new ToolbarCustomization();
            SaveSettings();
        }

        public void SaveSession()
        {
            Persistence.Save("session.json", Session);
        }

        public bool IsBookmarked(string? url)
        {
            if (string.IsNullOrWhiteSpace(url)) return false;
            return Bookmarks.Any(b => string.Equals(b.Url, url, StringComparison.OrdinalIgnoreCase));
        }

        public void ToggleBookmark(string title, string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return;
            var existing = Bookmarks.FirstOrDefault(b => string.Equals(b.Url, url, StringComparison.OrdinalIgnoreCase));
            if (existing != null)
            {
                Bookmarks.Remove(existing);
            }
            else
            {
                Bookmarks.Add(new BookmarkItem
                {
                    Title = string.IsNullOrWhiteSpace(title) ? url : title,
                    Url = url,
                    ShowOnBar = true
                });
            }
            Persistence.Save("bookmarks.json", Bookmarks);
            BookmarksChanged?.Invoke();
        }

        public void RemoveBookmark(string id)
        {
            Bookmarks.RemoveAll(b => b.Id == id);
            Persistence.Save("bookmarks.json", Bookmarks);
            BookmarksChanged?.Invoke();
        }

        public void ReorderBookmark(string sourceBookmarkId, string targetBookmarkId)
        {
            if (sourceBookmarkId == targetBookmarkId) return;
            var srcIdx = Bookmarks.FindIndex(b => b.Id == sourceBookmarkId);
            var dstIdx = Bookmarks.FindIndex(b => b.Id == targetBookmarkId);
            if (srcIdx < 0 || dstIdx < 0) return;

            var item = Bookmarks[srcIdx];
            Bookmarks.RemoveAt(srcIdx);
            Bookmarks.Insert(dstIdx, item);
            Persistence.Save("bookmarks.json", Bookmarks);
            BookmarksChanged?.Invoke();
        }

        public void RecordHistory(string title, string url)
        {
            if (string.IsNullOrWhiteSpace(url) || url.StartsWith("aura://", StringComparison.OrdinalIgnoreCase) || url.StartsWith("about:", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            var existing = History.FirstOrDefault(h => string.Equals(h.Url, url, StringComparison.OrdinalIgnoreCase));
            if (existing != null)
            {
                existing.Title = string.IsNullOrWhiteSpace(title) ? existing.Title : title;
                existing.VisitedUtc = DateTime.UtcNow;
                existing.VisitCount++;
                History.Remove(existing);
                History.Insert(0, existing);
            }
            else
            {
                History.Insert(0, new HistoryEntry
                {
                    Title = string.IsNullOrWhiteSpace(title) ? url : title,
                    Url = url,
                    VisitedUtc = DateTime.UtcNow,
                    VisitCount = 1
                });
                if (History.Count > 500)
                {
                    History.RemoveRange(500, History.Count - 500);
                }
            }

            Persistence.Save("history.json", History);
            HistoryChanged?.Invoke();
        }

        public void ClearHistory()
        {
            History.Clear();
            Persistence.Save("history.json", History);
            HistoryChanged?.Invoke();
        }

        public void UpsertDownload(DownloadItemModel item)
        {
            var idx = Downloads.FindIndex(d => d.Id == item.Id);
            if (idx >= 0)
            {
                Downloads[idx] = item;
            }
            else
            {
                Downloads.Insert(0, item);
                if (Downloads.Count > 100)
                {
                    Downloads.RemoveRange(100, Downloads.Count - 100);
                }
            }
            Persistence.Save("downloads.json", Downloads);
            DownloadsChanged?.Invoke();
        }

        public void ClearDownloads()
        {
            Downloads.Clear();
            Persistence.Save("downloads.json", Downloads);
            DownloadsChanged?.Invoke();
        }

        public void AddNote(string title, string content, string relatedUrl = "")
        {
            Notes.Insert(0, new NoteItem
            {
                Title = string.IsNullOrWhiteSpace(title) ? "Note" : title.Trim(),
                Content = content,
                RelatedUrl = relatedUrl,
                UpdatedUtc = DateTime.UtcNow
            });
            Persistence.Save("notes.json", Notes);
            NotesChanged?.Invoke();
        }

        public void RemoveNote(string id)
        {
            Notes.RemoveAll(n => n.Id == id);
            Persistence.Save("notes.json", Notes);
            NotesChanged?.Invoke();
        }

        public void AddSpeedDialTile(string workspaceId, string title, string url, string accentHex)
        {
            SpeedDialTiles.Add(new SpeedDialTile
            {
                WorkspaceId = workspaceId,
                Title = string.IsNullOrWhiteSpace(title) ? url : title.Trim(),
                Url = url.Trim(),
                AccentHex = string.IsNullOrWhiteSpace(accentHex) ? "#1A73E8" : accentHex
            });
            Persistence.Save("speeddial.json", SpeedDialTiles);
            SpeedDialChanged?.Invoke();
        }

        public void RemoveSpeedDialTile(string id)
        {
            SpeedDialTiles.RemoveAll(t => t.Id == id);
            Persistence.Save("speeddial.json", SpeedDialTiles);
            SpeedDialChanged?.Invoke();
        }

        public void ResetSpeedDialDefaults()
        {
            SpeedDialTiles.Clear();
            SpeedDialTiles.AddRange(PersistenceService.CreateDefaultSpeedDial());
            Persistence.Save("speeddial.json", SpeedDialTiles);
            SpeedDialChanged?.Invoke();
        }

        public SitePermissionRule GetPermissionRule(string host)
        {
            if (string.IsNullOrWhiteSpace(host))
            {
                return new SitePermissionRule();
            }
            if (!SitePermissions.TryGetValue(host, out var rule))
            {
                rule = new SitePermissionRule { Host = host };
                SitePermissions[host] = rule;
            }
            return rule;
        }

        public void SavePermissions()
        {
            Persistence.Save("permissions.json", SitePermissions);
        }

        public SearchEngineInfo GetDefaultSearchEngine()
        {
            var list = SearchEngineInfo.GetBuiltIn();
            return list.FirstOrDefault(s => s.Id == Settings.DefaultSearchEngineId) ?? list[0];
        }
    }
}
