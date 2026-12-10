using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace WebView2_WinUI3_Sample.Models
{
    public enum ThemeModeOption
    {
        Light,
        Dark,
        System
    }

    public enum WindowMaterialOption
    {
        Acrylic,
        Mica,
        Solid
    }

    public enum TabBarPositionOption
    {
        Top,
        Left,
        Bottom
    }

    public enum AdBlockerLevel
    {
        Off,
        Standard,
        Strict
    }

    public enum LayoutSplitMode
    {
        Single,
        Split,
        Grid2x2
    }

    public enum SidebarSection
    {
        None,
        Bookmarks,
        History,
        Downloads,
        Notes,
        AiAssistant
    }

    public class SearchEngineInfo
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string SearchUrlTemplate { get; set; } = string.Empty;
        public string HomeUrl { get; set; } = string.Empty;
        public string BadgeHex { get; set; } = "#DE5833";

        public static List<SearchEngineInfo> GetBuiltIn() => new()
        {
            new SearchEngineInfo
            {
                Id = "duckduckgo",
                Name = "DuckDuckGo",
                SearchUrlTemplate = "https://duckduckgo.com/?q={0}",
                HomeUrl = "https://duckduckgo.com/",
                BadgeHex = "#DE5833"
            },
            new SearchEngineInfo
            {
                Id = "google",
                Name = "Google",
                SearchUrlTemplate = "https://www.google.com/search?q={0}",
                HomeUrl = "https://www.google.com/",
                BadgeHex = "#1A73E8"
            },
            new SearchEngineInfo
            {
                Id = "yandex",
                Name = "Яндекс",
                SearchUrlTemplate = "https://ya.ru/search/?text={0}",
                HomeUrl = "https://ya.ru/",
                BadgeHex = "#FC3F1D"
            },
            new SearchEngineInfo
            {
                Id = "bing",
                Name = "Bing",
                SearchUrlTemplate = "https://www.bing.com/search?q={0}",
                HomeUrl = "https://www.bing.com/",
                BadgeHex = "#008373"
            }
        };
    }

    public class ToolbarCustomization
    {
        // Top Address Bar
        public bool ShowBackForward { get; set; } = true;
        public bool ShowHomeButton { get; set; } = true;
        public bool ShowDownloadsButton { get; set; } = true;
        public bool ShowBookmarksBar { get; set; } = true;

        // Left Sidebar Rail
        public bool ShowSidebarRail { get; set; } = true;
        public bool ShowSidebarBookmarks { get; set; } = true;
        public bool ShowSidebarHistory { get; set; } = true;
        public bool ShowSidebarDownloads { get; set; } = true;
        public bool ShowSidebarNotes { get; set; } = true;
        public bool ShowSidebarAi { get; set; } = true;

        // Bottom Status Bar
        public bool ShowStatusBar { get; set; } = true;
        public bool ShowPageTiling { get; set; } = true;
        public bool ShowScreenshotButton { get; set; } = true;
        public bool ShowZoomControls { get; set; } = true;
    }

    public class BrowserSettings
    {
        // Localization
        public string Language { get; set; } = "ru";

        // Appearance & Window
        public ThemeModeOption ThemeMode { get; set; } = ThemeModeOption.Dark;
        public WindowMaterialOption WindowMaterial { get; set; } = WindowMaterialOption.Acrylic;
        public TabBarPositionOption TabBarPosition { get; set; } = TabBarPositionOption.Top;
        public string AccentColorHex { get; set; } = "#005BBF";
        public int CornerRadius { get; set; } = 12;

        // Tabs & Workspaces
        public bool EnableWorkspacesInTabStrip { get; set; } = true;
        public bool HibernateInactiveTabs { get; set; } = true;
        public int HibernateMinutes { get; set; } = 30;
        public bool OpenNewTabNextToActive { get; set; } = true;
        public bool WarnBeforeClosingMultipleTabs { get; set; } = true;

        // Search & Omnibox
        public string DefaultSearchEngineId { get; set; } = "duckduckgo";
        public bool ShowSearchEnginePickerInOmnibox { get; set; } = true;
        public bool SuggestHistoryBookmarksTabs { get; set; } = true;
        public bool HttpsOnlyMode { get; set; } = true;
        public string HomePageUrl { get; set; } = "aura://speeddial";

        // Toolbar & Panels
        public ToolbarCustomization Toolbar { get; set; } = new();

        // Privacy & Security
        public AdBlockerLevel AdBlocker { get; set; } = AdBlockerLevel.Strict;
        public bool DnsOverHttpsEnabled { get; set; } = true;
        public string DnsOverHttpsProvider { get; set; } = "Cloudflare (1.1.1.1)";
        public bool ClearCookiesAndCacheOnExit { get; set; } = false;

        // Shortcuts & Gestures
        public bool EnableMouseGestures { get; set; } = true;

        // Extensions
        public bool DeveloperModeExtensions { get; set; } = false;
        public List<string> PinnedExtensionIds { get; set; } = new();

        // AI Assistant (optional user endpoint)
        public string AiEndpointUrl { get; set; } = "https://api.openai.com/v1/chat/completions";
        public string AiApiKey { get; set; } = string.Empty;
        public string AiModel { get; set; } = "gpt-4o-mini";

        // Updates
        public bool AutoCheckUpdates { get; set; } = true;
    }

    public class WorkspaceModel
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Name { get; set; } = "Main";
        public string AccentHex { get; set; } = "#1A73E8";
    }

    public class BrowserTabModel
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string WorkspaceId { get; set; } = "main";
        public string Title { get; set; } = "Speed Dial";
        public string Url { get; set; } = "aura://speeddial";
        public bool IsPinned { get; set; }
        public bool IsMuted { get; set; }
        public bool IsHibernated { get; set; }
        public double ZoomFactor { get; set; } = 1.0;
        public DateTime LastActiveUtc { get; set; } = DateTime.UtcNow;

        [JsonIgnore]
        public bool CanGoBack { get; set; }

        [JsonIgnore]
        public bool CanGoForward { get; set; }

        [JsonIgnore]
        public bool IsLoading { get; set; }

        [JsonIgnore]
        public bool IsSecure { get; set; } = true;

        [JsonIgnore]
        public object? FaviconSource { get; set; }

        [JsonIgnore]
        public Stack<string> InternalBackStack { get; } = new();

        [JsonIgnore]
        public Stack<string> InternalForwardStack { get; } = new();
    }

    public class SessionState
    {
        public List<WorkspaceModel> Workspaces { get; set; } = new();
        public string ActiveWorkspaceId { get; set; } = "main";
        public List<BrowserTabModel> Tabs { get; set; } = new();
        public Dictionary<string, string> ActiveTabPerWorkspace { get; set; } = new();
        public LayoutSplitMode SplitMode { get; set; } = LayoutSplitMode.Single;
    }

    public class BookmarkItem
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Title { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
        public bool ShowOnBar { get; set; } = true;
        public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    }

    public class HistoryEntry
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Title { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
        public DateTime VisitedUtc { get; set; } = DateTime.UtcNow;
        public int VisitCount { get; set; } = 1;
    }

    public class DownloadItemModel
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string FileName { get; set; } = string.Empty;
        public string FilePath { get; set; } = string.Empty;
        public string SourceUrl { get; set; } = string.Empty;
        public long TotalBytes { get; set; }
        public long ReceivedBytes { get; set; }
        public string State { get; set; } = "InProgress"; // InProgress, Completed, Interrupted
        public DateTime StartedUtc { get; set; } = DateTime.UtcNow;
    }

    public class NoteItem
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Title { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
        public string RelatedUrl { get; set; } = string.Empty;
        public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;
    }

    public class SpeedDialTile
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string WorkspaceId { get; set; } = "main";
        public string Title { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
        public string AccentHex { get; set; } = "#1A73E8";
    }

    public class SitePermissionRule
    {
        public string Host { get; set; } = string.Empty;
        public bool AllowCamera { get; set; } = false;
        public bool AllowMicrophone { get; set; } = false;
        public bool AllowLocation { get; set; } = false;
        public bool AllowNotifications { get; set; } = false;
        public bool AllowCookies { get; set; } = true;
    }

    public class InstalledExtensionMeta
    {
        public string Id { get; set; } = string.Empty;
        public string WebView2ExtensionId { get; set; } = string.Empty;
        public string StoreId { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Version { get; set; } = "1.0.0";
        public string Description { get; set; } = string.Empty;
        public string ManifestVersion { get; set; } = "MV3";
        public string FolderPath { get; set; } = string.Empty;
        public string PopupRelativePath { get; set; } = string.Empty;
        public string IconRelativePath { get; set; } = string.Empty;
        public List<string> Permissions { get; set; } = new();
        public bool IsEnabled { get; set; } = true;
        public bool IsPinned { get; set; } = false;
        public DateTime InstalledUtc { get; set; } = DateTime.UtcNow;
    }

    public class ChatMessageModel
    {
        public string Role { get; set; } = "assistant"; // user / assistant
        public string Text { get; set; } = string.Empty;
        public DateTime Timestamp { get; set; } = DateTime.Now;
    }
}
