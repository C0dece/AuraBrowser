using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using WebView2_WinUI3_Sample.Services;
using Windows.System;
using Windows.UI;

namespace WebView2_WinUI3_Sample.Views
{
    public sealed class SpeedDialTileVm
    {
        public string Id { get; init; } = string.Empty;
        public string Title { get; init; } = string.Empty;
        public string Url { get; init; } = string.Empty;
        public string HostDisplay { get; init; } = string.Empty;
        public string Initial { get; init; } = "A";
        public SolidColorBrush BadgeBrush { get; init; } = new(Color.FromArgb(255, 26, 115, 232));
    }

    public sealed partial class SpeedDialView : UserControl
    {
        public event Action<string>? NavigateRequested;

        public SpeedDialView()
        {
            this.InitializeComponent();
            Loaded += (_, _) => Refresh();
            App.State.SpeedDialChanged += Refresh;
            App.State.SettingsChanged += Refresh;
            App.State.Loc.LanguageChanged += Refresh;
        }

        public void Refresh()
        {
            var loc = App.State.Loc;
            int r = Math.Clamp(App.State.Settings.CornerRadius, 0, 20);
            SpeedDialSearchBorder.CornerRadius = new CornerRadius(r == 0 ? 0 : Math.Min(22, r + 6));
            AddTileBtn.CornerRadius = new CornerRadius(r == 0 ? 0 : Math.Min(12, r));
            CustomizeToolbarBtn.CornerRadius = new CornerRadius(r == 0 ? 0 : Math.Min(12, r));
            AddTilePanel.CornerRadius = new CornerRadius(r);

            TitleText.Text = loc.T("SpeedDialTitle");
            AddTileBtnText.Text = loc.T("AddTile");
            CustomizeBtnText.Text = loc.T("CustomizeToolbar");
            SearchBox.PlaceholderText = loc.T("SearchPlaceholder");
            EngineBadgeText.Text = App.State.GetDefaultSearchEngine().Name;
            NewTileTitleBox.Header = loc.T("TitleLabel");
            NewTileUrlBox.Header = loc.T("UrlLabel");
            SaveTileBtn.Content = loc.T("Save");
            CancelTileBtn.Content = loc.T("Cancel");

            var activeWsId = App.State.Session.ActiveWorkspaceId;
            var activeWs = App.State.Session.Workspaces.FirstOrDefault(w => w.Id == activeWsId);
            WorkspaceSubtitleText.Text = activeWs != null ? $"{loc.T("WorkspaceSingular")}: {activeWs.Name}" : string.Empty;

            var tiles = App.State.SpeedDialTiles
                .Where(t => string.IsNullOrEmpty(t.WorkspaceId) || t.WorkspaceId == activeWsId)
                .ToList();
            if (tiles.Count == 0)
            {
                tiles = App.State.SpeedDialTiles.ToList();
            }

            TilesGrid.ItemsSource = tiles.Select(t =>
            {
                var host = t.Url.StartsWith("aura://", StringComparison.OrdinalIgnoreCase)
                    ? t.Url
                    : (Uri.TryCreate(t.Url, UriKind.Absolute, out var u) ? u.Host : t.Url);
                if (string.IsNullOrEmpty(host)) host = t.Url;
                var initial = string.IsNullOrWhiteSpace(t.Title) ? "A" : t.Title.Trim()[..1].ToUpperInvariant();
                return new SpeedDialTileVm
                {
                    Id = t.Id,
                    Title = t.Title,
                    Url = t.Url,
                    HostDisplay = host,
                    Initial = initial,
                    BadgeBrush = new SolidColorBrush(ThemeService.ParseHex(t.AccentHex, Color.FromArgb(255, 26, 115, 232)))
                };
            }).ToList();
        }

        private void SearchBox_KeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == VirtualKey.Enter && !string.IsNullOrWhiteSpace(SearchBox.Text))
            {
                var query = SearchBox.Text.Trim();
                SearchBox.Text = string.Empty;
                NavigateRequested?.Invoke(query);
            }
        }

        private void AddTileBtn_Click(object sender, RoutedEventArgs e)
        {
            AddTilePanel.Visibility = AddTilePanel.Visibility == Visibility.Visible
                ? Visibility.Collapsed
                : Visibility.Visible;
        }

        private void SaveTileBtn_Click(object sender, RoutedEventArgs e)
        {
            var url = NewTileUrlBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(url))
            {
                return;
            }
            if (!url.Contains("://", StringComparison.Ordinal))
            {
                url = "https://" + url;
            }

            var title = string.IsNullOrWhiteSpace(NewTileTitleBox.Text) ? url : NewTileTitleBox.Text.Trim();
            App.State.AddSpeedDialTile(App.State.Session.ActiveWorkspaceId, title, url, "#1A73E8");
            NewTileTitleBox.Text = string.Empty;
            NewTileUrlBox.Text = string.Empty;
            AddTilePanel.Visibility = Visibility.Collapsed;
        }

        private void CancelTileBtn_Click(object sender, RoutedEventArgs e)
        {
            AddTilePanel.Visibility = Visibility.Collapsed;
        }

        private void DeleteTileBtn_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string id)
            {
                App.State.RemoveSpeedDialTile(id);
            }
        }

        private void TileClick_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string url)
            {
                NavigateRequested?.Invoke(url);
            }
        }

        private void CustomizeToolbarBtn_Click(object sender, RoutedEventArgs e)
        {
            NavigateRequested?.Invoke("aura://settings#toolbar");
        }
    }
}
