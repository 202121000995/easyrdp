using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using RdpManager.Models;

namespace RdpManager.Views;

public partial class GroupManagementWindow : Window
{
    private readonly ObservableCollection<ServerRecord> _servers;

    public GroupManagementWindow(ObservableCollection<ServerRecord> servers)
    {
        InitializeComponent();
        _servers = servers;
        DataContext = new GroupManagementContext(_servers);
    }

    public bool HasChanges { get; private set; }
    public string ChangeSummary { get; private set; } = string.Empty;

    private void GroupListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        string group = GroupListBox.SelectedItem?.ToString() ?? string.Empty;
        OldGroupTextBox.Text = group;
        SelectedServerGroupTextBox.Text = group;
    }

    private void MoveSelectedButton_Click(object sender, RoutedEventArgs e)
    {
        if (ServerGrid.SelectedItem is not ServerRecord server)
        {
            return;
        }

        string newGroup = SelectedServerGroupTextBox.Text.Trim();
        if (newGroup.Length == 0)
        {
            return;
        }

        server.GroupPath = newGroup;
        HasChanges = true;
        ChangeSummary = $"Moved {server.Name} to {newGroup}.";
        RefreshContext();
    }

    private void RenameGroupButton_Click(object sender, RoutedEventArgs e)
    {
        string oldGroup = OldGroupTextBox.Text.Trim();
        string newGroup = NewGroupTextBox.Text.Trim();
        if (oldGroup.Length == 0 || newGroup.Length == 0)
        {
            return;
        }

        int count = 0;
        foreach (ServerRecord server in _servers.Where(server => server.GroupPath.StartsWith(oldGroup, StringComparison.OrdinalIgnoreCase)))
        {
            server.GroupPath = newGroup + server.GroupPath[oldGroup.Length..];
            count++;
        }

        HasChanges = count > 0;
        ChangeSummary = $"Renamed group {oldGroup} to {newGroup} for {count} server(s).";
        RefreshContext();
    }

    private void RefreshContext()
    {
        DataContext = new GroupManagementContext(_servers);
        ServerGrid.Items.Refresh();
    }

    private sealed class GroupManagementContext
    {
        public GroupManagementContext(ObservableCollection<ServerRecord> servers)
        {
            Servers = servers;
            Groups = new ObservableCollection<string>(
                servers
                    .Select(server => server.GroupPath)
                    .Where(group => !string.IsNullOrWhiteSpace(group))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Order(StringComparer.OrdinalIgnoreCase));
        }

        public ObservableCollection<ServerRecord> Servers { get; }
        public ObservableCollection<string> Groups { get; }
    }
}
