using System.IO;
using System.Text.Json;
using RdpManager.Models;

namespace RdpManager.Services;

public sealed class BackupService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public void Export(
        string filePath,
        IEnumerable<ServerRecord> servers,
        IEnumerable<ConnectionLogEntry> logs,
        IEnumerable<AlertRecord> alerts,
        IEnumerable<AuditLogEntry>? auditLogs = null)
    {
        BackupPackage package = new()
        {
            ExportedAt = DateTimeOffset.Now,
            Servers = servers.ToList(),
            ConnectionLogs = logs.ToList(),
            Alerts = alerts.ToList(),
            AuditLogs = auditLogs?.ToList() ?? []
        };

        string json = JsonSerializer.Serialize(package, JsonOptions);
        File.WriteAllText(filePath, json);
    }

    public string ExportAutomatic(
        IEnumerable<ServerRecord> servers,
        IEnumerable<ConnectionLogEntry> logs,
        IEnumerable<AlertRecord> alerts,
        IEnumerable<AuditLogEntry> auditLogs,
        int retentionCount)
    {
        string backupDirectory = Path.Combine(AppDataPathService.DirectoryPath, "Backups");
        Directory.CreateDirectory(backupDirectory);

        string filePath = Path.Combine(backupDirectory, $"auto-{DateTime.Now:yyyyMMdd-HHmmss}.rdpcc-backup.json");
        Export(filePath, servers, logs, alerts, auditLogs);
        PruneAutomaticBackups(backupDirectory, retentionCount);
        return filePath;
    }

    public BackupPreview Preview(string filePath)
    {
        try
        {
            BackupPackage package = Import(filePath);
            return new BackupPreview
            {
                IsValid = true,
                FilePath = filePath,
                Package = package
            };
        }
        catch (Exception ex)
        {
            return new BackupPreview
            {
                IsValid = false,
                FilePath = filePath,
                ErrorMessage = ex.Message
            };
        }
    }

    public BackupPackage Import(string filePath)
    {
        string json = File.ReadAllText(filePath);
        BackupPackage? package = JsonSerializer.Deserialize<BackupPackage>(json, JsonOptions);

        if (package is null || package.Version != 1)
        {
            throw new InvalidOperationException("Unsupported or invalid backup package.");
        }

        ValidatePackage(package);

        return package;
    }

    private static void ValidatePackage(BackupPackage package)
    {
        if (package.Servers.Any(server => string.IsNullOrWhiteSpace(server.Host)))
        {
            throw new InvalidOperationException("Backup contains one or more servers without a host.");
        }

        if (package.Servers
            .GroupBy(server => $"{server.Host}:{server.Port}", StringComparer.OrdinalIgnoreCase)
            .Any(group => group.Count() > 1))
        {
            throw new InvalidOperationException("Backup contains duplicate server endpoints.");
        }
    }

    private static void PruneAutomaticBackups(string backupDirectory, int retentionCount)
    {
        int safeRetention = Math.Clamp(retentionCount, 1, 100);
        FileInfo[] files = new DirectoryInfo(backupDirectory)
            .GetFiles("auto-*.rdpcc-backup.json")
            .OrderByDescending(file => file.CreationTimeUtc)
            .ToArray();

        foreach (FileInfo file in files.Skip(safeRetention))
        {
            try
            {
                file.Delete();
            }
            catch
            {
                // Backup pruning must not block a restore.
            }
        }
    }
}
