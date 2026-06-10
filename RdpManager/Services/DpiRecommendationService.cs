using RdpManager.Models;

namespace RdpManager.Services;

public sealed class DpiRecommendationService
{
    public DpiProfile Recommend(ServerOsFamily osFamily, int localWidth, int localHeight, int localScalePercent, DpiPreference preference)
    {
        return osFamily switch
        {
            ServerOsFamily.Legacy2008R2 => RecommendLegacy(localWidth, localHeight, preference),
            ServerOsFamily.Transitional2012 => RecommendTransitional(localScalePercent, preference),
            ServerOsFamily.Modern2016Plus => RecommendModern(localWidth, localHeight, localScalePercent, preference),
            _ => RecommendUnknown(localWidth, localHeight, localScalePercent, preference)
        };
    }

    public IReadOnlyList<string> BuildRdpProperties(DpiProfile profile)
    {
        List<string> properties =
        [
            $"desktopwidth:i:{profile.DesktopWidth}",
            $"desktopheight:i:{profile.DesktopHeight}",
            $"smart sizing:i:{(profile.SmartSizing ? 1 : 0)}",
            $"dynamic resolution:i:{(profile.DynamicResolution ? 1 : 0)}"
        ];

        if (profile.DesktopScaleFactor > 0)
        {
            properties.Add($"desktopscalefactor:i:{profile.DesktopScaleFactor}");
        }

        if (profile.DeviceScaleFactor > 0)
        {
            properties.Add($"devicescalefactor:i:{profile.DeviceScaleFactor}");
        }

        return properties;
    }

    private static DpiProfile RecommendLegacy(int localWidth, int localHeight, DpiPreference preference)
    {
        return preference switch
        {
            DpiPreference.ClarityFirst => new DpiProfile
            {
                Name = "2008 R2 clarity",
                Mode = DpiMode.Legacy2008R2Compatibility,
                DesktopWidth = 1920,
                DesktopHeight = 1080,
                SmartSizing = false,
                DynamicResolution = false,
                ClarityPriority = 8,
                Summary = "Use a larger fixed remote desktop for sharper pixels on legacy hosts."
            },
            DpiPreference.ReadabilityFirst => new DpiProfile
            {
                Name = "2008 R2 large text",
                Mode = DpiMode.Legacy2008R2Compatibility,
                DesktopWidth = 1280,
                DesktopHeight = 800,
                SmartSizing = true,
                DynamicResolution = false,
                ClarityPriority = 4,
                Summary = "Use a lower remote resolution plus smart sizing for readable legacy UI."
            },
            _ => new DpiProfile
            {
                Name = "2008 R2 office",
                Mode = DpiMode.Legacy2008R2Compatibility,
                DesktopWidth = Math.Min(1500, Math.Max(1280, localWidth / 2)),
                DesktopHeight = Math.Min(1000, Math.Max(800, localHeight / 2)),
                SmartSizing = true,
                DynamicResolution = false,
                ClarityPriority = 6,
                Summary = "Balance readability and clarity for Windows Server 2008 R2."
            }
        };
    }

    private static DpiProfile RecommendTransitional(int localScalePercent, DpiPreference preference)
    {
        int scale = NormalizeScale(localScalePercent);

        return new DpiProfile
        {
            Name = preference == DpiPreference.PerformanceFirst ? "2012 fixed" : "2012 dynamic",
            Mode = preference == DpiPreference.PerformanceFirst ? DpiMode.FixedRemoteResolution : DpiMode.DynamicResolution,
            DesktopWidth = 1600,
            DesktopHeight = 1000,
            DesktopScaleFactor = scale,
            DeviceScaleFactor = scale,
            SmartSizing = false,
            DynamicResolution = preference != DpiPreference.PerformanceFirst,
            ClarityPriority = 7,
            Summary = "Prefer dynamic resolution where available; fall back to fixed sizing for older hosts."
        };
    }

    private static DpiProfile RecommendModern(int localWidth, int localHeight, int localScalePercent, DpiPreference preference)
    {
        int scale = NormalizeScale(localScalePercent);

        return new DpiProfile
        {
            Name = "Modern high DPI",
            Mode = DpiMode.ModernDpi,
            DesktopWidth = Math.Max(1280, localWidth),
            DesktopHeight = Math.Max(720, localHeight),
            DesktopScaleFactor = scale,
            DeviceScaleFactor = scale,
            SmartSizing = false,
            DynamicResolution = true,
            ClarityPriority = preference == DpiPreference.ReadabilityFirst ? 7 : 10,
            Summary = "Use native scale factor and dynamic resolution on modern Windows Server."
        };
    }

    private static DpiProfile RecommendUnknown(int localWidth, int localHeight, int localScalePercent, DpiPreference preference)
    {
        DpiProfile profile = RecommendModern(localWidth, localHeight, localScalePercent, preference);

        return new DpiProfile
        {
            Name = "Auto detect",
            Mode = DpiMode.AutoRecommended,
            DesktopWidth = profile.DesktopWidth,
            DesktopHeight = profile.DesktopHeight,
            DesktopScaleFactor = profile.DesktopScaleFactor,
            DeviceScaleFactor = profile.DeviceScaleFactor,
            SmartSizing = profile.SmartSizing,
            DynamicResolution = profile.DynamicResolution,
            ClarityPriority = profile.ClarityPriority,
            Summary = "Start with modern DPI settings, then pin a host-specific profile after detection."
        };
    }

    private static int NormalizeScale(int scalePercent)
    {
        int[] supported = [100, 125, 150, 175, 200, 250, 300, 400, 500];
        return supported.OrderBy(value => Math.Abs(value - scalePercent)).First();
    }
}
