using System;
using System.Collections.Generic;
using WebView2_WinUI3_Sample.Models;

namespace WebView2_WinUI3_Sample.Services
{
    public sealed class AdBlockerService
    {
        private static readonly HashSet<string> StandardBlockedHosts = new(StringComparer.OrdinalIgnoreCase)
        {
            "doubleclick.net",
            "googlesyndication.com",
            "googleadservices.com",
            "googletagmanager.com",
            "google-analytics.com",
            "analytics.google.com",
            "adservice.google.com",
            "facebook.net",
            "connect.facebook.net",
            "mc.yandex.ru",
            "an.yandex.ru",
            "adfox.ru",
            "ads.twitter.com",
            "adnxs.com",
            "taboola.com",
            "outbrain.com",
            "scorecardresearch.com",
            "hotjar.com",
            "mixpanel.com"
        };

        private static readonly HashSet<string> StrictExtraHosts = new(StringComparer.OrdinalIgnoreCase)
        {
            "criteo.com",
            "pubmatic.com",
            "rubiconproject.com",
            "openx.net",
            "casalemedia.com",
            "quantserve.com",
            "sentry.io",
            "segment.io",
            "amplitude.com",
            "clarity.ms",
            "bing.com", // only bat.bing.com checked via suffix/exact below
            "bat.bing.com",
            "tiktok.com",
            "ads.tiktok.com",
            "pixel.wp.com"
        };

        public int TotalBlockedCount { get; private set; }
        public event Action<int>? BlockedCountChanged;

        public bool ShouldBlock(string uriString, AdBlockerLevel level)
        {
            if (level == AdBlockerLevel.Off || string.IsNullOrWhiteSpace(uriString))
            {
                return false;
            }

            if (!Uri.TryCreate(uriString, UriKind.Absolute, out var uri))
            {
                return false;
            }

            if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            {
                return false;
            }

            var host = uri.Host;
            if (MatchesHostList(host, StandardBlockedHosts))
            {
                TotalBlockedCount++;
                BlockedCountChanged?.Invoke(TotalBlockedCount);
                return true;
            }

            if (level == AdBlockerLevel.Strict)
            {
                if (host.Equals("bat.bing.com", StringComparison.OrdinalIgnoreCase) ||
                    host.Equals("ads.tiktok.com", StringComparison.OrdinalIgnoreCase) ||
                    (MatchesHostList(host, StrictExtraHosts) && !host.EndsWith("bing.com", StringComparison.OrdinalIgnoreCase) && !host.EndsWith("tiktok.com", StringComparison.OrdinalIgnoreCase)))
                {
                    TotalBlockedCount++;
                    BlockedCountChanged?.Invoke(TotalBlockedCount);
                    return true;
                }
            }

            return false;
        }

        private static bool MatchesHostList(string host, HashSet<string> list)
        {
            foreach (var blocked in list)
            {
                if (host.Equals(blocked, StringComparison.OrdinalIgnoreCase) ||
                    host.EndsWith("." + blocked, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
