namespace RdpManager.Models;

public sealed class RdpConnectionSettings
{
    public string SessionTitle { get; init; } = string.Empty;
    public string TargetHost { get; init; } = string.Empty;
    public int TargetPort { get; init; }
    public string Username { get; init; } = string.Empty;
    public string ClearTextPassword { get; init; } = string.Empty;
    public string RdpHostForControl { get; init; } = string.Empty;
    public int RdpPortForControl { get; init; }
    public bool RequiresLocalForwarder { get; init; }
    public LocalForwarderSettings? LocalForwarder { get; init; }
    public IReadOnlyList<string> RdpProperties { get; init; } = [];
    public string RouteSummary { get; init; } = string.Empty;
    public string CertificatePolicy { get; init; } = string.Empty;
}
