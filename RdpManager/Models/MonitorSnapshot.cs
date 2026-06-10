namespace RdpManager.Models;

public sealed class MonitorSnapshot
{
    public MonitorStatus Status { get; set; }
    public int? PingLatencyMs { get; set; }
    public int? RdpPortLatencyMs { get; set; }
    public int? HandshakeMs { get; set; }
    public double? CpuPercent { get; set; }
    public double? MemoryPercent { get; set; }
    public double? DiskFreePercent { get; set; }
    public DateTimeOffset LastOnlineAt { get; set; }
    public int FailureCount { get; set; }
    public int AlertCount { get; set; }

    public string StatusLabel => Status switch
    {
        MonitorStatus.Online => "Online",
        MonitorStatus.PingUnreachable => "Ping down",
        MonitorStatus.RdpPortClosed => "3389 closed",
        MonitorStatus.ProxyUnavailable => "Proxy down",
        MonitorStatus.RdpHandshakeFailed => "Handshake failed",
        MonitorStatus.AuthenticationFailed => "Auth failed",
        MonitorStatus.CertificateChanged => "Cert changed",
        MonitorStatus.SlowResponse => "Slow",
        MonitorStatus.ProbeOffline => "Probe offline",
        MonitorStatus.Warning => "Warning",
        _ => Status.ToString()
    };
}
