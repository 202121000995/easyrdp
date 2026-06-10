using RdpManager.Models;

namespace RdpManager.Services;

public sealed class SearchFilterService
{
    public bool Matches(ServerRecord server, string query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return true;
        }

        foreach (string token in Tokenize(query))
        {
            if (!MatchesToken(server, token))
            {
                return false;
            }
        }

        return true;
    }

    private static bool MatchesToken(ServerRecord server, string token)
    {
        int separatorIndex = token.IndexOf(':');
        if (separatorIndex <= 0)
        {
            return FreeText(server).Contains(token, StringComparison.OrdinalIgnoreCase);
        }

        string key = token[..separatorIndex].Trim().ToLowerInvariant();
        string value = token[(separatorIndex + 1)..].Trim();

        return key switch
        {
            "tag" or "tags" => server.Tags.Any(tag => tag.Contains(value, StringComparison.OrdinalIgnoreCase)),
            "os" or "system" => server.OsHint.Contains(value, StringComparison.OrdinalIgnoreCase)
                || server.OsFamily.ToString().Contains(value, StringComparison.OrdinalIgnoreCase),
            "status" => MatchesStatus(server.Monitor.Status, value),
            "proxy" or "route" => server.ProxyProfile.Mode.ToString().Contains(value, StringComparison.OrdinalIgnoreCase)
                || server.ProxyProfile.ModeLabel.Contains(value, StringComparison.OrdinalIgnoreCase),
            "dpi" => server.DpiProfile.Mode.ToString().Contains(value, StringComparison.OrdinalIgnoreCase)
                || server.DpiProfile.ModeLabel.Contains(value, StringComparison.OrdinalIgnoreCase),
            "group" => server.GroupPath.Contains(value, StringComparison.OrdinalIgnoreCase),
            "owner" => server.Owner.Contains(value, StringComparison.OrdinalIgnoreCase),
            "host" or "ip" or "address" => server.Host.Contains(value, StringComparison.OrdinalIgnoreCase),
            "name" => server.Name.Contains(value, StringComparison.OrdinalIgnoreCase),
            "user" or "username" => server.Credential.DisplayName.Contains(value, StringComparison.OrdinalIgnoreCase),
            _ => FreeText(server).Contains(value, StringComparison.OrdinalIgnoreCase)
        };
    }

    private static bool MatchesStatus(MonitorStatus status, string value)
    {
        string normalized = value.Trim().ToLowerInvariant();

        if (normalized is "online" or "up" or "ok" or "在线")
        {
            return status == MonitorStatus.Online;
        }

        if (normalized is "offline" or "down" or "离线")
        {
            return status is MonitorStatus.PingUnreachable
                or MonitorStatus.RdpPortClosed
                or MonitorStatus.ProxyUnavailable
                or MonitorStatus.ProbeOffline;
        }

        if (normalized is "warning" or "warn" or "alert" or "告警")
        {
            return status is MonitorStatus.Warning
                or MonitorStatus.SlowResponse
                or MonitorStatus.CertificateChanged
                or MonitorStatus.AuthenticationFailed
                or MonitorStatus.RdpHandshakeFailed;
        }

        return status.ToString().Contains(value, StringComparison.OrdinalIgnoreCase);
    }

    private static string FreeText(ServerRecord server)
    {
        return string.Join(
            ' ',
            server.Name,
            server.Host,
            server.Port,
            server.OsHint,
            server.GroupPath,
            server.Owner,
            server.Description,
            server.TagText,
            server.Credential.DisplayName,
            server.ProxyProfile.ModeLabel,
            server.DpiProfile.ModeLabel,
            server.Monitor.StatusLabel);
    }

    private static IEnumerable<string> Tokenize(string query)
    {
        return query
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(token => !string.IsNullOrWhiteSpace(token));
    }
}
