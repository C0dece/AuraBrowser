using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using WebView2_WinUI3_Sample.Models;

namespace WebView2_WinUI3_Sample.Services
{
    public sealed class PersistenceService
    {
        private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            Converters = { new JsonStringEnumConverter() }
        };

        public string AppDataDir { get; }
        public string WebView2ProfileDir { get; }
        public string ExtensionsDir { get; }
        public string ScreenshotsDir { get; }
        public string UpdatesDir { get; }

        public PersistenceService()
        {
            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            AppDataDir = Path.Combine(localAppData, "AuraBrowser");
            WebView2ProfileDir = Path.Combine(AppDataDir, "WebView2Profile");
            ExtensionsDir = Path.Combine(AppDataDir, "Extensions");
            ScreenshotsDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "AuraBrowser");
            UpdatesDir = Path.Combine(AppDataDir, "Updates");

            Directory.CreateDirectory(AppDataDir);
            Directory.CreateDirectory(WebView2ProfileDir);
            Directory.CreateDirectory(ExtensionsDir);
            Directory.CreateDirectory(ScreenshotsDir);
            Directory.CreateDirectory(UpdatesDir);
        }

        public T LoadOrDefault<T>(string fileName, Func<T> defaultFactory)
        {
            var path = Path.Combine(AppDataDir, fileName);
            try
            {
                if (!File.Exists(path))
                {
                    var created = defaultFactory();
                    Save(fileName, created);
                    return created;
                }

                var json = File.ReadAllText(path, Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(json))
                {
                    return defaultFactory();
                }

                return JsonSerializer.Deserialize<T>(json, JsonOptions) ?? defaultFactory();
            }
            catch
            {
                return defaultFactory();
            }
        }

        public void Save<T>(string fileName, T data)
        {
            try
            {
                Directory.CreateDirectory(AppDataDir);
                var path = Path.Combine(AppDataDir, fileName);
                var tempPath = path + ".tmp";
                var json = JsonSerializer.Serialize(data, JsonOptions);
                File.WriteAllText(tempPath, json, Utf8NoBom);
                File.Move(tempPath, path, overwrite: true);
            }
            catch
            {
                // Keep UI responsive even if disk write fails transiently
            }
        }

        public static SessionState CreateDefaultSession()
        {
            var mainWs = new WorkspaceModel { Id = "main", Name = "Main", AccentHex = "#1A73E8", IconGlyph = "\uE80F", IsDefault = true };
            var workWs = new WorkspaceModel { Id = "work", Name = "Work", AccentHex = "#007B83", IconGlyph = "\uE821" };
            var devWs = new WorkspaceModel { Id = "dev", Name = "Dev", AccentHex = "#8430CE", IconGlyph = "\uE943" };

            var initialTab = new BrowserTabModel
            {
                Id = Guid.NewGuid().ToString("N"),
                WorkspaceId = mainWs.Id,
                Title = "Speed Dial",
                Url = "aura://speeddial"
            };

            return new SessionState
            {
                Workspaces = new List<WorkspaceModel> { mainWs, workWs, devWs },
                ActiveWorkspaceId = mainWs.Id,
                Tabs = new List<BrowserTabModel> { initialTab },
                ActiveTabPerWorkspace = new Dictionary<string, string> { [mainWs.Id] = initialTab.Id },
                SplitMode = LayoutSplitMode.Single
            };
        }

        public static List<BookmarkItem> CreateDefaultBookmarks() => new()
        {
            new BookmarkItem { Title = "GitHub", Url = "https://github.com", ShowOnBar = true },
            new BookmarkItem { Title = "MDN Docs", Url = "https://developer.mozilla.org", ShowOnBar = true },
            new BookmarkItem { Title = "Chrome Web Store", Url = "https://chromewebstore.google.com", ShowOnBar = true },
            new BookmarkItem { Title = "Fluent 2 UI", Url = "https://fluent2.microsoft.design", ShowOnBar = true },
            new BookmarkItem { Title = "DuckDuckGo", Url = "https://duckduckgo.com", ShowOnBar = true }
        };

        public static List<SpeedDialTile> CreateDefaultSpeedDial() => new()
        {
            new SpeedDialTile { WorkspaceId = "main", Title = "GitHub", Url = "https://github.com", AccentHex = "#24292F" },
            new SpeedDialTile { WorkspaceId = "main", Title = "Chrome Web Store", Url = "https://chromewebstore.google.com", AccentHex = "#1A73E8" },
            new SpeedDialTile { WorkspaceId = "main", Title = "MDN Web Docs", Url = "https://developer.mozilla.org", AccentHex = "#005BBF" },
            new SpeedDialTile { WorkspaceId = "main", Title = "Fluent 2 UI", Url = "https://fluent2.microsoft.design", AccentHex = "#007B83" },
            new SpeedDialTile { WorkspaceId = "main", Title = "DuckDuckGo", Url = "https://duckduckgo.com", AccentHex = "#DE5833" },
            new SpeedDialTile { WorkspaceId = "main", Title = "Настройки Aura", Url = "aura://settings", AccentHex = "#475E8C" },
            new SpeedDialTile { WorkspaceId = "main", Title = "Расширения", Url = "aura://extensions", AccentHex = "#8430CE" }
        };
    }
}
