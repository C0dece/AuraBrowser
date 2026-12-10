using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;

namespace WebView2_WinUI3_Sample.Services
{
    public sealed class UpdateReleaseInfo
    {
        public string TagName { get; set; } = string.Empty;
        public Version ParsedVersion { get; set; } = new(1, 0, 0);
        public string HtmlUrl { get; set; } = "https://github.com/C0dece/AuraBrowser/releases";
        public string DownloadZipUrl { get; set; } = string.Empty;
        public string ReleaseNotes { get; set; } = string.Empty;
        public bool IsNewer { get; set; }
    }

    public sealed class UpdateService
    {
        public const string RepoOwner = "C0dece";
        public const string RepoName = "AuraBrowser";
        public const string RepoUrl = $"https://github.com/{RepoOwner}/{RepoName}";

        private readonly PersistenceService _persistence;
        private readonly HttpClient _httpClient;

        public Version CurrentVersion
        {
            get
            {
                var v = Assembly.GetExecutingAssembly().GetName().Version;
                return v != null ? new Version(v.Major, v.Minor, Math.Max(0, v.Build)) : new Version(1, 0, 0);
            }
        }

        public UpdateService(PersistenceService persistence)
        {
            _persistence = persistence;
            _httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
            _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd($"AuraBrowser/{CurrentVersion}");
            _httpClient.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        }

        public async Task<UpdateReleaseInfo> CheckForUpdatesAsync()
        {
            var apiUrl = $"https://api.github.com/repos/{RepoOwner}/{RepoName}/releases/latest";
            using var resp = await _httpClient.GetAsync(apiUrl);
            var json = await resp.Content.ReadAsStringAsync();

            if (!resp.IsSuccessStatusCode)
            {
                throw new InvalidOperationException($"GitHub API {(int)resp.StatusCode}: {resp.ReasonPhrase}");
            }

            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            var tag = root.TryGetProperty("tag_name", out var tagEl) ? tagEl.GetString() ?? "v1.0.0" : "v1.0.0";
            var htmlUrl = root.TryGetProperty("html_url", out var htmlEl) ? htmlEl.GetString() ?? RepoUrl : RepoUrl;
            var body = root.TryGetProperty("body", out var bodyEl) ? bodyEl.GetString() ?? string.Empty : string.Empty;

            var zipUrl = string.Empty;
            if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
            {
                foreach (var asset in assets.EnumerateArray())
                {
                    var name = asset.TryGetProperty("name", out var nEl) ? nEl.GetString() ?? "" : "";
                    var dl = asset.TryGetProperty("browser_download_url", out var dlEl) ? dlEl.GetString() ?? "" : "";
                    if (name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(dl))
                    {
                        zipUrl = dl;
                        if (name.Contains("x64", StringComparison.OrdinalIgnoreCase))
                        {
                            break;
                        }
                    }
                }
            }

            var parsed = ParseTagVersion(tag);
            return new UpdateReleaseInfo
            {
                TagName = tag,
                ParsedVersion = parsed,
                HtmlUrl = htmlUrl,
                DownloadZipUrl = zipUrl,
                ReleaseNotes = body,
                IsNewer = parsed > CurrentVersion
            };
        }

        public async Task DownloadAndApplyUpdateAsync(UpdateReleaseInfo release, IProgress<double>? progress = null)
        {
            if (string.IsNullOrWhiteSpace(release.DownloadZipUrl))
            {
                throw new InvalidOperationException("В релизе на GitHub не найден ZIP-архив для автообновления.");
            }

            var zipPath = Path.Combine(_persistence.UpdatesDir, $"AuraBrowser-{release.TagName}.zip");
            var stagingDir = Path.Combine(_persistence.UpdatesDir, "staging");
            if (Directory.Exists(stagingDir))
            {
                Directory.Delete(stagingDir, recursive: true);
            }
            Directory.CreateDirectory(stagingDir);

            using (var resp = await _httpClient.GetAsync(release.DownloadZipUrl, HttpCompletionOption.ResponseHeadersRead))
            {
                resp.EnsureSuccessStatusCode();
                var total = resp.Content.Headers.ContentLength ?? -1L;
                await using var stream = await resp.Content.ReadAsStreamAsync();
                await using var fs = File.Create(zipPath);

                var buffer = new byte[81920];
                long readTotal = 0;
                int read;
                while ((read = await stream.ReadAsync(buffer)) > 0)
                {
                    await fs.WriteAsync(buffer.AsMemory(0, read));
                    readTotal += read;
                    if (total > 0)
                    {
                        progress?.Report((double)readTotal / total);
                    }
                }
            }

            ZipFile.ExtractToDirectory(zipPath, stagingDir, overwriteFiles: true);

            // Unwrap single root folder if archive was packaged inside a directory
            var sourceRoot = stagingDir;
            if (!File.Exists(Path.Combine(sourceRoot, "AuraBrowser.exe")))
            {
                var subDirs = Directory.GetDirectories(sourceRoot);
                if (subDirs.Length == 1 && File.Exists(Path.Combine(subDirs[0], "AuraBrowser.exe")))
                {
                    sourceRoot = subDirs[0];
                }
            }

            var appDir = AppContext.BaseDirectory.TrimEnd('\\');
            var exePath = Path.Combine(appDir, "AuraBrowser.exe");
            var pid = Environment.ProcessId;
            var scriptPath = Path.Combine(_persistence.UpdatesDir, "apply-update.ps1");

            var script = $@"
$ErrorActionPreference = 'SilentlyContinue'
$pidToWait = {pid}
for ($i = 0; $i -lt 60; $i++) {{
    if (-not (Get-Process -Id $pidToWait -ErrorAction SilentlyContinue)) {{ break }}
    Start-Sleep -Milliseconds 250
}}
Copy-Item -Path '{sourceRoot.Replace("'", "''")}\*' -Destination '{appDir.Replace("'", "''")}' -Recurse -Force
Start-Process -FilePath '{exePath.Replace("'", "''")}'
";
            await File.WriteAllTextAsync(scriptPath, script);

            Process.Start(new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{scriptPath}\"",
                UseShellExecute = false,
                CreateNoWindow = true
            });
        }

        private static Version ParseTagVersion(string tag)
        {
            var clean = tag.Trim().TrimStart('v', 'V');
            var dash = clean.IndexOf('-');
            if (dash > 0) clean = clean[..dash];
            return Version.TryParse(clean, out var v) ? new Version(v.Major, v.Minor, Math.Max(0, v.Build)) : new Version(1, 0, 0);
        }
    }
}
