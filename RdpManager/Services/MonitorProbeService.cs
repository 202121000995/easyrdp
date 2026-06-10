using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using RdpManager.Models;

namespace RdpManager.Services;

public sealed class MonitorProbeService
{
    public async Task<MonitorSnapshot> ProbeAsync(ServerRecord server, int timeoutMilliseconds = 1500, int slowResponseThresholdMilliseconds = 800)
    {
        int? pingLatency = await ProbePingAsync(server.Host, timeoutMilliseconds);
        int? tcpLatency = await ProbeTcpAsync(server.Host, server.Port, timeoutMilliseconds);
        if (tcpLatency is null)
        {
            return new MonitorSnapshot
            {
                Status = pingLatency is null ? MonitorStatus.PingUnreachable : MonitorStatus.RdpPortClosed,
                PingLatencyMs = pingLatency,
                LastOnlineAt = server.Monitor.LastOnlineAt,
                FailureCount = server.Monitor.FailureCount + 1,
                AlertCount = server.Monitor.AlertCount + 1
            };
        }

        MonitorStatus status = tcpLatency > slowResponseThresholdMilliseconds
            ? MonitorStatus.SlowResponse
            : MonitorStatus.Online;

        return new MonitorSnapshot
        {
            Status = status,
            PingLatencyMs = pingLatency,
            RdpPortLatencyMs = tcpLatency,
            HandshakeMs = tcpLatency,
            LastOnlineAt = DateTimeOffset.Now,
            FailureCount = 0,
            AlertCount = server.Monitor.AlertCount
        };
    }

    private static async Task<int?> ProbePingAsync(string host, int timeoutMilliseconds)
    {
        try
        {
            using Ping ping = new();
            PingReply reply = await ping.SendPingAsync(host, timeoutMilliseconds);
            return reply.Status == IPStatus.Success ? (int)reply.RoundtripTime : null;
        }
        catch
        {
            return null;
        }
    }

    private static async Task<int?> ProbeTcpAsync(string host, int port, int timeoutMilliseconds)
    {
        try
        {
            using TcpClient client = new();
            Stopwatch stopwatch = Stopwatch.StartNew();
            Task connectTask = client.ConnectAsync(host, port);
            Task completed = await Task.WhenAny(connectTask, Task.Delay(timeoutMilliseconds));

            if (completed != connectTask || !client.Connected)
            {
                return null;
            }

            stopwatch.Stop();
            return (int)stopwatch.ElapsedMilliseconds;
        }
        catch
        {
            return null;
        }
    }
}
