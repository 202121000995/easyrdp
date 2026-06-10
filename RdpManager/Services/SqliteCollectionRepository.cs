using System.IO;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace RdpManager.Services;

public abstract class SqliteCollectionRepository<TItem> : IDataRepository<TItem>
{
    protected static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private readonly string _tableName;
    private readonly string _legacyJsonFileName;
    private readonly Func<TItem, string> _keySelector;
    private readonly Func<TItem, string> _sortKeySelector;

    protected SqliteCollectionRepository(
        string tableName,
        string legacyJsonFileName,
        Func<TItem, string> keySelector,
        Func<TItem, string> sortKeySelector)
    {
        _tableName = tableName;
        _legacyJsonFileName = legacyJsonFileName;
        _keySelector = keySelector;
        _sortKeySelector = sortKeySelector;
    }

    private string ConnectionString => new SqliteConnectionStringBuilder
    {
        DataSource = AppDataPathService.GetFilePath("rdp-command-center.db")
    }.ToString();

    public IReadOnlyList<TItem> Load()
    {
        EnsureTable();
        List<TItem> items = LoadFromSqlite();
        if (items.Count > 0)
        {
            return items;
        }

        string legacyPath = AppDataPathService.GetFilePath(_legacyJsonFileName);
        if (!File.Exists(legacyPath))
        {
            return [];
        }

        try
        {
            IReadOnlyList<TItem> legacyItems = DeserializeLegacyJson(File.ReadAllText(legacyPath));
            if (legacyItems.Count > 0)
            {
                Save(legacyItems);
            }

            return legacyItems;
        }
        catch
        {
            return [];
        }
    }

    public void Save(IEnumerable<TItem> items)
    {
        EnsureTable();

        using SqliteConnection connection = new(ConnectionString);
        connection.Open();
        using SqliteTransaction transaction = connection.BeginTransaction();

        using (SqliteCommand deleteCommand = connection.CreateCommand())
        {
            deleteCommand.Transaction = transaction;
            deleteCommand.CommandText = $"DELETE FROM {_tableName};";
            deleteCommand.ExecuteNonQuery();
        }

        foreach (TItem item in PrepareForSave(items))
        {
            IReadOnlyDictionary<string, object?> extraValues = GetExtraColumnValues(item);
            string extraColumnList = extraValues.Count == 0 ? string.Empty : ", " + string.Join(", ", extraValues.Keys);
            string extraParameterList = extraValues.Count == 0 ? string.Empty : ", " + string.Join(", ", extraValues.Keys.Select(key => $"${key}"));

            using SqliteCommand insertCommand = connection.CreateCommand();
            insertCommand.Transaction = transaction;
            insertCommand.CommandText =
                $"INSERT OR REPLACE INTO {_tableName} (id, sort_key, json{extraColumnList}) VALUES ($id, $sort_key, $json{extraParameterList});";
            insertCommand.Parameters.AddWithValue("$id", _keySelector(item));
            insertCommand.Parameters.AddWithValue("$sort_key", _sortKeySelector(item));
            insertCommand.Parameters.AddWithValue("$json", JsonSerializer.Serialize(item, JsonOptions));
            foreach (KeyValuePair<string, object?> value in extraValues)
            {
                insertCommand.Parameters.AddWithValue($"${value.Key}", value.Value ?? DBNull.Value);
            }

            insertCommand.ExecuteNonQuery();
        }

        transaction.Commit();
    }

    protected virtual IReadOnlyList<TItem> DeserializeLegacyJson(string json)
    {
        return JsonSerializer.Deserialize<List<TItem>>(json, JsonOptions) ?? [];
    }

    protected virtual IEnumerable<TItem> PrepareForSave(IEnumerable<TItem> items)
    {
        return items;
    }

    protected virtual IReadOnlyList<SqliteColumnDefinition> ExtraColumns => [];

    protected virtual IReadOnlyDictionary<string, object?> GetExtraColumnValues(TItem item)
    {
        return new Dictionary<string, object?>();
    }

    protected virtual IReadOnlyList<string> IndexStatements => [];

    private void EnsureTable()
    {
        using SqliteConnection connection = new(ConnectionString);
        connection.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText =
            $"""
            CREATE TABLE IF NOT EXISTS {_tableName} (
                id TEXT PRIMARY KEY,
                sort_key TEXT NOT NULL,
                json TEXT NOT NULL
            );
            """;
        command.ExecuteNonQuery();
        EnsureExtraColumns(connection);
        EnsureIndexes(connection);
    }

    private void EnsureExtraColumns(SqliteConnection connection)
    {
        HashSet<string> existingColumns = [];
        using (SqliteCommand pragmaCommand = connection.CreateCommand())
        {
            pragmaCommand.CommandText = $"PRAGMA table_info({_tableName});";
            using SqliteDataReader reader = pragmaCommand.ExecuteReader();
            while (reader.Read())
            {
                existingColumns.Add(reader.GetString(1));
            }
        }

        foreach (SqliteColumnDefinition column in ExtraColumns)
        {
            if (existingColumns.Contains(column.Name))
            {
                continue;
            }

            using SqliteCommand alterCommand = connection.CreateCommand();
            alterCommand.CommandText = $"ALTER TABLE {_tableName} ADD COLUMN {column.Name} {column.Type};";
            alterCommand.ExecuteNonQuery();
        }
    }

    private void EnsureIndexes(SqliteConnection connection)
    {
        foreach (string statement in IndexStatements)
        {
            using SqliteCommand indexCommand = connection.CreateCommand();
            indexCommand.CommandText = statement;
            indexCommand.ExecuteNonQuery();
        }
    }

    private List<TItem> LoadFromSqlite()
    {
        List<TItem> items = [];

        using SqliteConnection connection = new(ConnectionString);
        connection.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = $"SELECT json FROM {_tableName} ORDER BY sort_key DESC;";

        using SqliteDataReader reader = command.ExecuteReader();
        while (reader.Read())
        {
            TItem? item = JsonSerializer.Deserialize<TItem>(reader.GetString(0), JsonOptions);
            if (item is not null)
            {
                items.Add(item);
            }
        }

        return items;
    }
}
