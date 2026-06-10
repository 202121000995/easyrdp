namespace RdpManager.Models;

public sealed class BackupPreview
{
    public bool IsValid { get; set; }
    public string FilePath { get; set; } = string.Empty;
    public string ErrorMessage { get; set; } = string.Empty;
    public BackupPackage Package { get; set; } = new();

    public int ServerCount => Package.Servers.Count;
    public int ConnectionLogCount => Package.ConnectionLogs.Count;
    public int AlertCount => Package.Alerts.Count;
    public int AuditLogCount => Package.AuditLogs.Count;
    public string ExportedText => Package.ExportedAt.LocalDateTime.ToString("yyyy-MM-dd HH:mm:ss");
    public string Summary => IsValid
        ? $"Servers {ServerCount}, connection logs {ConnectionLogCount}, alerts {AlertCount}, audit logs {AuditLogCount}"
        : ErrorMessage;
}
