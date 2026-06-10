using RdpManager.Models;

namespace RdpManager.Services;

public sealed class ProxyRouteService
{
    public RdpConnectionSettings BuildSettings(ServerRecord server, int localForwardPort = 0)
    {
        bool forward = RequiresLocalForwarder(server.ProxyProfile.Mode);
        int rdpPortForControl = forward ? localForwardPort : server.Port;
        string rdpHostForControl = forward ? "127.0.0.1" : server.Host;

        return new RdpConnectionSettings
        {
            TargetHost = server.Host,
            TargetPort = server.Port,
            RdpHostForControl = rdpHostForControl,
            RdpPortForControl = rdpPortForControl,
            RequiresLocalForwarder = forward,
            LocalForwarder = forward
                ? new LocalForwarderSettings
                {
                    Mode = server.ProxyProfile.Mode,
                    ListenPort = localForwardPort,
                    ProxyHost = server.ProxyProfile.Host,
                    ProxyPort = server.ProxyProfile.Port,
                    TargetHost = server.Host,
                    TargetPort = server.Port
                }
                : null,
            RouteSummary = BuildRouteSummary(server.ProxyProfile, server.HostPort, localForwardPort),
            CertificatePolicy = server.ProxyProfile.CertificatePolicy
        };
    }

    public bool RequiresLocalForwarder(ProxyMode mode)
    {
        return mode is ProxyMode.Socks5 or ProxyMode.SshTunnel or ProxyMode.JumpHostChain;
    }

    private static string BuildRouteSummary(ProxyProfile proxy, string target, int localForwardPort)
    {
        return proxy.Mode switch
        {
            ProxyMode.Direct => $"Direct -> {target}",
            ProxyMode.ForceDirect => $"Force direct -> {target}",
            ProxyMode.GlobalDefault => $"Global default -> {target}",
            ProxyMode.Socks5 => $"127.0.0.1:{localForwardPort} -> SOCKS5 {proxy.Endpoint} -> {target}",
            ProxyMode.SshTunnel => $"127.0.0.1:{localForwardPort} -> SSH {proxy.Endpoint} -> {target}",
            ProxyMode.RdGateway => $"RD Gateway {proxy.Endpoint} -> {target}",
            ProxyMode.JumpHostChain => $"127.0.0.1:{localForwardPort} -> jump chain {proxy.Endpoint} -> {target}",
            _ => target
        };
    }
}
