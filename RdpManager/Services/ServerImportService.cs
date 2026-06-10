using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Xml.Linq;
using RdpManager.Models;

namespace RdpManager.Services;

public sealed class ServerImportService
{
    private readonly DpiRecommendationService _dpiRecommendationService = new();

    public IReadOnlyList<ServerRecord> Import(string filePath)
    {
        string extension = Path.GetExtension(filePath).ToLowerInvariant();
        return extension switch
        {
            ".csv" => ImportCsv(filePath),
            ".rdp" => [ImportRdp(filePath)],
            ".xml" => ImportMRemoteNg(filePath),
            _ => []
        };
    }

    public IReadOnlyList<ServerRecord> ImportRdpFolder(string folderPath)
    {
        if (!Directory.Exists(folderPath))
        {
            return [];
        }

        List<ServerRecord> servers = [];
        foreach (string filePath in Directory.EnumerateFiles(folderPath, "*.rdp", SearchOption.AllDirectories))
        {
            servers.Add(ImportRdp(filePath));
        }

        return servers;
    }

    private IReadOnlyList<ServerRecord> ImportCsv(string filePath)
    {
        string[] lines = File.ReadAllLines(filePath);
        if (lines.Length == 0)
        {
            return [];
        }

        string[] headers = ParseCsvLine(lines[0]).Select(NormalizeHeader).ToArray();
        List<ServerRecord> servers = [];

        foreach (string line in lines.Skip(1).Where(value => !string.IsNullOrWhiteSpace(value)))
        {
            string[] values = ParseCsvLine(line);
            Dictionary<string, string> row = new(StringComparer.OrdinalIgnoreCase);

            for (int index = 0; index < Math.Min(headers.Length, values.Length); index++)
            {
                row[headers[index]] = values[index].Trim();
            }

            string host = Get(row, "host", "address", "ip", "server");
            if (string.IsNullOrWhiteSpace(host))
            {
                continue;
            }

            ServerOsFamily osFamily = ParseOs(Get(row, "os", "oshint", "system"));
            ProxyMode proxyMode = ParseProxyMode(Get(row, "proxymode", "proxy", "routemode"));
            int port = ParseInt(Get(row, "port"), 3389);
            int proxyPort = ParseInt(Get(row, "proxyport"), proxyMode == ProxyMode.RdGateway ? 443 : 1080);

            servers.Add(new ServerRecord
            {
                Name = Get(row, "name", "server_name", "title") is { Length: > 0 } name ? name : host,
                Host = host,
                Port = port,
                GroupPath = Get(row, "group", "grouppath", "folder") is { Length: > 0 } group ? group : "Imported",
                Owner = Get(row, "owner", "admin", "responsible"),
                Description = Get(row, "description", "note", "memo"),
                PinnedCertificateThumbprint = Get(row, "thumbprint", "certificate", "certthumbprint"),
                OsFamily = osFamily,
                OsHint = BuildOsHint(osFamily, Get(row, "os", "oshint", "system")),
                Tags = ParseTags(Get(row, "tags", "tag")),
                Credential = new CredentialProfile
                {
                    Name = Get(row, "credential", "credentialname"),
                    Domain = Get(row, "domain"),
                    Username = Get(row, "username", "user")
                },
                DpiProfile = _dpiRecommendationService.Recommend(osFamily, 2560, 1440, 150, DpiPreference.Balanced),
                ProxyProfile = new ProxyProfile
                {
                    Name = proxyMode == ProxyMode.Direct ? "Direct" : proxyMode.ToString(),
                    Mode = proxyMode,
                    Host = Get(row, "proxyhost", "proxyaddress"),
                    Port = proxyPort,
                    DnsMode = proxyMode == ProxyMode.Socks5 ? "Proxy" : "Local"
                },
                Monitor = new MonitorSnapshot
                {
                    Status = MonitorStatus.Warning,
                    LastOnlineAt = DateTimeOffset.Now
                }
            });
        }

        return servers;
    }

    private ServerRecord ImportRdp(string filePath)
    {
        Dictionary<string, string> properties = File.ReadAllLines(filePath)
            .Select(ParseRdpProperty)
            .Where(pair => pair.Key.Length > 0)
            .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.OrdinalIgnoreCase);

        string fullAddress = properties.TryGetValue("full address", out string? address)
            ? address
            : Path.GetFileNameWithoutExtension(filePath);

        string host = fullAddress;
        int port = ParseInt(properties.TryGetValue("server port", out string? serverPort) ? serverPort : string.Empty, 3389);

        int colonIndex = fullAddress.LastIndexOf(':');
        if (colonIndex > 0 && int.TryParse(fullAddress[(colonIndex + 1)..], out int parsedPort))
        {
            host = fullAddress[..colonIndex];
            port = parsedPort;
        }

        ServerOsFamily osFamily = ServerOsFamily.Unknown;

        return new ServerRecord
        {
            Name = Path.GetFileNameWithoutExtension(filePath),
            Host = host,
            Port = port,
            GroupPath = "Imported/RDP",
            OsFamily = osFamily,
            OsHint = "Unknown",
            Tags = new ObservableCollection<string>(["imported", "rdp"]),
            Credential = new CredentialProfile
            {
                Username = properties.TryGetValue("username", out string? username) ? username : string.Empty
            },
            DpiProfile = _dpiRecommendationService.Recommend(osFamily, 2560, 1440, 150, DpiPreference.Balanced),
            ProxyProfile = new ProxyProfile
            {
                Name = "Direct",
                Mode = ProxyMode.Direct
            },
            Monitor = new MonitorSnapshot
            {
                Status = MonitorStatus.Warning,
                LastOnlineAt = DateTimeOffset.Now
            }
        };
    }

    private IReadOnlyList<ServerRecord> ImportMRemoteNg(string filePath)
    {
        XDocument document = XDocument.Load(filePath);
        List<ServerRecord> servers = [];

        foreach (XElement node in document.Root?.Elements().Where(IsNodeElement) ?? [])
        {
            VisitMRemoteNode(node, "Imported/mRemoteNG", servers);
        }

        return servers;
    }

    private void VisitMRemoteNode(XElement node, string groupPath, List<ServerRecord> servers)
    {
        string name = GetAttribute(node, "Name");
        string type = GetAttribute(node, "Type");
        string protocol = GetAttribute(node, "Protocol");

        if (type.Equals("Container", StringComparison.OrdinalIgnoreCase))
        {
            string childGroup = string.IsNullOrWhiteSpace(name) ? groupPath : $"{groupPath}/{name}";
            foreach (XElement child in node.Elements().Where(IsNodeElement))
            {
                VisitMRemoteNode(child, childGroup, servers);
            }

            return;
        }

        if (!protocol.Equals("RDP", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        string host = GetAttribute(node, "Hostname");
        if (string.IsNullOrWhiteSpace(host))
        {
            return;
        }

        ServerOsFamily osFamily = ServerOsFamily.Unknown;
        servers.Add(new ServerRecord
        {
            Name = string.IsNullOrWhiteSpace(name) ? host : name,
            Host = host,
            Port = ParseInt(GetAttribute(node, "Port"), 3389),
            GroupPath = groupPath,
            OsFamily = osFamily,
            OsHint = "Unknown",
            Description = GetAttribute(node, "Descr"),
            Tags = new ObservableCollection<string>(["imported", "mRemoteNG"]),
            Credential = new CredentialProfile
            {
                Domain = GetAttribute(node, "Domain"),
                Username = GetAttribute(node, "Username")
            },
            DpiProfile = _dpiRecommendationService.Recommend(osFamily, 2560, 1440, 150, DpiPreference.Balanced),
            ProxyProfile = new ProxyProfile
            {
                Name = "Direct",
                Mode = ProxyMode.Direct
            },
            Monitor = new MonitorSnapshot
            {
                Status = MonitorStatus.Warning,
                LastOnlineAt = DateTimeOffset.Now
            }
        });
    }

    private static string[] ParseCsvLine(string line)
    {
        List<string> values = [];
        bool inQuotes = false;
        string current = string.Empty;

        for (int index = 0; index < line.Length; index++)
        {
            char character = line[index];
            if (character == '"')
            {
                if (inQuotes && index + 1 < line.Length && line[index + 1] == '"')
                {
                    current += '"';
                    index++;
                }
                else
                {
                    inQuotes = !inQuotes;
                }
            }
            else if (character == ',' && !inQuotes)
            {
                values.Add(current);
                current = string.Empty;
            }
            else
            {
                current += character;
            }
        }

        values.Add(current);
        return [.. values];
    }

    private static KeyValuePair<string, string> ParseRdpProperty(string line)
    {
        string[] parts = line.Split(':', 3);
        return parts.Length == 3
            ? new KeyValuePair<string, string>(parts[0].Trim(), parts[2].Trim())
            : new KeyValuePair<string, string>(string.Empty, string.Empty);
    }

    private static bool IsNodeElement(XElement element)
    {
        return element.Name.LocalName.Equals("Node", StringComparison.OrdinalIgnoreCase);
    }

    private static string GetAttribute(XElement element, string name)
    {
        return element.Attributes()
            .FirstOrDefault(attribute => attribute.Name.LocalName.Equals(name, StringComparison.OrdinalIgnoreCase))
            ?.Value
            .Trim() ?? string.Empty;
    }

    private static string NormalizeHeader(string header)
    {
        return header.Replace(" ", string.Empty).Replace("_", string.Empty).Trim().ToLowerInvariant();
    }

    private static string Get(Dictionary<string, string> row, params string[] keys)
    {
        foreach (string key in keys.Select(NormalizeHeader))
        {
            if (row.TryGetValue(key, out string? value))
            {
                return value;
            }
        }

        return string.Empty;
    }

    private static int ParseInt(string value, int fallback)
    {
        return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int result)
            ? result
            : fallback;
    }

    private static ServerOsFamily ParseOs(string value)
    {
        string normalized = value.ToLowerInvariant();
        if (normalized.Contains("2008") || normalized.Contains("win7"))
        {
            return ServerOsFamily.Legacy2008R2;
        }

        if (normalized.Contains("2012"))
        {
            return ServerOsFamily.Transitional2012;
        }

        if (normalized.Contains("2016") || normalized.Contains("2019") || normalized.Contains("2022") || normalized.Contains("2025"))
        {
            return ServerOsFamily.Modern2016Plus;
        }

        return ServerOsFamily.Unknown;
    }

    private static string BuildOsHint(ServerOsFamily osFamily, string sourceValue)
    {
        if (!string.IsNullOrWhiteSpace(sourceValue))
        {
            return sourceValue;
        }

        return osFamily switch
        {
            ServerOsFamily.Legacy2008R2 => "Windows Server 2008 R2",
            ServerOsFamily.Transitional2012 => "Windows Server 2012 / 2012 R2",
            ServerOsFamily.Modern2016Plus => "Windows Server 2016+",
            _ => "Unknown"
        };
    }

    private static ProxyMode ParseProxyMode(string value)
    {
        string normalized = value.ToLowerInvariant();
        if (normalized.Contains("socks"))
        {
            return ProxyMode.Socks5;
        }

        if (normalized.Contains("gateway") || normalized.Contains("rdg"))
        {
            return ProxyMode.RdGateway;
        }

        return ProxyMode.Direct;
    }

    private static ObservableCollection<string> ParseTags(string value)
    {
        char[] separators = [',', ';', ' '];
        string[] tags = value.Split(separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return new ObservableCollection<string>(tags.Distinct(StringComparer.OrdinalIgnoreCase));
    }
}
