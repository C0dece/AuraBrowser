using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;
using WebView2_WinUI3_Sample.Models;

namespace WebView2_WinUI3_Sample.Services
{
    public sealed class ExtensionService
    {
        private readonly PersistenceService _persistence;
        private readonly HttpClient _httpClient;
        private readonly List<InstalledExtensionMeta> _extensions;
        private CoreWebView2Profile? _attachedProfile;
        private bool _profileLoaded;

        public event Action? ExtensionsChanged;

        public IReadOnlyList<InstalledExtensionMeta> Extensions => _extensions;
        public Func<Task<CoreWebView2Profile?>>? ProfileInitializer { get; set; }

        public ExtensionService(PersistenceService persistence)
        {
            _persistence = persistence;
            _httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(45) };
            _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36 Edg/131.0.0.0");
            _extensions = _persistence.LoadOrDefault("extensions_meta.json", () => new List<InstalledExtensionMeta>());
            if (_extensions.RemoveAll(e => string.IsNullOrWhiteSpace(e.FolderPath) || IsBuiltInEdgeExtension(e.Name)) > 0)
            {
                SaveMetadata();
            }
        }

        private static bool IsBuiltInEdgeExtension(string? name)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            return name.Equals("Microsoft Clipboard Extension", StringComparison.OrdinalIgnoreCase) ||
                   name.Equals("Microsoft Edge PDF Viewer", StringComparison.OrdinalIgnoreCase) ||
                   name.StartsWith("Microsoft Edge ", StringComparison.OrdinalIgnoreCase);
        }

        private async Task<CoreWebView2Profile?> EnsureProfileAttachedAsync()
        {
            if (_attachedProfile != null)
            {
                return _attachedProfile;
            }
            if (ProfileInitializer != null)
            {
                var prof = await ProfileInitializer();
                if (prof != null)
                {
                    await AttachProfileAsync(prof);
                }
            }
            return _attachedProfile;
        }

        public async Task AttachProfileAsync(CoreWebView2Profile profile)
        {
            _attachedProfile = profile;
            if (_profileLoaded)
            {
                return;
            }
            _profileLoaded = true;

            try
            {
                var existing = await profile.GetBrowserExtensionsAsync();
                var existingByName = existing.ToDictionary(e => e.Name, e => e, StringComparer.OrdinalIgnoreCase);

                foreach (var meta in _extensions.ToList())
                {
                    if (!Directory.Exists(meta.FolderPath))
                    {
                        continue;
                    }

                    CoreWebView2BrowserExtension? loaded = null;
                    if (!string.IsNullOrEmpty(meta.WebView2ExtensionId))
                    {
                        loaded = existing.FirstOrDefault(e => e.Id == meta.WebView2ExtensionId);
                    }
                    if (loaded == null && existingByName.TryGetValue(meta.Name, out var byName))
                    {
                        loaded = byName;
                    }

                    if (loaded == null)
                    {
                        try
                        {
                            loaded = await profile.AddBrowserExtensionAsync(meta.FolderPath);
                        }
                        catch
                        {
                            continue;
                        }
                    }

                    meta.WebView2ExtensionId = loaded.Id;
                    if (loaded.IsEnabled != meta.IsEnabled)
                    {
                        try
                        {
                            await loaded.EnableAsync(meta.IsEnabled);
                        }
                        catch
                        {
                        }
                    }
                }

                // Skip built-in Microsoft Edge system extensions (PDF Viewer, Clipboard, etc.)
                foreach (var ext in existing)
                {
                    if (IsBuiltInEdgeExtension(ext.Name))
                    {
                        continue;
                    }
                    if (_extensions.All(m => m.WebView2ExtensionId != ext.Id && !string.Equals(m.Name, ext.Name, StringComparison.OrdinalIgnoreCase)))
                    {
                        _extensions.Add(new InstalledExtensionMeta
                        {
                            Id = ext.Id,
                            WebView2ExtensionId = ext.Id,
                            Name = ext.Name,
                            Version = "1.0",
                            Description = "Loaded in WebView2 profile",
                            ManifestVersion = "MV3",
                            IsEnabled = ext.IsEnabled
                        });
                    }
                }

                SaveMetadata();
                ExtensionsChanged?.Invoke();
            }
            catch
            {
            }
        }

        public async Task<InstalledExtensionMeta> InstallFromChromeWebStoreAsync(string urlOrId)
        {
            var storeId = ExtractChromeStoreId(urlOrId);
            if (string.IsNullOrEmpty(storeId))
            {
                throw new InvalidOperationException("Не удалось распознать ID расширения Chrome Web Store (ожидается 32-символьный ID или URL магазина).");
            }

            bool isEdgeStore = urlOrId.Contains("microsoftedge.microsoft.com", StringComparison.OrdinalIgnoreCase);
            var downloadUrl = isEdgeStore
                ? $"https://edge.microsoft.com/extensionwebstorebase/v1/crx?response=redirect&prod=chromiumcrx&prodchannel=&x=id%3D{storeId}%26installsource%3Dondemand%26uc"
                : $"https://clients2.google.com/service/update2/crx?response=redirect&os=win&arch=x64&os_arch=x86_64&nacl_arch=x86-64&prod=chromecrx&prodchannel=&prodversion=131.0.6778.205&lang=en-US&acceptformat=crx2,crx3&x=id%3D{storeId}%26installsource%3Dondemand%26uc";

            using var resp = await _httpClient.GetAsync(downloadUrl);
            if (!resp.IsSuccessStatusCode || resp.StatusCode == System.Net.HttpStatusCode.NoContent)
            {
                throw new InvalidOperationException($"Магазин расширений вернул HTTP {(int)resp.StatusCode} ({resp.ReasonPhrase}).");
            }

            var crxBytes = await resp.Content.ReadAsByteArrayAsync();
            if (crxBytes.Length < 64)
            {
                throw new InvalidOperationException("Магазин расширений вернул пустой пакет (204 No Content). Проверьте ID расширения.");
            }

            var tempCrx = Path.Combine(_persistence.UpdatesDir, $"{storeId}.crx");
            await File.WriteAllBytesAsync(tempCrx, crxBytes);

            try
            {
                return await InstallFromArchiveAsync(tempCrx, storeId);
            }
            finally
            {
                try { File.Delete(tempCrx); } catch { }
            }
        }

        public async Task<InstalledExtensionMeta> InstallFromArchiveAsync(string archivePath, string? storeId = null)
        {
            if (!File.Exists(archivePath))
            {
                throw new FileNotFoundException("Файл расширения не найден.", archivePath);
            }

            var bytes = await File.ReadAllBytesAsync(archivePath);
            var zipStart = FindZipOffset(bytes);
            if (zipStart < 0)
            {
                throw new InvalidOperationException("Файл не содержит корректного ZIP/CRX-архива (сигнатура PK не найдена).");
            }

            var folderName = !string.IsNullOrEmpty(storeId)
                ? storeId
                : Path.GetFileNameWithoutExtension(archivePath) + "_" + DateTime.UtcNow.ToString("yyyyMMddHHmmss");
            foreach (var invalid in Path.GetInvalidFileNameChars())
            {
                folderName = folderName.Replace(invalid, '_');
            }

            var targetDir = Path.Combine(_persistence.ExtensionsDir, folderName);
            if (Directory.Exists(targetDir))
            {
                Directory.Delete(targetDir, recursive: true);
            }
            Directory.CreateDirectory(targetDir);

            using (var ms = new MemoryStream(bytes, zipStart, bytes.Length - zipStart))
            using (var archive = new ZipArchive(ms, ZipArchiveMode.Read))
            {
                archive.ExtractToDirectory(targetDir, overwriteFiles: true);
            }

            // If archive contained a single top-level folder with manifest.json inside, unwrap it
            if (!File.Exists(Path.Combine(targetDir, "manifest.json")))
            {
                var subDirs = Directory.GetDirectories(targetDir);
                if (subDirs.Length == 1 && File.Exists(Path.Combine(subDirs[0], "manifest.json")))
                {
                    targetDir = subDirs[0];
                }
            }

            return await InstallUnpackedAsync(targetDir, copyToAppData: false, storeId: storeId);
        }

        public async Task<InstalledExtensionMeta> InstallUnpackedAsync(string sourceFolder, bool copyToAppData = true, string? storeId = null)
        {
            var manifestPath = Path.Combine(sourceFolder, "manifest.json");
            if (!File.Exists(manifestPath))
            {
                throw new InvalidOperationException("В выбранной папке отсутствует файл manifest.json.");
            }

            var meta = ParseManifest(manifestPath, sourceFolder, storeId);

            var destFolder = sourceFolder;
            if (copyToAppData)
            {
                var safeName = !string.IsNullOrEmpty(storeId) ? storeId : $"unpacked_{Guid.NewGuid():N}";
                destFolder = Path.Combine(_persistence.ExtensionsDir, safeName);
                CopyDirectory(sourceFolder, destFolder);
                meta.FolderPath = destFolder;
            }

            var profile = await EnsureProfileAttachedAsync();
            if (profile == null)
            {
                throw new InvalidOperationException("Не удалось инициализировать профиль WebView2.");
            }

            var loaded = await profile.AddBrowserExtensionAsync(destFolder);
            meta.WebView2ExtensionId = loaded.Id;
            meta.Id = !string.IsNullOrEmpty(meta.StoreId) ? meta.StoreId : loaded.Id;
            if (!string.IsNullOrWhiteSpace(loaded.Name) && meta.Name.StartsWith("__MSG_", StringComparison.Ordinal))
            {
                meta.Name = loaded.Name;
            }
            meta.IsEnabled = loaded.IsEnabled;

            var existingIndex = _extensions.FindIndex(e =>
                (!string.IsNullOrEmpty(meta.StoreId) && e.StoreId == meta.StoreId) ||
                e.WebView2ExtensionId == meta.WebView2ExtensionId);
            if (existingIndex >= 0)
            {
                meta.IsPinned = _extensions[existingIndex].IsPinned;
                _extensions[existingIndex] = meta;
            }
            else
            {
                _extensions.Add(meta);
            }

            SaveMetadata();
            ExtensionsChanged?.Invoke();
            return meta;
        }

        public async Task SetEnabledAsync(string id, bool enabled)
        {
            var meta = _extensions.FirstOrDefault(e => e.Id == id || e.WebView2ExtensionId == id);
            if (meta == null)
            {
                return;
            }

            if (_attachedProfile != null && !string.IsNullOrEmpty(meta.WebView2ExtensionId))
            {
                var list = await _attachedProfile.GetBrowserExtensionsAsync();
                var ext = list.FirstOrDefault(e => e.Id == meta.WebView2ExtensionId);
                if (ext != null)
                {
                    await ext.EnableAsync(enabled);
                }
            }

            meta.IsEnabled = enabled;
            SaveMetadata();
            ExtensionsChanged?.Invoke();
        }

        public void SetPinned(string id, bool pinned)
        {
            var meta = _extensions.FirstOrDefault(e => e.Id == id || e.WebView2ExtensionId == id);
            if (meta == null)
            {
                return;
            }

            meta.IsPinned = pinned;
            SaveMetadata();
            ExtensionsChanged?.Invoke();
        }

        public async Task RemoveAsync(string id)
        {
            var meta = _extensions.FirstOrDefault(e => e.Id == id || e.WebView2ExtensionId == id);
            if (meta == null)
            {
                return;
            }

            if (_attachedProfile != null && !string.IsNullOrEmpty(meta.WebView2ExtensionId))
            {
                try
                {
                    var list = await _attachedProfile.GetBrowserExtensionsAsync();
                    var ext = list.FirstOrDefault(e => e.Id == meta.WebView2ExtensionId);
                    if (ext != null)
                    {
                        await ext.RemoveAsync();
                    }
                }
                catch
                {
                }
            }

            _extensions.Remove(meta);
            SaveMetadata();

            if (!string.IsNullOrEmpty(meta.FolderPath) &&
                meta.FolderPath.StartsWith(_persistence.ExtensionsDir, StringComparison.OrdinalIgnoreCase) &&
                Directory.Exists(meta.FolderPath))
            {
                try { Directory.Delete(meta.FolderPath, recursive: true); } catch { }
            }

            ExtensionsChanged?.Invoke();
        }

        public static string? ExtractChromeStoreId(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
            {
                return null;
            }

            var trimmed = input.Trim();
            if (Regex.IsMatch(trimmed, "^[a-p]{32}$", RegexOptions.IgnoreCase))
            {
                return trimmed.ToLowerInvariant();
            }

            var match = Regex.Match(trimmed, @"/([a-p]{32})(?:[/?#]|$)", RegexOptions.IgnoreCase);
            if (match.Success)
            {
                return match.Groups[1].Value.ToLowerInvariant();
            }

            return null;
        }

        private static int FindZipOffset(byte[] data)
        {
            // Standard ZIP starts with PK\x03\x04
            if (data.Length >= 4 && data[0] == 0x50 && data[1] == 0x4B && data[2] == 0x03 && data[3] == 0x04)
            {
                return 0;
            }

            // CRX header starts with "Cr24"
            if (data.Length >= 16 && data[0] == 0x43 && data[1] == 0x72 && data[2] == 0x32 && data[3] == 0x34)
            {
                uint version = BitConverter.ToUInt32(data, 4);
                if (version == 2)
                {
                    uint pubKeyLen = BitConverter.ToUInt32(data, 8);
                    uint sigLen = BitConverter.ToUInt32(data, 12);
                    int offset = 16 + (int)pubKeyLen + (int)sigLen;
                    if (offset < data.Length)
                    {
                        return offset;
                    }
                }
                else if (version == 3)
                {
                    uint headerSize = BitConverter.ToUInt32(data, 8);
                    int offset = 12 + (int)headerSize;
                    if (offset < data.Length)
                    {
                        return offset;
                    }
                }
            }

            // Fallback scan for first PK\x03\x04
            for (int i = 0; i < Math.Min(data.Length - 4, 65536); i++)
            {
                if (data[i] == 0x50 && data[i + 1] == 0x4B && data[i + 2] == 0x03 && data[i + 3] == 0x04)
                {
                    return i;
                }
            }

            return -1;
        }

        private static InstalledExtensionMeta ParseManifest(string manifestPath, string folderPath, string? storeId)
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(manifestPath));
            var root = doc.RootElement;

            var name = root.TryGetProperty("name", out var n) ? n.GetString() ?? "Extension" : "Extension";
            var version = root.TryGetProperty("version", out var v) ? v.GetString() ?? "1.0" : "1.0";
            var description = root.TryGetProperty("description", out var d) ? d.GetString() ?? string.Empty : string.Empty;
            var mv = root.TryGetProperty("manifest_version", out var m) && m.TryGetInt32(out var mvInt) ? $"MV{mvInt}" : "MV3";

            if (name.StartsWith("__MSG_", StringComparison.Ordinal) || description.StartsWith("__MSG_", StringComparison.Ordinal))
            {
                var localized = TryLoadLocalizedMessages(folderPath, root);
                if (name.StartsWith("__MSG_", StringComparison.Ordinal))
                {
                    var key = name.Trim('_').Replace("MSG_", "", StringComparison.Ordinal);
                    if (localized.TryGetValue(key, out var val)) name = val;
                }
                if (description.StartsWith("__MSG_", StringComparison.Ordinal))
                {
                    var key = description.Trim('_').Replace("MSG_", "", StringComparison.Ordinal);
                    if (localized.TryGetValue(key, out var val)) description = val;
                }
            }

            var perms = new List<string>();
            if (root.TryGetProperty("permissions", out var permsEl) && permsEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var p in permsEl.EnumerateArray())
                {
                    var ps = p.GetString();
                    if (!string.IsNullOrWhiteSpace(ps)) perms.Add(ps);
                }
            }

            var popupPath = string.Empty;
            if (root.TryGetProperty("action", out var actionEl) && actionEl.TryGetProperty("default_popup", out var popEl))
            {
                popupPath = popEl.GetString() ?? string.Empty;
            }
            else if (root.TryGetProperty("browser_action", out var baEl) && baEl.TryGetProperty("default_popup", out var popEl2))
            {
                popupPath = popEl2.GetString() ?? string.Empty;
            }

            var iconPath = string.Empty;
            if (root.TryGetProperty("icons", out var iconsEl) && iconsEl.ValueKind == JsonValueKind.Object)
            {
                foreach (var size in new[] { "128", "64", "48", "32", "16" })
                {
                    if (iconsEl.TryGetProperty(size, out var ic))
                    {
                        iconPath = ic.GetString() ?? string.Empty;
                        break;
                    }
                }
            }

            return new InstalledExtensionMeta
            {
                Id = storeId ?? Guid.NewGuid().ToString("N"),
                StoreId = storeId ?? string.Empty,
                Name = name,
                Version = version,
                Description = description,
                ManifestVersion = mv,
                FolderPath = folderPath,
                PopupRelativePath = popupPath,
                IconRelativePath = iconPath,
                Permissions = perms.Take(6).ToList(),
                IsEnabled = true
            };
        }

        private static Dictionary<string, string> TryLoadLocalizedMessages(string folderPath, JsonElement manifestRoot)
        {
            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var defaultLocale = manifestRoot.TryGetProperty("default_locale", out var dl) ? dl.GetString() : "en";
            var candidates = new[] { "ru", defaultLocale ?? "en", "en", "en_US" };
            foreach (var loc in candidates)
            {
                var msgFile = Path.Combine(folderPath, "_locales", loc, "messages.json");
                if (!File.Exists(msgFile)) continue;
                try
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(msgFile));
                    foreach (var prop in doc.RootElement.EnumerateObject())
                    {
                        if (prop.Value.TryGetProperty("message", out var msg))
                        {
                            dict[prop.Name] = msg.GetString() ?? string.Empty;
                        }
                    }
                    return dict;
                }
                catch
                {
                }
            }
            return dict;
        }

        private static void CopyDirectory(string sourceDir, string destDir)
        {
            Directory.CreateDirectory(destDir);
            foreach (var file in Directory.GetFiles(sourceDir))
            {
                File.Copy(file, Path.Combine(destDir, Path.GetFileName(file)), overwrite: true);
            }
            foreach (var dir in Directory.GetDirectories(sourceDir))
            {
                CopyDirectory(dir, Path.Combine(destDir, Path.GetFileName(dir)));
            }
        }

        private void SaveMetadata()
        {
            _persistence.Save("extensions_meta.json", _extensions);
        }
    }
}
