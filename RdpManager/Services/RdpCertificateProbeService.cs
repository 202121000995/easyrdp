using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.IO;
using RdpManager.Models;

namespace RdpManager.Services;

public sealed class RdpCertificateProbeService
{
    private static readonly byte[] NegotiationRequest =
    [
        0x03, 0x00, 0x00, 0x13,
        0x0e, 0xe0, 0x00, 0x00, 0x00, 0x00, 0x00,
        0x01, 0x00, 0x08, 0x00,
        0x03, 0x00, 0x00, 0x00
    ];

    public async Task<CertificateProbeResult> ProbeAsync(ServerRecord server, int timeoutMilliseconds = 2500)
    {
        CertificateProbeResult negotiated = await ProbeAsync(server, timeoutMilliseconds, useRdpNegotiation: true);
        if (negotiated.Success)
        {
            return negotiated;
        }

        CertificateProbeResult fallback = await ProbeAsync(server, timeoutMilliseconds, useRdpNegotiation: false);
        if (fallback.Success)
        {
            return fallback;
        }

        return new CertificateProbeResult
        {
            Success = false,
            ErrorMessage = $"{negotiated.ErrorMessage}; {fallback.ErrorMessage}"
        };
    }

    private static async Task<CertificateProbeResult> ProbeAsync(ServerRecord server, int timeoutMilliseconds, bool useRdpNegotiation)
    {
        string mode = useRdpNegotiation ? "RDP negotiation" : "direct TLS";
        try
        {
            using CancellationTokenSource cancellation = new(timeoutMilliseconds);
            using TcpClient client = new();
            await client.ConnectAsync(server.Host, server.Port, cancellation.Token);

            NetworkStream stream = client.GetStream();
            if (useRdpNegotiation)
            {
                await stream.WriteAsync(NegotiationRequest, cancellation.Token);

                byte[] responseHeader = new byte[4];
                await ReadExactAsync(stream, responseHeader, cancellation.Token);

                int responseLength = responseHeader[2] << 8 | responseHeader[3];
                if (responseLength is < 4 or > 8192)
                {
                    throw new IOException($"Invalid RDP negotiation response length: {responseLength}.");
                }

                if (responseLength > 4)
                {
                    byte[] responseBody = new byte[responseLength - 4];
                    await ReadExactAsync(stream, responseBody, cancellation.Token);
                }
            }

            using SslStream sslStream = new(stream, leaveInnerStreamOpen: false, (_, _, _, _) => true);
            await sslStream.AuthenticateAsClientAsync(new SslClientAuthenticationOptions
            {
                TargetHost = server.Host,
                EnabledSslProtocols = SslProtocols.None,
                CertificateRevocationCheckMode = X509RevocationMode.NoCheck
            }, cancellation.Token);

            if (sslStream.RemoteCertificate is null)
            {
                return new CertificateProbeResult
                {
                    Success = false,
                    ErrorMessage = $"{mode}: TLS certificate was not presented."
                };
            }

            using X509Certificate2 certificate = new(sslStream.RemoteCertificate);
            return new CertificateProbeResult
            {
                Success = true,
                Thumbprint = NormalizeThumbprint(certificate.Thumbprint)
            };
        }
        catch (Exception ex)
        {
            return new CertificateProbeResult
            {
                Success = false,
                ErrorMessage = $"{mode}: {ex.Message}"
            };
        }
    }

    private static async Task ReadExactAsync(Stream stream, byte[] buffer, CancellationToken cancellationToken)
    {
        int offset = 0;

        while (offset < buffer.Length)
        {
            int read = await stream.ReadAsync(buffer.AsMemory(offset, buffer.Length - offset), cancellationToken);
            if (read == 0)
            {
                throw new IOException("Unexpected end of RDP certificate probe stream.");
            }

            offset += read;
        }
    }

    private static string NormalizeThumbprint(string? thumbprint)
    {
        return string.IsNullOrWhiteSpace(thumbprint)
            ? string.Empty
            : thumbprint.Replace(" ", string.Empty).ToUpperInvariant();
    }
}
