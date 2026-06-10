using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using RdpManager.Models;

namespace RdpManager.Views;

public partial class ConnectionHistoryWindow : Window
{
    private readonly ICollectionView _view;

    public ConnectionHistoryWindow(ObservableCollection<ConnectionLogEntry> entries)
    {
        InitializeComponent();
        _view = CollectionViewSource.GetDefaultView(entries);
        _view.Filter = FilterEntry;
        DataContext = _view;
        EmptyStateTextBlock.Visibility = entries.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SearchTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        _view.Refresh();
    }

    private bool FilterEntry(object item)
    {
        if (item is not ConnectionLogEntry entry)
        {
            return false;
        }

        string query = SearchTextBox?.Text.Trim() ?? string.Empty;
        if (query.Length == 0)
        {
            return true;
        }

        return Contains(entry.ServerName, query)
            || Contains(entry.HostPort, query)
            || Contains(entry.Result, query)
            || Contains(entry.ProxyMode, query)
            || Contains(entry.RouteSummary, query)
            || Contains(entry.Message, query);
    }

    private static bool Contains(string value, string query)
    {
        return value.Contains(query, StringComparison.OrdinalIgnoreCase);
    }
}
