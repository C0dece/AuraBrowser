using System;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.UI;

namespace WebView2_WinUI3_Sample.Services
{
    public static class SearchEngineIconFactory
    {
        public static FrameworkElement CreateIcon(string engineId, double size = 16)
        {
            var grid = new Grid
            {
                Width = size,
                Height = size,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            };

            switch (engineId)
            {
                case "google":
                    grid.Children.Add(new Border
                    {
                        CornerRadius = new CornerRadius(Math.Round(size * 0.28)),
                        Background = new SolidColorBrush(Color.FromArgb(255, 26, 115, 232)),
                        Child = new TextBlock
                        {
                            Text = "G",
                            FontSize = size * 0.68,
                            FontWeight = Microsoft.UI.Text.FontWeights.Bold,
                            Foreground = new SolidColorBrush(Colors.White),
                            HorizontalAlignment = HorizontalAlignment.Center,
                            VerticalAlignment = VerticalAlignment.Center,
                            Margin = new Thickness(0, -1, 0, 0)
                        }
                    });
                    break;

                case "yandex":
                    grid.Children.Add(new Border
                    {
                        CornerRadius = new CornerRadius(Math.Round(size * 0.28)),
                        Background = new SolidColorBrush(Color.FromArgb(255, 252, 63, 29)),
                        Child = new TextBlock
                        {
                            Text = "Я",
                            FontSize = size * 0.66,
                            FontWeight = Microsoft.UI.Text.FontWeights.Bold,
                            Foreground = new SolidColorBrush(Colors.White),
                            HorizontalAlignment = HorizontalAlignment.Center,
                            VerticalAlignment = VerticalAlignment.Center,
                            Margin = new Thickness(0, -1, 0, 0)
                        }
                    });
                    break;

                case "bing":
                    grid.Children.Add(new Border
                    {
                        CornerRadius = new CornerRadius(Math.Round(size * 0.28)),
                        Background = new SolidColorBrush(Color.FromArgb(255, 0, 131, 115)),
                        Child = new TextBlock
                        {
                            Text = "b",
                            FontSize = size * 0.72,
                            FontWeight = Microsoft.UI.Text.FontWeights.Bold,
                            Foreground = new SolidColorBrush(Colors.White),
                            HorizontalAlignment = HorizontalAlignment.Center,
                            VerticalAlignment = VerticalAlignment.Center,
                            Margin = new Thickness(0, -2, 0, 0)
                        }
                    });
                    break;

                default: // duckduckgo
                    grid.Children.Add(new Border
                    {
                        CornerRadius = new CornerRadius(Math.Round(size * 0.28)),
                        Background = new SolidColorBrush(Color.FromArgb(255, 222, 88, 51)),
                        Child = new FontIcon
                        {
                            Glyph = "\uE721",
                            FontSize = size * 0.58,
                            Foreground = new SolidColorBrush(Colors.White),
                            HorizontalAlignment = HorizontalAlignment.Center,
                            VerticalAlignment = VerticalAlignment.Center
                        }
                    });
                    break;
            }

            return grid;
        }

        public static IconElement CreateMenuFlyoutIcon(string engineId)
        {
            var color = engineId switch
            {
                "google" => Color.FromArgb(255, 66, 133, 244),
                "yandex" => Color.FromArgb(255, 252, 63, 29),
                "bing" => Color.FromArgb(255, 0, 164, 144),
                _ => Color.FromArgb(255, 222, 88, 51)
            };

            return new FontIcon
            {
                Glyph = engineId switch
                {
                    "google" => "\uE774",
                    "yandex" => "\uE8FD",
                    "bing" => "\uE909",
                    _ => "\uE721"
                },
                Foreground = new SolidColorBrush(color),
                FontSize = 14
            };
        }
    }
}
