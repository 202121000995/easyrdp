using System.Collections.ObjectModel;

namespace RdpManager.Models;

public sealed class GroupNode
{
    public string Name { get; init; } = string.Empty;
    public string Path { get; init; } = string.Empty;
    public ObservableCollection<GroupNode> Children { get; } = [];
}
