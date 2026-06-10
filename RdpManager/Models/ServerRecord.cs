using System.Collections.ObjectModel;

namespace RdpManager.Models;

public sealed class ServerRecord
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = string.Empty;
    public string GroupPath { get; set; } = string.Empty;
    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 3389;
    public ServerOsFamily OsFamily { get; set; }
    public string OsHint { get; set; } = string.Empty;
    public string Owner { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string PinnedCertificateThumbprint { get; set; } = string.Empty;
    public ObservableCollection<string> Tags { get; set; } = [];
    public CredentialProfile Credential { get; set; } = new();
    public DpiProfile DpiProfile { get; set; } = new();
    public ProxyProfile ProxyProfile { get; set; } = new();
    public MonitorSnapshot Monitor { get; set; } = new();
    public DateTimeOffset? LastConnectedAt { get; set; }

    public string HostPort => $"{Host}:{Port}";
    public string TagText => string.Join(", ", Tags);
    public string LastConnectedText => LastConnectedAt?.LocalDateTime.ToString("yyyy-MM-dd HH:mm") ?? "-";
}
