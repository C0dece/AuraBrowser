using System;
using Microsoft.UI;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using WebView2_WinUI3_Sample.Models;
using Windows.UI;

namespace WebView2_WinUI3_Sample.Services
{
    public sealed class AuraPalette
    {
        public bool IsDark { get; init; }
        public Color Primary { get; init; }
        public Color OnPrimary { get; init; }
        public Color SecondaryContainer { get; init; }
        public Color OnSecondaryContainer { get; init; }
        public Color Background { get; init; }
        public Color SurfaceContainerLowest { get; init; }
        public Color SurfaceContainerLow { get; init; }
        public Color SurfaceContainer { get; init; }
        public Color SurfaceContainerHigh { get; init; }
        public Color SurfaceContainerHighest { get; init; }
        public Color OnSurface { get; init; }
        public Color OnSurfaceVariant { get; init; }
        public Color Outline { get; init; }
        public Color OutlineVariant { get; init; }
        public Color Error { get; init; }
        public Color Success { get; init; }
        public Color Warning { get; init; }
    }

    public sealed class ThemeService
    {
        public event Action<AuraPalette>? ThemeApplied;

        public AuraPalette CurrentPalette { get; private set; } = BuildPalette(true, "#005BBF");

        public static Color ParseHex(string hex, Color fallback)
        {
            if (string.IsNullOrWhiteSpace(hex))
            {
                return fallback;
            }
            var clean = hex.Trim().TrimStart('#');
            try
            {
                if (clean.Length == 6)
                {
                    return Color.FromArgb(
                        255,
                        Convert.ToByte(clean[..2], 16),
                        Convert.ToByte(clean[2..4], 16),
                        Convert.ToByte(clean[4..6], 16));
                }
                if (clean.Length == 8)
                {
                    return Color.FromArgb(
                        Convert.ToByte(clean[..2], 16),
                        Convert.ToByte(clean[2..4], 16),
                        Convert.ToByte(clean[4..6], 16),
                        Convert.ToByte(clean[6..8], 16));
                }
            }
            catch
            {
            }
            return fallback;
        }

        public static AuraPalette BuildPalette(bool isDark, string accentHex)
        {
            var customLightAccent = ParseHex(accentHex, Color.FromArgb(255, 0, 91, 191));
            var darkAccent = string.Equals(accentHex, "#005BBF", StringComparison.OrdinalIgnoreCase)
                ? Color.FromArgb(255, 173, 199, 255) // #ADC7FF from Aura Design System
                : Lighten(customLightAccent, 0.38);

            if (isDark)
            {
                return new AuraPalette
                {
                    IsDark = true,
                    Primary = darkAccent,
                    OnPrimary = Color.FromArgb(255, 0, 46, 104),
                    SecondaryContainer = Color.FromArgb(255, 46, 70, 115),
                    OnSecondaryContainer = Color.FromArgb(255, 158, 181, 232),
                    Background = Color.FromArgb(255, 16, 19, 26),
                    SurfaceContainerLowest = Color.FromArgb(255, 11, 14, 21),
                    SurfaceContainerLow = Color.FromArgb(255, 25, 28, 35),
                    SurfaceContainer = Color.FromArgb(255, 29, 32, 39),
                    SurfaceContainerHigh = Color.FromArgb(255, 39, 42, 49),
                    SurfaceContainerHighest = Color.FromArgb(255, 50, 53, 60),
                    OnSurface = Color.FromArgb(255, 224, 226, 236),
                    OnSurfaceVariant = Color.FromArgb(255, 193, 198, 214),
                    Outline = Color.FromArgb(255, 139, 144, 159),
                    OutlineVariant = Color.FromArgb(255, 65, 71, 84),
                    Error = Color.FromArgb(255, 255, 180, 171),
                    Success = Color.FromArgb(255, 129, 201, 149),
                    Warning = Color.FromArgb(255, 253, 214, 99)
                };
            }

            return new AuraPalette
            {
                IsDark = false,
                Primary = customLightAccent,
                OnPrimary = Colors.White,
                SecondaryContainer = Color.FromArgb(255, 178, 201, 254),
                OnSecondaryContainer = Color.FromArgb(255, 61, 84, 129),
                Background = Color.FromArgb(255, 249, 249, 255),
                SurfaceContainerLowest = Colors.White,
                SurfaceContainerLow = Color.FromArgb(255, 242, 243, 253),
                SurfaceContainer = Color.FromArgb(255, 236, 237, 247),
                SurfaceContainerHigh = Color.FromArgb(255, 230, 232, 242),
                SurfaceContainerHighest = Color.FromArgb(255, 224, 226, 236),
                OnSurface = Color.FromArgb(255, 25, 28, 35),
                OnSurfaceVariant = Color.FromArgb(255, 65, 71, 84),
                Outline = Color.FromArgb(255, 114, 119, 133),
                OutlineVariant = Color.FromArgb(255, 193, 198, 214),
                Error = Color.FromArgb(255, 186, 26, 26),
                Success = Color.FromArgb(255, 19, 115, 51),
                Warning = Color.FromArgb(255, 176, 96, 0)
            };
        }

        private static Color Lighten(Color c, double factor)
        {
            byte r = (byte)Math.Min(255, c.R + (255 - c.R) * factor);
            byte g = (byte)Math.Min(255, c.G + (255 - c.G) * factor);
            byte b = (byte)Math.Min(255, c.B + (255 - c.B) * factor);
            return Color.FromArgb(255, r, g, b);
        }

        public void ApplyToWindow(Window window, BrowserSettings settings)
        {
            var isDark = settings.ThemeMode switch
            {
                ThemeModeOption.Dark => true,
                ThemeModeOption.Light => false,
                _ => Application.Current.RequestedTheme == ApplicationTheme.Dark
            };

            if (window.Content is FrameworkElement root)
            {
                root.RequestedTheme = isDark ? ElementTheme.Dark : ElementTheme.Light;
            }

            try
            {
                window.SystemBackdrop = settings.WindowMaterial switch
                {
                    WindowMaterialOption.Acrylic => DesktopAcrylicController.IsSupported() ? new DesktopAcrylicBackdrop() : null,
                    WindowMaterialOption.Mica => MicaController.IsSupported() ? new MicaBackdrop() : null,
                    _ => null
                };
            }
            catch
            {
                window.SystemBackdrop = null;
            }

            var palette = BuildPalette(isDark, settings.AccentColorHex);
            CurrentPalette = palette;

            UpdateAppResources(palette, settings.WindowMaterial, settings.CornerRadius);
            ApplyTitleBarColors(window, palette);
            ThemeApplied?.Invoke(palette);
        }

        private static void ApplyTitleBarColors(Window window, AuraPalette palette)
        {
            if (!AppWindowTitleBar.IsCustomizationSupported())
            {
                return;
            }
            var tb = window.AppWindow.TitleBar;
            tb.ExtendsContentIntoTitleBar = true;
            tb.BackgroundColor = Colors.Transparent;
            tb.InactiveBackgroundColor = Colors.Transparent;
            tb.ButtonBackgroundColor = Colors.Transparent;
            tb.ButtonInactiveBackgroundColor = Colors.Transparent;
            tb.ButtonForegroundColor = palette.OnSurfaceVariant;
            tb.ButtonInactiveForegroundColor = palette.Outline;
            tb.ButtonHoverForegroundColor = palette.OnSurface;
            tb.ButtonHoverBackgroundColor = Color.FromArgb(30, palette.OnSurface.R, palette.OnSurface.G, palette.OnSurface.B);
            tb.ButtonPressedBackgroundColor = Color.FromArgb(45, palette.OnSurface.R, palette.OnSurface.G, palette.OnSurface.B);
        }

        private static void UpdateAppResources(AuraPalette p, WindowMaterialOption material, int cornerRadius)
        {
            var res = Application.Current.Resources;
            byte frameAlpha = material == WindowMaterialOption.Solid ? (byte)255 : (byte)170;

            SetBrush(res, "AuraPrimaryBrush", p.Primary);
            SetBrush(res, "AuraOnPrimaryBrush", p.OnPrimary);
            SetBrush(res, "AuraSecondaryContainerBrush", p.SecondaryContainer);
            SetBrush(res, "AuraOnSecondaryContainerBrush", p.OnSecondaryContainer);

            SetBrush(res, "AuraWindowFrameBrush", Color.FromArgb(frameAlpha, p.SurfaceContainer.R, p.SurfaceContainer.G, p.SurfaceContainer.B));
            SetBrush(res, "AuraTitleBarBrush", Color.FromArgb(material == WindowMaterialOption.Solid ? (byte)255 : (byte)165, p.SurfaceContainerLowest.R, p.SurfaceContainerLowest.G, p.SurfaceContainerLowest.B));
            SetBrush(res, "AuraToolbarBrush", Color.FromArgb(material == WindowMaterialOption.Solid ? (byte)255 : (byte)225, p.SurfaceContainerLow.R, p.SurfaceContainerLow.G, p.SurfaceContainerLow.B));
            SetBrush(res, "AuraTabInactiveBrush", Color.FromArgb(145, p.SurfaceContainerHigh.R, p.SurfaceContainerHigh.G, p.SurfaceContainerHigh.B));
            SetBrush(res, "AuraSurfaceLowestBrush", p.SurfaceContainerLowest);
            SetBrush(res, "AuraSurfaceLowBrush", p.SurfaceContainerLow);
            SetBrush(res, "AuraSurfaceBrush", p.SurfaceContainer);
            SetBrush(res, "AuraSurfaceHighBrush", p.SurfaceContainerHigh);
            SetBrush(res, "AuraSurfaceHighestBrush", p.SurfaceContainerHighest);
            SetBrush(res, "AuraBackgroundBrush", p.Background);

            SetBrush(res, "AuraOnSurfaceBrush", p.OnSurface);
            SetBrush(res, "AuraOnSurfaceVariantBrush", p.OnSurfaceVariant);
            SetBrush(res, "AuraOutlineBrush", p.Outline);
            SetBrush(res, "AuraOutlineVariantBrush", Color.FromArgb(140, p.OutlineVariant.R, p.OutlineVariant.G, p.OutlineVariant.B));
            SetBrush(res, "AuraErrorBrush", p.Error);
            SetBrush(res, "AuraSuccessBrush", p.Success);
            SetBrush(res, "AuraWarningBrush", p.Warning);

            res["AuraCardCornerRadius"] = new CornerRadius(Math.Clamp(cornerRadius, 4, 24));
        }

        private static void SetBrush(ResourceDictionary res, string key, Color color)
        {
            if (res.TryGetValue(key, out var existing) && existing is SolidColorBrush brush)
            {
                brush.Color = color;
            }
            else
            {
                res[key] = new SolidColorBrush(color);
            }
        }
    }
}
