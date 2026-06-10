namespace RdpManager.Models;

public sealed class AppSettings
{
    public int DefaultPort { get; set; } = 3389;
    public string DefaultUsername { get; set; } = "Administrator";
    public string DefaultGroup { get; set; } = "Default";
    public DpiPreference DefaultDpiPreference { get; set; } = DpiPreference.Balanced;
    public int PrecheckTimeoutMilliseconds { get; set; } = 1500;
    public int LogRetentionDays { get; set; } = 30;
    public bool EnforceCertificateForTunnels { get; set; } = true;
    public bool PreferExternalMstsc { get; set; }
    public bool EnableBackgroundMonitoring { get; set; }
    public int BackgroundMonitorIntervalSeconds { get; set; } = 60;
    public int BackgroundMonitorConcurrency { get; set; } = 4;
    public int AlertAfterFailureCount { get; set; } = 1;
    public int SlowResponseThresholdMilliseconds { get; set; } = 800;
    public bool AlertOnPingUnreachable { get; set; } = true;
    public bool AlertOnRdpPortClosed { get; set; } = true;
    public bool AlertOnCertificateChanged { get; set; } = true;
    public bool AlertOnSlowResponse { get; set; } = true;
    public bool CreateBackupBeforeRestore { get; set; } = true;
    public int AutomaticBackupRetentionCount { get; set; } = 10;
}
