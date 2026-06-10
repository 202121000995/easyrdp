using RdpManager.Models;

namespace RdpManager.Services;

public sealed class AuditLogRepository : SqliteCollectionRepository<AuditLogEntry>
{
    public AuditLogRepository()
        : base(
            "audit_logs",
            "audit-log.json",
            entry => entry.Id,
            entry => entry.Timestamp.UtcTicks.ToString("D20"))
    {
    }

    protected override IEnumerable<AuditLogEntry> PrepareForSave(IEnumerable<AuditLogEntry> items)
    {
        return items
            .OrderByDescending(item => item.Timestamp)
            .Take(3000)
            .ToList();
    }

    protected override IReadOnlyList<AuditLogEntry> DeserializeLegacyJson(string json)
    {
        return base.DeserializeLegacyJson(json)
            .OrderByDescending(item => item.Timestamp)
            .ToList();
    }

    protected override IReadOnlyList<SqliteColumnDefinition> ExtraColumns =>
    [
        new("timestamp", "TEXT"),
        new("action", "TEXT"),
        new("target_type", "TEXT"),
        new("target_name", "TEXT"),
        new("result", "TEXT")
    ];

    protected override IReadOnlyDictionary<string, object?> GetExtraColumnValues(AuditLogEntry entry)
    {
        return new Dictionary<string, object?>
        {
            ["timestamp"] = entry.Timestamp.UtcDateTime.ToString("O"),
            ["action"] = entry.Action,
            ["target_type"] = entry.TargetType,
            ["target_name"] = entry.TargetName,
            ["result"] = entry.Result
        };
    }

    protected override IReadOnlyList<string> IndexStatements =>
    [
        "CREATE INDEX IF NOT EXISTS ix_audit_logs_timestamp ON audit_logs(timestamp);",
        "CREATE INDEX IF NOT EXISTS ix_audit_logs_action ON audit_logs(action);",
        "CREATE INDEX IF NOT EXISTS ix_audit_logs_result ON audit_logs(result);"
    ];
}
