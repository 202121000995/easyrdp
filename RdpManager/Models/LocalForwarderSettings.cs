namespace RdpManager.Models;

public sealed class LocalForwarderSettings
{
    public ProxyMode Mode { get; init; }
    public string ListenHost { get; init; } = "127.0.0.1";
    public int ListenPort { get; init; }
    public string ProxyHost { get; init; } = string.Empty;
    public int ProxyPort { get; init; }
    public string TargetHost { get; init; } = string.Empty;
    public int TargetPort { get; init; }
}
