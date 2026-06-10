namespace RdpManager.Models;

public sealed class ProxyProfile
{
    public string Name { get; set; } = string.Empty;
    public ProxyMode Mode { get; set; }
    public string Host { get; set; } = string.Empty;
    public int Port { get; set; }
    public string Username { get; set; } = string.Empty;
    public string DnsMode { get; set; } = "Local";
    public int TimeoutSeconds { get; set; } = 10;
    public string FallbackPolicy { get; set; } = "No fallback";
    public string CertificatePolicy { get; set; } = "Pin thumbprint";

    public string Endpoint => string.IsNullOrWhiteSpace(Host) ? "-" : $"{Host}:{Port}";
    public string ModeLabel => Mode switch
    {
        ProxyMode.Direct => "Direct",
        ProxyMode.GlobalDefault => "Global",
        ProxyMode.Socks5 => "SOCKS5",
        ProxyMode.SshTunnel => "SSH tunnel",
        ProxyMode.RdGateway => "RD Gateway",
        ProxyMode.JumpHostChain => "Jump chain",
        ProxyMode.ForceDirect => "Force direct",
        _ => Mode.ToString()
    };
}
