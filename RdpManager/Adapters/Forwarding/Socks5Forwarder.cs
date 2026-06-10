using System.IO;
using System.Net;
using System.Net.Sockets;
using RdpManager.Models;

namespace RdpManager.Adapters.Forwarding;

public sealed class Socks5Forwarder : IDisposable
{
    private readonly LocalForwarderSettings _settings;
    private readonly CancellationTokenSource _cancellation = new();
    private TcpListener? _listener;

    public Socks5Forwarder(LocalForwarderSettings settings)
    {
        _settings = settings;
    }

    public void Start()
    {
        if (_listener is not null)
        {
            return;
        }

        _listener = new TcpListener(IPAddress.Loopback, _settings.ListenPort);
        _listener.Start();

        _ = Task.Run(() => AcceptLoopAsync(_cancellation.Token));
    }

    public void Dispose()
    {
        _cancellation.Cancel();
        _listener?.Stop();
        _cancellation.Dispose();
    }

    private async Task AcceptLoopAsync(CancellationToken cancellationToken)
    {
        if (_listener is null)
        {
            return;
        }

        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                TcpClient client = await _listener.AcceptTcpClientAsync(cancellationToken);
                _ = Task.Run(() => HandleClientAsync(client, cancellationToken), cancellationToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
        }
    }

    private async Task HandleClientAsync(TcpClient localClient, CancellationToken cancellationToken)
    {
        using TcpClient local = localClient;
        using TcpClient proxy = new();

        await proxy.ConnectAsync(_settings.ProxyHost, _settings.ProxyPort, cancellationToken);

        NetworkStream localStream = local.GetStream();
        NetworkStream proxyStream = proxy.GetStream();

        await OpenSocks5TunnelAsync(proxyStream, cancellationToken);

        Task upload = localStream.CopyToAsync(proxyStream, cancellationToken);
        Task download = proxyStream.CopyToAsync(localStream, cancellationToken);

        await Task.WhenAny(upload, download);
    }

    private async Task OpenSocks5TunnelAsync(Stream proxyStream, CancellationToken cancellationToken)
    {
        await proxyStream.WriteAsync(new byte[] { 0x05, 0x01, 0x00 }, cancellationToken);

        byte[] methodResponse = await ReadExactAsync(proxyStream, 2, cancellationToken);
        if (methodResponse[0] != 0x05 || methodResponse[1] == 0xFF)
        {
            throw new InvalidOperationException("SOCKS5 proxy does not accept no-auth connections.");
        }

        byte[] addressBytes;
        byte addressType;

        if (IPAddress.TryParse(_settings.TargetHost, out IPAddress? ipAddress) && ipAddress.AddressFamily == AddressFamily.InterNetwork)
        {
            addressType = 0x01;
            addressBytes = ipAddress.GetAddressBytes();
        }
        else
        {
            addressType = 0x03;
            byte[] hostBytes = System.Text.Encoding.ASCII.GetBytes(_settings.TargetHost);
            addressBytes = new byte[hostBytes.Length + 1];
            addressBytes[0] = (byte)hostBytes.Length;
            Array.Copy(hostBytes, 0, addressBytes, 1, hostBytes.Length);
        }

        byte[] portBytes =
        [
            (byte)(_settings.TargetPort >> 8),
            (byte)(_settings.TargetPort & 0xFF)
        ];

        byte[] request = [0x05, 0x01, 0x00, addressType, .. addressBytes, .. portBytes];
        await proxyStream.WriteAsync(request, cancellationToken);

        byte[] responseHeader = await ReadExactAsync(proxyStream, 4, cancellationToken);
        if (responseHeader[1] != 0x00)
        {
            throw new InvalidOperationException($"SOCKS5 connect failed with code {responseHeader[1]}.");
        }

        int addressLength = responseHeader[3] switch
        {
            0x01 => 4,
            0x03 => (await ReadExactAsync(proxyStream, 1, cancellationToken))[0],
            0x04 => 16,
            _ => throw new InvalidOperationException("SOCKS5 proxy returned an invalid address type.")
        };

        await ReadExactAsync(proxyStream, addressLength + 2, cancellationToken);
    }

    private static async Task<byte[]> ReadExactAsync(Stream stream, int length, CancellationToken cancellationToken)
    {
        byte[] buffer = new byte[length];
        int offset = 0;

        while (offset < length)
        {
            int read = await stream.ReadAsync(buffer.AsMemory(offset, length - offset), cancellationToken);
            if (read == 0)
            {
                throw new IOException("Unexpected end of SOCKS5 stream.");
            }

            offset += read;
        }

        return buffer;
    }
}
