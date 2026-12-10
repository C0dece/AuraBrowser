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
        public Visibility UrlVisibility { get; init; } = Visibility.Visible;
        public CornerRadius CardCornerRadius { get; init; } = new(12);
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
            var s = App.State.Settings;
            int omniboxR = s.RoundOmnibox ? Math.Clamp(s.OmniboxCornerRadius, 0, 24) : 0;
            int btnR = s.RoundButtons ? Math.Clamp(s.ButtonsCornerRadius, 0, 20) : 0;
            int cardR = s.RoundPopupsAndCards ? Math.Clamp(s.CardsCornerRadius, 0, 24) : 0;

            SpeedDialSearchBorder.CornerRadius = new CornerRadius(omniboxR);
            SpeedDialSearchBorder.Visibility = s.SpeedDialShowSearch ? Visibility.Visible : Visibility.Collapsed;
            AddTileBtn.CornerRadius = new CornerRadius(btnR);
            CustomizeToolbarBtn.CornerRadius = new CornerRadius(btnR);
            AddTilePanel.CornerRadius = new CornerRadius(cardR);

            if (!string.IsNullOrWhiteSpace(s.SpeedDialBackgroundHex))
            {
                SpeedDialRootControl.Background = new SolidColorBrush(
                    ThemeService.ParseHex(s.SpeedDialBackgroundHex, Color.FromArgb(255, 28, 28, 32)));
            }
            else if (Application.Current.Resources.TryGetValue("AuraBackgroundBrush", out var bgRes) && bgRes is Brush bgBrush)
            {
                SpeedDialRootControl.Background = bgBrush;
            }

            TitleText.Text = loc.T("SpeedDialTitle");
            AddTileBtnText.Text = loc.T("AddTile");
            CustomizeBtnText.Text = loc.T("Settings_SpeedDial");
            SearchBox.PlaceholderText = loc.T("SearchPlaceholder");
            EngineBadgeText.Text = App.State.GetDefaultSearchEngine().Name;
            NewTileTitleBox.Header = loc.T("TitleLabel");
            NewTileUrlBox.Header = loc.T("UrlLabel");
            SaveTileBtn.Content = loc.T("Save");
            CancelTileBtn.Content = loc.T("Cancel");

            var activeWsId = App.State.Session.ActiveWorkspaceId;
            var activeWs = App.State.Session.Workspaces.FirstOrDefault(w => w.Id == activeWsId);
            WorkspaceSubtitleText.Visibility = s.SpeedDialShowWorkspaceLabel ? Visibility.Visible : Visibility.Collapsed;
            WorkspaceSubtitleText.Text = activeWs != null ? $"{loc.T("WorkspaceSingular")}: {activeWs.Name}" : string.Empty;

            ApplyTileSizeToGrid();

            var tiles = App.State.SpeedDialTiles
                .Where(t => string.IsNullOrEmpty(t.WorkspaceId) || t.WorkspaceId == activeWsId)
                .ToList();
            if (tiles.Count == 0)
            {
                tiles = App.State.SpeedDialTiles.ToList();
            }

            var urlVis = s.SpeedDialShowUrls ? Visibility.Visible : Visibility.Collapsed;
            var tileRadius = new CornerRadius(cardR);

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
                    BadgeBrush = new SolidColorBrush(ThemeService.ParseHex(t.AccentHex, Color.FromArgb(255, 26, 115, 232))),
                    UrlVisibility = urlVis,
                    CardCornerRadius = tileRadius
                };
            }).ToList();
        }

        private void TilesGrid_Loaded(object sender, RoutedEventArgs e)
        {
            ApplyTileSizeToGrid();
        }

        private void ApplyTileSizeToGrid()
        {
            if (TilesGrid.ItemsPanelRoot is VariableSizedWrapGrid vGrid)
            {
                switch (App.State.Settings.SpeedDialTileSize)
                {
                    case "Small":
                        vGrid.ItemWidth = 148;
                        vGrid.ItemHeight = 96;
                        break;
                    case "Large":
                        vGrid.ItemWidth = 224;
                        vGrid.ItemHeight = 144;
                        break;
                    default:
                        vGrid.ItemWidth = 184;
                        vGrid.ItemHeight = 120;
                        break;
                }
            }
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
            NavigateRequested?.Invoke("aura://settings#speeddial");
        }
    }
}
