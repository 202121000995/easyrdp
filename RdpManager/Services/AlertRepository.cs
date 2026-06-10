using RdpManager.Models;

namespace RdpManager.Services;

public sealed class AlertRepository : SqliteCollectionRepository<AlertRecord>
{
    public AlertRepository()
        : base(
            "alerts",
            "alerts.json",
            alert => alert.Id,
            alert => alert.CreatedAt.UtcTicks.ToString("D20"))
    {
    }

    protected override IEnumerable<AlertRecord> PrepareForSave(IEnumerable<AlertRecord> alerts)
    {
        return alerts
            .OrderByDescending(alert => alert.CreatedAt)
            .Take(2000)
            .ToList();
    }

    protected override IReadOnlyList<AlertRecord> DeserializeLegacyJson(string json)
    {
        return base.DeserializeLegacyJson(json)
            .OrderByDescending(alert => alert.CreatedAt)
            .ToList();
    }

    protected override IReadOnlyList<SqliteColumnDefinition> ExtraColumns =>
    [
        new("created_at", "TEXT"),
        new("server_id", "TEXT"),
        new("server_name", "TEXT"),
        new("type", "TEXT"),
        new("level", "TEXT"),
        new("is_open", "INTEGER")
    ];

    protected override IReadOnlyDictionary<string, object?> GetExtraColumnValues(AlertRecord alert)
    {
        return new Dictionary<string, object?>
        {
            ["created_at"] = alert.CreatedAt.UtcDateTime.ToString("O"),
            ["server_id"] = alert.ServerId,
            ["server_name"] = alert.ServerName,
            ["type"] = alert.Type,
            ["level"] = alert.Level.ToString(),
            ["is_open"] = alert.IsOpen ? 1 : 0
        };
    }

    protected override IReadOnlyList<string> IndexStatements =>
    [
        "CREATE INDEX IF NOT EXISTS ix_alerts_created ON alerts(created_at);",
        "CREATE INDEX IF NOT EXISTS ix_alerts_server ON alerts(server_id);",
        "CREATE INDEX IF NOT EXISTS ix_alerts_open ON alerts(is_open, level);"
    ];
}
