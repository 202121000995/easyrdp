namespace RdpManager.Models;

public sealed class CertificateProbeResult
{
    public bool Success { get; init; }
    public string Thumbprint { get; init; } = string.Empty;
    public string ErrorMessage { get; init; } = string.Empty;
}
