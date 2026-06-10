namespace RdpManager.Models;

public enum ServerOsFamily
{
    Unknown,
    Legacy2008R2,
    Transitional2012,
    Modern2016Plus
}

public enum DpiMode
{
    AutoRecommended,
    ModernDpi,
    DynamicResolution,
    Legacy2008R2Compatibility,
    FixedRemoteResolution,
    LocalImageScaling,
    ManualAdvanced
}

public enum ProxyMode
{
    Direct,
    GlobalDefault,
    Socks5,
    SshTunnel,
    RdGateway,
    JumpHostChain,
    ForceDirect
}

public enum MonitorStatus
{
    Online,
    PingUnreachable,
    RdpPortClosed,
    ProxyUnavailable,
    RdpHandshakeFailed,
    AuthenticationFailed,
    CertificateChanged,
    SlowResponse,
    ProbeOffline,
    Warning
}

public enum AlertLevel
{
    Info,
    Warning,
    Critical,
    Urgent
}

public enum DpiPreference
{
    Balanced,
    ClarityFirst,
    ReadabilityFirst,
    PerformanceFirst
}
