using RdpManager.Models;

namespace RdpManager.Services;

public sealed class ConnectionLogRepository : SqliteCollectionRepository<ConnectionLogEntry>
{
    public ConnectionLogRepository()
        : base(
            "connection_logs",
            "connection-log.json",
            entry => entry.Id,
            entry => entry.Timestamp.UtcTicks.ToString("D20"))
    {
    }

    protected override IEnumerable<ConnectionLogEntry> PrepareForSave(IEnumerable<ConnectionLogEntry> entries)
    {
        return entries
            .OrderByDescending(entry => entry.Timestamp)
            .Take(1000)
            .ToList();
    }

    protected override IReadOnlyList<ConnectionLogEntry> DeserializeLegacyJson(string json)
    {
        return base.DeserializeLegacyJson(json)
            .OrderByDescending(entry => entry.Timestamp)
            .ToList();
    }

    protected override IReadOnlyList<SqliteColumnDefinition> ExtraColumns =>
    [
        new("timestamp", "TEXT"),
        new("server_id", "TEXT"),
        new("server_name", "TEXT"),
        new("host_port", "TEXT"),
        new("result", "TEXT"),
        new("proxy_mode", "TEXT")
    ];

    protected override IReadOnlyDictionary<string, object?> GetExtraColumnValues(ConnectionLogEntry entry)
    {
        return new Dictionary<string, object?>
        {
            ["timestamp"] = entry.Timestamp.UtcDateTime.ToString("O"),
            ["server_id"] = entry.ServerId,
            ["server_name"] = entry.ServerName,
            ["host_port"] = entry.HostPort,
            ["result"] = entry.Result,
            ["proxy_mode"] = entry.ProxyMode
        };
    }

    protected override IReadOnlyList<string> IndexStatements =>
    [
        "CREATE INDEX IF NOT EXISTS ix_connection_logs_timestamp ON connection_logs(timestamp);",
        "CREATE INDEX IF NOT EXISTS ix_connection_logs_server ON connection_logs(server_id, host_port);",
        "CREATE INDEX IF NOT EXISTS ix_connection_logs_result ON connection_logs(result);"
    ];
}
