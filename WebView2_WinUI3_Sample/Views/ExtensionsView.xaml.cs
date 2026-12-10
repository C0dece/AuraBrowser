using System;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using WebView2_WinUI3_Sample.Models;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace WebView2_WinUI3_Sample.Views
{
    public sealed class ExtensionCardVm
    {
        public string Id { get; init; } = string.Empty;
        public string Name { get; init; } = string.Empty;
        public string Initial { get; init; } = "E";
        public string VersionLine { get; init; } = string.Empty;
        public string Description { get; init; } = string.Empty;
        public string PermissionsText { get; init; } = string.Empty;
        public bool IsEnabled { get; init; }
        public string PinButtonText { get; init; } = string.Empty;
        public string PopupButtonText { get; init; } = string.Empty;
        public string RemoveButtonText { get; init; } = string.Empty;
        public Visibility PopupVisibility { get; init; } = Visibility.Collapsed;
    }

    public sealed partial class ExtensionsView : UserControl
    {
        private bool _isLoadingUi;

        public Func<IntPtr>? GetWindowHandle { get; set; }
        public event Action<string>? OpenUrlRequested;
        public event Action<InstalledExtensionMeta>? OpenExtensionPopupRequested;

        public ExtensionsView()
        {
            this.InitializeComponent();
            Loaded += (_, _) => Refresh();
            App.State.Extensions.ExtensionsChanged += () => DispatcherQueue.TryEnqueue(Refresh);
            App.State.Loc.LanguageChanged += () => DispatcherQueue.TryEnqueue(Refresh);
        }

        private void ExtensionsList_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (ExtensionsList.ItemsPanelRoot is VariableSizedWrapGrid grid)
            {
                double avail = e.NewSize.Width;
                if (avail <= 0) return;
                grid.ItemWidth = avail >= 880 ? Math.Floor(avail / 2.0) : avail;
            }
        }

        public void Refresh()
        {
            _isLoadingUi = true;
            try
            {
                var loc = App.State.Loc;
                TitleText.Text = loc.T("Extensions");
                SubtitleText.Text = loc.T("Extensions_Desc");
                DevModeLabel.Text = loc.T("DeveloperMode");
                DevModeToggle.IsOn = App.State.Settings.DeveloperModeExtensions;
                LoadUnpackedBtn.Content = loc.T("LoadUnpacked");
                InstallArchiveBtn.Content = loc.T("InstallCrxZip");
                OpenWebStoreBtn.Content = loc.T("OpenChromeWebStore");
                StoreInstallTitleText.Text = loc.T("InstallFromWebStore");
                StoreUrlOrIdBox.PlaceholderText = loc.T("StoreInputPlaceholder");
                InstallStoreBtn.Content = loc.T("InstallBtn");
                EmptyTitleText.Text = loc.T("NoExtensionsTitle");
                EmptyHintText.Text = loc.T("NoExtensionsHint");

                var exts = App.State.Extensions.Extensions;
                int activeCount = exts.Count(e => e.IsEnabled);
                SummaryText.Text = string.Format(loc.T("ExtensionsSummary"), exts.Count, activeCount);

                EmptyStatePanel.Visibility = exts.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
                ExtensionsList.ItemsSource = exts.Select(e => new ExtensionCardVm
                {
                    Id = e.Id,
                    Name = e.Name,
                    Initial = string.IsNullOrWhiteSpace(e.Name) ? "E" : e.Name.Trim()[..1].ToUpperInvariant(),
                    VersionLine = $"v{e.Version} • {e.ManifestVersion}",
                    Description = string.IsNullOrWhiteSpace(e.Description) ? "Chrome / WebView2 extension" : e.Description,
                    PermissionsText = e.Permissions.Count > 0 ? string.Join(" • ", e.Permissions) : "No special permissions",
                    IsEnabled = e.IsEnabled,
                    PinButtonText = e.IsPinned ? loc.T("PinnedToToolbar") : loc.T("PinToToolbar"),
                    PopupButtonText = loc.T("OpenPopup"),
                    RemoveButtonText = loc.T("Remove"),
                    PopupVisibility = !string.IsNullOrEmpty(e.PopupRelativePath) ? Visibility.Visible : Visibility.Collapsed
                }).ToList();
            }
            finally
            {
                _isLoadingUi = false;
            }
        }

        private void ShowStatus(string message, bool isError)
        {
            StatusBannerText.Text = message;
            StatusBannerText.Foreground = (Brush)Application.Current.Resources[isError ? "AuraErrorBrush" : "AuraSuccessBrush"];
            StatusBannerText.Visibility = Visibility.Visible;
        }

        private void DevModeToggle_Toggled(object sender, RoutedEventArgs e)
        {
            if (_isLoadingUi) return;
            App.State.Settings.DeveloperModeExtensions = DevModeToggle.IsOn;
            App.State.SaveSettings();
        }

        private async void LoadUnpackedBtn_Click(object sender, RoutedEventArgs e)
        {
            var hwnd = GetWindowHandle?.Invoke() ?? IntPtr.Zero;
            if (hwnd == IntPtr.Zero) return;

            var picker = new FolderPicker();
            picker.FileTypeFilter.Add("*");
            InitializeWithWindow.Initialize(picker, hwnd);

            var folder = await picker.PickSingleFolderAsync();
            if (folder == null) return;

            try
            {
                var meta = await App.State.Extensions.InstallUnpackedAsync(folder.Path);
                ShowStatus(App.State.Loc.T("ExtInstallSuccess") + meta.Name, isError: false);
            }
            catch (Exception ex)
            {
                ShowStatus(App.State.Loc.T("ExtInstallFailed") + ex.Message, isError: true);
            }
        }

        private async void InstallArchiveBtn_Click(object sender, RoutedEventArgs e)
        {
            var hwnd = GetWindowHandle?.Invoke() ?? IntPtr.Zero;
            if (hwnd == IntPtr.Zero) return;

            var picker = new FileOpenPicker();
            picker.FileTypeFilter.Add(".crx");
            picker.FileTypeFilter.Add(".zip");
            InitializeWithWindow.Initialize(picker, hwnd);

            var file = await picker.PickSingleFileAsync();
            if (file == null) return;

            try
            {
                var meta = await App.State.Extensions.InstallFromArchiveAsync(file.Path);
                ShowStatus(App.State.Loc.T("ExtInstallSuccess") + meta.Name, isError: false);
            }
            catch (Exception ex)
            {
                ShowStatus(App.State.Loc.T("ExtInstallFailed") + ex.Message, isError: true);
            }
        }

        private void OpenWebStoreBtn_Click(object sender, RoutedEventArgs e)
        {
            OpenUrlRequested?.Invoke("https://chromewebstore.google.com/");
        }

        private async void InstallStoreBtn_Click(object sender, RoutedEventArgs e)
        {
            await InstallStoreItemAsync(StoreUrlOrIdBox.Text);
        }

        private async void QuickInstallPreset_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string id)
            {
                await InstallStoreItemAsync(id);
            }
        }

        private async System.Threading.Tasks.Task InstallStoreItemAsync(string urlOrId)
        {
            if (string.IsNullOrWhiteSpace(urlOrId)) return;
            InstallStoreBtn.IsEnabled = false;
            try
            {
                var meta = await App.State.Extensions.InstallFromChromeWebStoreAsync(urlOrId);
                StoreUrlOrIdBox.Text = string.Empty;
                ShowStatus(App.State.Loc.T("ExtInstallSuccess") + meta.Name, isError: false);
            }
            catch (Exception ex)
            {
                ShowStatus(App.State.Loc.T("ExtInstallFailed") + ex.Message, isError: true);
            }
            finally
            {
                InstallStoreBtn.IsEnabled = true;
            }
        }

        private async void ExtensionEnabled_Toggled(object sender, RoutedEventArgs e)
        {
            if (_isLoadingUi) return;
            if (sender is ToggleSwitch ts && ts.Tag is string id)
            {
                var current = App.State.Extensions.Extensions.FirstOrDefault(x => x.Id == id);
                if (current == null || current.IsEnabled == ts.IsOn)
                {
                    return;
                }
                await App.State.Extensions.SetEnabledAsync(id, ts.IsOn);
            }
        }

        private void PinExtension_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string id)
            {
                var ext = App.State.Extensions.Extensions.FirstOrDefault(x => x.Id == id);
                if (ext != null)
                {
                    App.State.Extensions.SetPinned(id, !ext.IsPinned);
                }
            }
        }

        private void OpenPopup_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string id)
            {
                var ext = App.State.Extensions.Extensions.FirstOrDefault(x => x.Id == id);
                if (ext != null)
                {
                    OpenExtensionPopupRequested?.Invoke(ext);
                }
            }
        }

        private async void RemoveExtension_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string id)
            {
                await App.State.Extensions.RemoveAsync(id);
            }
        }
    }
}
