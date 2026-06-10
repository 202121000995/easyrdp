namespace RdpManager.Services;

public interface IDataRepository<TItem>
{
    IReadOnlyList<TItem> Load();
    void Save(IEnumerable<TItem> items);
}
