using RdpManager.Models;

namespace RdpManager.Services;

public sealed class ConnectionProfileBuilder
{
    private readonly DpiRecommendationService _dpiRecommendationService;
    private readonly ProxyRouteService _proxyRouteService;
    private readonly CredentialVaultService _credentialVaultService = new();

    public ConnectionProfileBuilder(DpiRecommendationService dpiRecommendationService, ProxyRouteService proxyRouteService)
    {
        _dpiRecommendationService = dpiRecommendationService;
        _proxyRouteService = proxyRouteService;
    }

    public RdpConnectionSettings Build(ServerRecord server)
    {
        RdpConnectionSettings route = _proxyRouteService.BuildSettings(server, localForwardPort: 54001);
        List<string> rdpProperties = [.. _dpiRecommendationService.BuildRdpProperties(server.DpiProfile)];

        rdpProperties.Add("redirectclipboard:i:1");
        rdpProperties.Add("redirectprinters:i:0");
        rdpProperties.Add("redirectdrives:i:0");
        rdpProperties.Add("audiomode:i:0");
        rdpProperties.Add("prompt for credentials:i:1");
        rdpProperties.Add("authentication level:i:2");

        string username = server.Credential.DisplayName == "-" ? string.Empty : server.Credential.DisplayName;
        string clearTextPassword = string.Empty;

        if (!string.IsNullOrWhiteSpace(username))
        {
            rdpProperties.Add($"username:s:{username}");
        }

        if (server.Credential.HasPassword)
        {
            try
            {
                clearTextPassword = _credentialVaultService.UnprotectPassword(server.Credential.EncryptedPassword);
            }
            catch
            {
                clearTextPassword = string.Empty;
            }
        }

        if (server.ProxyProfile.Mode == ProxyMode.RdGateway)
        {
            rdpProperties.Add($"gatewayhostname:s:{server.ProxyProfile.Host}");
            rdpProperties.Add("gatewayusagemethod:i:1");
            rdpProperties.Add("gatewaycredentialssource:i:4");
            rdpProperties.Add("promptcredentialonce:i:1");
        }

        return new RdpConnectionSettings
        {
            SessionTitle = server.Name,
            TargetHost = route.TargetHost,
            TargetPort = route.TargetPort,
            Username = username,
            ClearTextPassword = clearTextPassword,
            RdpHostForControl = route.RdpHostForControl,
            RdpPortForControl = route.RdpPortForControl,
            RequiresLocalForwarder = route.RequiresLocalForwarder,
            LocalForwarder = route.LocalForwarder,
            RouteSummary = route.RouteSummary,
            CertificatePolicy = route.CertificatePolicy,
            RdpProperties = rdpProperties
        };
    }
}
