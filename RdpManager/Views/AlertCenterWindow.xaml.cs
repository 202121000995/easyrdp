using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Data;
using RdpManager.Models;

namespace RdpManager.Views;

public partial class AlertCenterWindow : Window
{
    private readonly ICollectionView? _alertsView;

    public AlertCenterWindow(ObservableCollection<AlertRecord> alerts)
    {
        InitializeComponent();
        AlertsGrid.ItemsSource = alerts;
        _alertsView = CollectionViewSource.GetDefaultView(alerts);
        _alertsView.Filter = FilterAlert;
    }

    public bool HasChanges { get; private set; }

    private bool FilterAlert(object item)
    {
        if (item is not AlertRecord alert)
        {
            return false;
        }

        return FilterComboBox.SelectedIndex switch
        {
            1 => true,
            2 => alert.IsOpen && alert.Level == AlertLevel.Critical,
            3 => alert.IsOpen && alert.Level == AlertLevel.Warning,
            4 => alert.IsOpen && alert.IsSilenced,
            _ => alert.IsOpen
        };
    }

    private void FilterComboBox_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        _alertsView?.Refresh();
    }

    private void AcknowledgeButton_Click(object sender, RoutedEventArgs e)
    {
        if (AlertsGrid.SelectedItem is AlertRecord alert)
        {
            alert.AcknowledgedAt = DateTimeOffset.Now;
            HasChanges = true;
            _alertsView?.Refresh();
        }
    }

    private void SilenceButton_Click(object sender, RoutedEventArgs e)
    {
        if (AlertsGrid.SelectedItem is AlertRecord alert)
        {
            alert.SilencedUntil = DateTimeOffset.Now.AddHours(1);
            HasChanges = true;
            _alertsView?.Refresh();
        }
    }

    private void ResolveButton_Click(object sender, RoutedEventArgs e)
    {
        if (AlertsGrid.SelectedItem is AlertRecord alert)
        {
            alert.ResolvedAt = DateTimeOffset.Now;
            alert.ResolutionNote = "Manually resolved";
            HasChanges = true;
            _alertsView?.Refresh();
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
