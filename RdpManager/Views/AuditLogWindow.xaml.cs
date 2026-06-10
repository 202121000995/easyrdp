using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using RdpManager.Models;

namespace RdpManager.Views;

public partial class AuditLogWindow : Window
{
    private readonly ICollectionView _view;

    public AuditLogWindow(ObservableCollection<AuditLogEntry> entries)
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
        if (item is not AuditLogEntry entry)
        {
            return false;
        }

        string query = SearchTextBox?.Text.Trim() ?? string.Empty;
        if (query.Length == 0)
        {
            return true;
        }

        return Contains(entry.Action, query)
            || Contains(entry.TargetType, query)
            || Contains(entry.TargetName, query)
            || Contains(entry.TargetKey, query)
            || Contains(entry.Result, query)
            || Contains(entry.Details, query);
    }

    private static bool Contains(string value, string query)
    {
        return value.Contains(query, StringComparison.OrdinalIgnoreCase);
    }
}
