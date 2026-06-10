namespace RdpManager.Models;

public sealed class BackupPackage
{
    public int Version { get; set; } = 1;
    public DateTimeOffset ExportedAt { get; set; } = DateTimeOffset.Now;
    public List<ServerRecord> Servers { get; set; } = [];
    public List<ConnectionLogEntry> ConnectionLogs { get; set; } = [];
    public List<AlertRecord> Alerts { get; set; } = [];
    public List<AuditLogEntry> AuditLogs { get; set; } = [];
}
