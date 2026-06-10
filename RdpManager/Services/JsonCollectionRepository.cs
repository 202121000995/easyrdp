using System.IO;
using System.Text.Json;

namespace RdpManager.Services;

public abstract class JsonCollectionRepository<TItem> : IDataRepository<TItem>
{
    protected static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    protected JsonCollectionRepository(string fileName)
    {
        FilePath = AppDataPathService.GetFilePath(fileName);
    }

    protected string FilePath { get; }

    public virtual IReadOnlyList<TItem> Load()
    {
        if (!File.Exists(FilePath))
        {
            return [];
        }

        try
        {
            string json = File.ReadAllText(FilePath);
            return Deserialize(json);
        }
        catch
        {
            return [];
        }
    }

    public virtual void Save(IEnumerable<TItem> items)
    {
        string json = JsonSerializer.Serialize(PrepareForSave(items), JsonOptions);
        string tempPath = $"{FilePath}.tmp";
        File.WriteAllText(tempPath, json);
        File.Copy(tempPath, FilePath, overwrite: true);
        File.Delete(tempPath);
    }

    protected virtual IReadOnlyList<TItem> Deserialize(string json)
    {
        return JsonSerializer.Deserialize<List<TItem>>(json, JsonOptions) ?? [];
    }

    protected virtual IEnumerable<TItem> PrepareForSave(IEnumerable<TItem> items)
    {
        return items;
    }
}
