using System;
using System.Collections.Generic;
using Microsoft.UI;
using Microsoft.UI.Composition;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using WebView2_WinUI3_Sample.Models;
using Windows.UI;
using Windows.UI.ViewManagement;
using WinRT;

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

    public sealed class ThemePresetInfo
    {
        public string Id { get; init; } = string.Empty;
        public string NameRu { get; init; } = string.Empty;
        public string NameEn { get; init; } = string.Empty;
        public ThemeModeOption Mode { get; init; }
        public WindowMaterialOption Material { get; init; }
        public string AccentHex { get; init; } = "#005BBF";
        public string BackgroundHex { get; init; } = string.Empty;
        public string SurfaceHex { get; init; } = string.Empty;
        public string TextHex { get; init; } = string.Empty;
        public string HighlightHex { get; init; } = string.Empty;
        public int PanelOpacityPercent { get; init; } = 78;
        public int BlurTintPercent { get; init; } = 55;
        public int CornerRadius { get; init; } = 12;
        public bool AdaptToWindows { get; init; }
        public bool AccentHeader { get; init; }
    }

    internal sealed class ConfigurableAcrylicBackdrop : SystemBackdrop
    {
        private DesktopAcrylicController? _controller;
        private SystemBackdropConfiguration? _config;
        private Color _tintColor;
        private Color _fallbackColor;
        private float _tintOpacity;
        private float _luminosityOpacity;

        public ConfigurableAcrylicBackdrop(Color tintColor, Color fallbackColor, float tintOpacity, float luminosityOpacity)
        {
            _tintColor = tintColor;
            _fallbackColor = fallbackColor;
            _tintOpacity = tintOpacity;
            _luminosityOpacity = luminosityOpacity;
        }

        public void UpdateProperties(Color tintColor, Color fallbackColor, float tintOpacity, float luminosityOpacity)
        {
            _tintColor = tintColor;
            _fallbackColor = fallbackColor;
            _tintOpacity = tintOpacity;
            _luminosityOpacity = luminosityOpacity;
            if (_controller != null)
            {
                _controller.TintColor = _tintColor;
                _controller.FallbackColor = _fallbackColor;
                _controller.TintOpacity = _tintOpacity;
                _controller.LuminosityOpacity = _luminosityOpacity;
            }
        }

        protected override void OnTargetConnected(ICompositionSupportsSystemBackdrop connectedTarget, XamlRoot xamlRoot)
        {
            base.OnTargetConnected(connectedTarget, xamlRoot);
            _controller = new DesktopAcrylicController
            {
                TintColor = _tintColor,
                FallbackColor = _fallbackColor,
                TintOpacity = _tintOpacity,
                LuminosityOpacity = _luminosityOpacity
            };
            _config = GetDefaultSystemBackdropConfiguration(connectedTarget, xamlRoot);
            _controller.SetSystemBackdropConfiguration(_config);
            _controller.AddSystemBackdropTarget(connectedTarget);
        }

        protected override void OnDefaultSystemBackdropConfigurationChanged(ICompositionSupportsSystemBackdrop target, XamlRoot xamlRoot)
        {
            if (target == null || xamlRoot == null) return;
            try
            {
                base.OnDefaultSystemBackdropConfigurationChanged(target, xamlRoot);
                if (_controller != null)
                {
                    _config = GetDefaultSystemBackdropConfiguration(target, xamlRoot);
                    _controller.SetSystemBackdropConfiguration(_config);
                }
            }
            catch
            {
            }
        }

        protected override void OnTargetDisconnected(ICompositionSupportsSystemBackdrop disconnectedTarget)
        {
            base.OnTargetDisconnected(disconnectedTarget);
            _controller?.Dispose();
            _controller = null;
            _config = null;
        }
    }

    public sealed class ThemeService
    {
        private readonly UISettings _uiSettings = new();
        private ConfigurableAcrylicBackdrop? _customAcrylicBackdrop;
        private WindowMaterialOption? _appliedMaterial;
        private bool _appliedDark;

        public event Action<AuraPalette>? ThemeApplied;
        public event Action? WindowsColorValuesChanged;

        public AuraPalette CurrentPalette { get; private set; } = BuildPalette(true, "#005BBF");

        public ThemeService()
        {
            try
            {
                _uiSettings.ColorValuesChanged += (_, _) => WindowsColorValuesChanged?.Invoke();
            }
            catch
            {
            }
        }

        public static List<ThemePresetInfo> GetPresets() => new()
        {
            new ThemePresetInfo
            {
                Id = "aura_default", NameRu = "Aura Классика", NameEn = "Aura Default",
                Mode = ThemeModeOption.Dark, Material = WindowMaterialOption.AcrylicClear,
                AccentHex = "#005BBF", PanelOpacityPercent = 82, BlurTintPercent = 58, CornerRadius = 12,
                AdaptToWindows = false, AccentHeader = false
            },
            new ThemePresetInfo
            {
                Id = "windows_adaptive", NameRu = "Адаптивная Windows", NameEn = "Windows Adaptive",
                Mode = ThemeModeOption.System, Material = WindowMaterialOption.AcrylicClear,
                AccentHex = "#005BBF", PanelOpacityPercent = 72, BlurTintPercent = 42, CornerRadius = 10,
                AdaptToWindows = true, AccentHeader = true
            },
            new ThemePresetInfo
            {
                Id = "aura_glass", NameRu = "Прозрачное стекло", NameEn = "Clear Glass",
                Mode = ThemeModeOption.Dark, Material = WindowMaterialOption.AcrylicClear,
                AccentHex = "#0078D4", PanelOpacityPercent = 42, BlurTintPercent = 24, CornerRadius = 10,
                AdaptToWindows = true, AccentHeader = true
            },
            new ThemePresetInfo
            {
                Id = "midnight_neon", NameRu = "Ночной неон", NameEn = "Midnight Neon",
                Mode = ThemeModeOption.Dark, Material = WindowMaterialOption.Acrylic,
                AccentHex = "#8430CE", BackgroundHex = "#0D0B16", SurfaceHex = "#181429", HighlightHex = "#A855F7",
                PanelOpacityPercent = 84, BlurTintPercent = 65, CornerRadius = 14,
                AdaptToWindows = false, AccentHeader = true
            },
            new ThemePresetInfo
            {
                Id = "obsidian_sharp", NameRu = "Строгий 0px", NameEn = "Sharp 0px",
                Mode = ThemeModeOption.Dark, Material = WindowMaterialOption.MicaAlt,
                AccentHex = "#007B83", BackgroundHex = "#111317", SurfaceHex = "#1B1E24",
                PanelOpacityPercent = 94, BlurTintPercent = 80, CornerRadius = 0,
                AdaptToWindows = false, AccentHeader = false
            },
            new ThemePresetInfo
            {
                Id = "daylight_clean", NameRu = "Светлый шёлк", NameEn = "Daylight Silk",
                Mode = ThemeModeOption.Light, Material = WindowMaterialOption.AcrylicClear,
                AccentHex = "#005BBF", PanelOpacityPercent = 78, BlurTintPercent = 45, CornerRadius = 12,
                AdaptToWindows = false, AccentHeader = false
            }
        };

        public Color GetWindowsAccentColor()
        {
            try
            {
                return _uiSettings.GetColorValue(UIColorType.Accent);
            }
            catch
            {
                return Color.FromArgb(255, 0, 120, 212);
            }
        }

        public bool IsWindowsDarkMode()
        {
            try
            {
                var bg = _uiSettings.GetColorValue(UIColorType.Background);
                return (bg.R + bg.G + bg.B) < 384;
            }
            catch
            {
                return Application.Current.RequestedTheme == ApplicationTheme.Dark;
            }
        }

        public static string ToHex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

        public static Color ParseHex(string? hex, Color fallback)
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

        public static AuraPalette BuildPalette(bool isDark, string accentHex, BrowserSettings? settings = null, Color? windowsAccent = null)
        {
            bool adapt = settings?.AdaptToWindowsColors == true;
            var baseAccent = adapt && windowsAccent.HasValue
                ? windowsAccent.Value
                : ParseHex(accentHex, Color.FromArgb(255, 0, 91, 191));

            var customHighlight = !string.IsNullOrWhiteSpace(settings?.CustomHighlightHex)
                ? ParseHex(settings!.CustomHighlightHex, baseAccent)
                : baseAccent;

            Color darkAccent;
            if (!adapt && string.Equals(accentHex, "#005BBF", StringComparison.OrdinalIgnoreCase) && string.IsNullOrWhiteSpace(settings?.CustomHighlightHex))
            {
                darkAccent = Color.FromArgb(255, 173, 199, 255);
            }
            else
            {
                darkAccent = Lighten(customHighlight, 0.34);
            }

            Color primary = isDark ? darkAccent : customHighlight;
            Color onPrimary = RelativeLuminance(primary) > 0.45 ? Color.FromArgb(255, 16, 20, 28) : Colors.White;

            if (isDark)
            {
                var bgDefault = Color.FromArgb(255, 16, 19, 26);
                var bg = ParseHex(settings?.CustomBackgroundHex, adapt ? Blend(bgDefault, baseAccent, 0.10) : bgDefault);

                var surfDefault = Color.FromArgb(255, 29, 32, 39);
                var surf = ParseHex(settings?.CustomSurfaceHex, adapt ? Blend(surfDefault, baseAccent, 0.14) : surfDefault);

                var onSurf = ParseHex(settings?.CustomTextHex, Color.FromArgb(255, 224, 226, 236));
                var onSurfVar = Blend(onSurf, surf, 0.28);

                var secContainer = Blend(surf, baseAccent, 0.36);
                var onSecContainer = Lighten(baseAccent, 0.62);

                return new AuraPalette
                {
                    IsDark = true,
                    Primary = primary,
                    OnPrimary = onPrimary,
                    SecondaryContainer = secContainer,
                    OnSecondaryContainer = onSecContainer,
                    Background = bg,
                    SurfaceContainerLowest = Darken(surf, 0.38),
                    SurfaceContainerLow = Darken(surf, 0.14),
                    SurfaceContainer = surf,
                    SurfaceContainerHigh = Lighten(surf, 0.08),
                    SurfaceContainerHighest = Lighten(surf, 0.16),
                    OnSurface = onSurf,
                    OnSurfaceVariant = onSurfVar,
                    Outline = Blend(onSurf, surf, 0.45),
                    OutlineVariant = Lighten(surf, 0.22),
                    Error = Color.FromArgb(255, 255, 180, 171),
                    Success = Color.FromArgb(255, 129, 201, 149),
                    Warning = Color.FromArgb(255, 253, 214, 99)
                };
            }

            var lightBgDefault = Color.FromArgb(255, 249, 249, 255);
            var lightBg = ParseHex(settings?.CustomBackgroundHex, adapt ? Blend(lightBgDefault, baseAccent, 0.06) : lightBgDefault);

            var lightSurfDefault = Color.FromArgb(255, 236, 237, 247);
            var lightSurf = ParseHex(settings?.CustomSurfaceHex, adapt ? Blend(lightSurfDefault, baseAccent, 0.09) : lightSurfDefault);

            var lightText = ParseHex(settings?.CustomTextHex, Color.FromArgb(255, 25, 28, 35));
            var lightTextVar = Blend(lightText, lightSurf, 0.26);

            return new AuraPalette
            {
                IsDark = false,
                Primary = primary,
                OnPrimary = onPrimary,
                SecondaryContainer = Blend(Colors.White, baseAccent, 0.24),
                OnSecondaryContainer = Darken(baseAccent, 0.32),
                Background = lightBg,
                SurfaceContainerLowest = Lighten(lightSurf, 0.88),
                SurfaceContainerLow = Lighten(lightSurf, 0.35),
                SurfaceContainer = lightSurf,
                SurfaceContainerHigh = Darken(lightSurf, 0.04),
                SurfaceContainerHighest = Darken(lightSurf, 0.09),
                OnSurface = lightText,
                OnSurfaceVariant = lightTextVar,
                Outline = Blend(lightText, lightSurf, 0.45),
                OutlineVariant = Darken(lightSurf, 0.18),
                Error = Color.FromArgb(255, 186, 26, 26),
                Success = Color.FromArgb(255, 19, 115, 51),
                Warning = Color.FromArgb(255, 176, 96, 0)
            };
        }

        private static double RelativeLuminance(Color c) =>
            (0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B) / 255.0;

        public static Color Blend(Color a, Color b, double weightB)
        {
            double t = Math.Clamp(weightB, 0, 1);
            return Color.FromArgb(
                255,
                (byte)Math.Round(a.R * (1 - t) + b.R * t),
                (byte)Math.Round(a.G * (1 - t) + b.G * t),
                (byte)Math.Round(a.B * (1 - t) + b.B * t));
        }

        private static Color Lighten(Color c, double factor)
        {
            double f = Math.Clamp(factor, 0, 1);
            return Color.FromArgb(
                255,
                (byte)Math.Min(255, c.R + (255 - c.R) * f),
                (byte)Math.Min(255, c.G + (255 - c.G) * f),
                (byte)Math.Min(255, c.B + (255 - c.B) * f));
        }

        private static Color Darken(Color c, double factor)
        {
            double f = 1.0 - Math.Clamp(factor, 0, 1);
            return Color.FromArgb(
                255,
                (byte)(c.R * f),
                (byte)(c.G * f),
                (byte)(c.B * f));
        }

        public void ApplyToWindow(Window window, BrowserSettings settings)
        {
            var isDark = settings.ThemeMode switch
            {
                ThemeModeOption.Dark => true,
                ThemeModeOption.Light => false,
                _ => IsWindowsDarkMode()
            };

            if (window.Content is FrameworkElement root)
            {
                root.RequestedTheme = isDark ? ElementTheme.Dark : ElementTheme.Light;
            }

            var winAccent = GetWindowsAccentColor();
            var palette = BuildPalette(isDark, settings.AccentColorHex, settings, winAccent);
            CurrentPalette = palette;

            ApplyBackdrop(window, settings, palette, isDark);
            UpdateAppResources(palette, settings);
            ApplyTitleBarColors(window, palette);
            ThemeApplied?.Invoke(palette);
        }

        private void ApplyBackdrop(Window window, BrowserSettings settings, AuraPalette palette, bool isDark)
        {
            try
            {
                var customTint = !string.IsNullOrWhiteSpace(settings.GlassTintColorHex)
                    ? ParseHex(settings.GlassTintColorHex, palette.SurfaceContainer)
                    : palette.SurfaceContainer;

                var tintBase = settings.AccentActiveTabAndHeader
                    ? Blend(customTint, palette.Primary, 0.30)
                    : customTint;

                float tintOp = (float)Math.Clamp(settings.BlurTintPercent / 100.0 * 0.88, 0.0, 0.88);
                // Higher BlurIntensityPercent => lower luminosity opacity => more real desktop background blur shows through
                float lumOp = (float)Math.Clamp(1.0 - (settings.BlurIntensityPercent / 100.0 * 0.88), 0.06, 0.94);

                if (settings.WindowMaterial == WindowMaterialOption.AcrylicClear)
                {
                    if (_customAcrylicBackdrop != null && _appliedMaterial == WindowMaterialOption.AcrylicClear && _appliedDark == isDark)
                    {
                        _customAcrylicBackdrop.UpdateProperties(tintBase, palette.SurfaceContainer, tintOp, lumOp);
                    }
                    else
                    {
                        _customAcrylicBackdrop = new ConfigurableAcrylicBackdrop(tintBase, palette.SurfaceContainer, tintOp, lumOp);
                        window.SystemBackdrop = _customAcrylicBackdrop;
                    }
                }
                else
                {
                    _customAcrylicBackdrop = null;
                    window.SystemBackdrop = settings.WindowMaterial switch
                    {
                        WindowMaterialOption.Acrylic => DesktopAcrylicController.IsSupported() ? new DesktopAcrylicBackdrop() : null,
                        WindowMaterialOption.Mica => MicaController.IsSupported() ? new MicaBackdrop { Kind = MicaKind.Base } : null,
                        WindowMaterialOption.MicaAlt => MicaController.IsSupported() ? new MicaBackdrop { Kind = MicaKind.BaseAlt } : null,
                        _ => null
                    };
                }

                _appliedMaterial = settings.WindowMaterial;
                _appliedDark = isDark;
            }
            catch
            {
                window.SystemBackdrop = null;
            }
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
            tb.ButtonHoverBackgroundColor = Color.FromArgb(36, palette.OnSurface.R, palette.OnSurface.G, palette.OnSurface.B);
            tb.ButtonPressedBackgroundColor = Color.FromArgb(54, palette.OnSurface.R, palette.OnSurface.G, palette.OnSurface.B);
        }

        private static void UpdateAppResources(AuraPalette p, BrowserSettings settings)
        {
            var res = Application.Current.Resources;
            bool isSolid = settings.WindowMaterial == WindowMaterialOption.Solid || !settings.TransparentPanels;
            double opacityFactor = isSolid ? 1.0 : Math.Clamp(settings.PanelOpacityPercent / 100.0, 0.0, 1.0);

            byte frameAlpha = isSolid ? (byte)255 : (byte)Math.Round(255 * opacityFactor * 0.40);
            byte titleAlpha = isSolid ? (byte)255 : (byte)Math.Round(255 * opacityFactor * 0.65);
            byte toolbarAlpha = isSolid ? (byte)255 : (byte)Math.Round(255 * opacityFactor * 0.78);
            byte drawerAlpha = isSolid ? (byte)255 : (byte)Math.Clamp(Math.Round(255 * (0.25 + opacityFactor * 0.72)), 40, 255);
            byte bgAlpha = isSolid ? (byte)255 : (byte)Math.Clamp(Math.Round(255 * (0.38 + opacityFactor * 0.60)), 80, 255);
            byte inactiveTabAlpha = isSolid ? (byte)220 : (byte)Math.Clamp(Math.Round(45 + 150 * opacityFactor), 35, 220);

            var customGlassTint = !string.IsNullOrWhiteSpace(settings.GlassTintColorHex)
                ? ParseHex(settings.GlassTintColorHex, p.SurfaceContainer)
                : p.SurfaceContainer;
            double tintWeight = Math.Clamp(settings.BlurTintPercent / 100.0 * 0.55, 0.0, 0.55);

            var baseHeader = string.IsNullOrWhiteSpace(settings.GlassTintColorHex)
                ? p.SurfaceContainerLowest
                : Blend(p.SurfaceContainerLowest, customGlassTint, tintWeight + 0.2);
            var baseToolbar = string.IsNullOrWhiteSpace(settings.GlassTintColorHex)
                ? p.SurfaceContainerLow
                : Blend(p.SurfaceContainerLow, customGlassTint, tintWeight + 0.15);

            var headerTint = settings.AccentActiveTabAndHeader
                ? Blend(baseHeader, p.Primary, 0.24)
                : baseHeader;
            var toolbarTint = settings.AccentActiveTabAndHeader
                ? Blend(baseToolbar, p.Primary, 0.14)
                : baseToolbar;

            byte omniboxAlpha = (!isSolid && settings.TransparentOmnibox)
                ? (byte)Math.Clamp(Math.Round(toolbarAlpha * 0.82), 28, 230)
                : (byte)255;

            var iconTileBase = !string.IsNullOrWhiteSpace(settings.IconTileBackgroundHex)
                ? ParseHex(settings.IconTileBackgroundHex, p.SurfaceContainerHigh)
                : p.SurfaceContainerHigh;
            byte iconTileAlpha = (byte)Math.Round(255 * Math.Clamp(settings.IconTileOpacityPercent / 100.0, 0.0, 1.0));

            SetBrush(res, "AuraPrimaryBrush", p.Primary);
            SetBrush(res, "AuraOnPrimaryBrush", p.OnPrimary);
            SetBrush(res, "AuraSecondaryContainerBrush", p.SecondaryContainer);
            SetBrush(res, "AuraOnSecondaryContainerBrush", p.OnSecondaryContainer);

            SetBrush(res, "AuraWindowFrameBrush", Color.FromArgb(frameAlpha, customGlassTint.R, customGlassTint.G, customGlassTint.B));
            SetBrush(res, "AuraTitleBarBrush", Color.FromArgb(titleAlpha, headerTint.R, headerTint.G, headerTint.B));
            SetBrush(res, "AuraToolbarBrush", Color.FromArgb(toolbarAlpha, toolbarTint.R, toolbarTint.G, toolbarTint.B));
            SetBrush(res, "AuraOmniboxBgBrush", Color.FromArgb(omniboxAlpha, p.SurfaceContainerLowest.R, p.SurfaceContainerLowest.G, p.SurfaceContainerLowest.B));
            SetBrush(res, "AuraTabInactiveBrush", Color.FromArgb(inactiveTabAlpha, p.SurfaceContainerHigh.R, p.SurfaceContainerHigh.G, p.SurfaceContainerHigh.B));
            SetBrush(res, "AuraIconTileBrush", Color.FromArgb(iconTileAlpha, iconTileBase.R, iconTileBase.G, iconTileBase.B));
            SetBrush(res, "AuraSurfaceLowestBrush", p.SurfaceContainerLowest);
            SetBrush(res, "AuraSurfaceLowBrush", Color.FromArgb(drawerAlpha, p.SurfaceContainerLow.R, p.SurfaceContainerLow.G, p.SurfaceContainerLow.B));
            byte flyoutAlpha = isSolid ? (byte)255 : (byte)Math.Clamp(Math.Round(255 * (0.72 + opacityFactor * 0.25)), 185, 250);
            SetBrush(res, "AuraFlyoutBgBrush", Color.FromArgb(flyoutAlpha, p.SurfaceContainerLow.R, p.SurfaceContainerLow.G, p.SurfaceContainerLow.B));
            SetBrush(res, "AuraSurfaceBrush", p.SurfaceContainer);
            SetBrush(res, "AuraSurfaceHighBrush", p.SurfaceContainerHigh);
            SetBrush(res, "AuraSurfaceHighestBrush", p.SurfaceContainerHighest);
            SetBrush(res, "AuraBackgroundBrush", Color.FromArgb(bgAlpha, p.Background.R, p.Background.G, p.Background.B));

            SetBrush(res, "AuraOnSurfaceBrush", p.OnSurface);
            SetBrush(res, "AuraOnSurfaceVariantBrush", p.OnSurfaceVariant);
            SetBrush(res, "AuraOutlineBrush", p.Outline);
            SetBrush(res, "AuraOutlineVariantBrush", Color.FromArgb(isSolid ? (byte)165 : (byte)95, p.OutlineVariant.R, p.OutlineVariant.G, p.OutlineVariant.B));
            SetBrush(res, "AuraErrorBrush", p.Error);
            SetBrush(res, "AuraSuccessBrush", p.Success);
            SetBrush(res, "AuraWarningBrush", p.Warning);

            res["AuraCardCornerRadius"] = new CornerRadius(settings.RoundPopupsAndCards ? Math.Clamp(settings.CardsCornerRadius, 0, 24) : 0);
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
