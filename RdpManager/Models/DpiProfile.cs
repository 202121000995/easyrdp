namespace RdpManager.Models;

public sealed class DpiProfile
{
    public string Name { get; set; } = string.Empty;
    public DpiMode Mode { get; set; }
    public int DesktopWidth { get; set; }
    public int DesktopHeight { get; set; }
    public int DesktopScaleFactor { get; set; }
    public int DeviceScaleFactor { get; set; }
    public bool SmartSizing { get; set; }
    public bool DynamicResolution { get; set; }
    public int ClarityPriority { get; set; }
    public string Summary { get; set; } = string.Empty;

    public string Resolution => $"{DesktopWidth} x {DesktopHeight}";
    public string ModeLabel => Mode switch
    {
        DpiMode.AutoRecommended => "Auto",
        DpiMode.ModernDpi => "Modern DPI",
        DpiMode.DynamicResolution => "Dynamic",
        DpiMode.Legacy2008R2Compatibility => "2008 R2",
        DpiMode.FixedRemoteResolution => "Fixed",
        DpiMode.LocalImageScaling => "Local scale",
        DpiMode.ManualAdvanced => "Manual",
        _ => Mode.ToString()
    };
}
