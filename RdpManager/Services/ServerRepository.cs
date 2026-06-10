using System.Text.Json;
using RdpManager.Models;

namespace RdpManager.Services;

public sealed class ServerRepository : SqliteCollectionRepository<ServerRecord>
{
    public ServerRepository()
        : base(
            "servers",
            "servers.json",
            server => server.Id,
            server => server.Name)
    {
    }

    protected override IReadOnlyList<ServerRecord> DeserializeLegacyJson(string json)
    {
        string trimmedJson = json.TrimStart();
        if (trimmedJson.StartsWith("[", StringComparison.Ordinal))
        {
            return JsonSerializer.Deserialize<List<ServerRecord>>(json, JsonOptions) ?? [];
        }

        ServerRecord? server = JsonSerializer.Deserialize<ServerRecord>(json, JsonOptions);
        return server is null ? [] : [server];
    }

    protected override IReadOnlyList<SqliteColumnDefinition> ExtraColumns =>
    [
        new("name", "TEXT"),
        new("host", "TEXT"),
        new("port", "INTEGER"),
        new("group_path", "TEXT"),
        new("owner", "TEXT"),
        new("os_hint", "TEXT"),
        new("monitor_status", "TEXT"),
        new("last_connected_at", "TEXT")
    ];

    protected override IReadOnlyDictionary<string, object?> GetExtraColumnValues(ServerRecord server)
    {
        return new Dictionary<string, object?>
        {
            ["name"] = server.Name,
            ["host"] = server.Host,
            ["port"] = server.Port,
            ["group_path"] = server.GroupPath,
            ["owner"] = server.Owner,
            ["os_hint"] = server.OsHint,
            ["monitor_status"] = server.Monitor.Status.ToString(),
            ["last_connected_at"] = server.LastConnectedAt?.UtcDateTime.ToString("O")
        };
    }

    protected override IReadOnlyList<string> IndexStatements =>
    [
        "CREATE INDEX IF NOT EXISTS ix_servers_endpoint ON servers(host, port);",
        "CREATE INDEX IF NOT EXISTS ix_servers_group ON servers(group_path);",
        "CREATE INDEX IF NOT EXISTS ix_servers_status ON servers(monitor_status);"
    ];
}
