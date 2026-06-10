using RdpManager.Models;

namespace RdpManager.Services;

public sealed class CertificatePolicyService
{
    public bool CanConnect(ServerRecord server, RdpConnectionSettings settings, out string message)
    {
        if (settings.RequiresLocalForwarder && string.IsNullOrWhiteSpace(server.PinnedCertificateThumbprint))
        {
            message = "代理/隧道路由需要先固定 RDP 证书指纹，已阻止连接。";
            return false;
        }

        message = "证书策略通过。";
        return true;
    }
}
