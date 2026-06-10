using System.Collections.ObjectModel;
using System.Windows;
using RdpManager.Models;

namespace RdpManager.Views;

public partial class ImportPreviewWindow : Window
{
    private readonly ObservableCollection<ServerImportPreviewItem> _items;

    public ImportPreviewWindow(ObservableCollection<ServerImportPreviewItem> items)
    {
        InitializeComponent();
        _items = items;
        DataContext = _items;
        UpdateSummary();
    }

    public bool HasAccepted { get; private set; }

    private void SelectAllButton_Click(object sender, RoutedEventArgs e)
    {
        foreach (ServerImportPreviewItem item in _items)
        {
            item.IsSelected = item.Action != "Skip";
        }

        DataContext = null;
        DataContext = _items;
        UpdateSummary();
    }

    private void ClearButton_Click(object sender, RoutedEventArgs e)
    {
        foreach (ServerImportPreviewItem item in _items)
        {
            item.IsSelected = false;
        }

        DataContext = null;
        DataContext = _items;
        UpdateSummary();
    }

    private void ImportButton_Click(object sender, RoutedEventArgs e)
    {
        HasAccepted = true;
        DialogResult = true;
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }

    private void UpdateSummary()
    {
        int adds = _items.Count(item => item.Action == "Add");
        int updates = _items.Count(item => item.Action == "Update");
        int skips = _items.Count(item => item.Action == "Skip");
        SummaryText.Text = $"{_items.Count} records found. Add {adds}, update {updates}, unchanged {skips}.";
    }
}
