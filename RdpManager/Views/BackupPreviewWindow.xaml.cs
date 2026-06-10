using System.Windows;
using RdpManager.Models;

namespace RdpManager.Views;

public partial class BackupPreviewWindow : Window
{
    public BackupPreviewWindow(BackupPreview preview)
    {
        InitializeComponent();
        DataContext = preview;
        RestoreButton.IsEnabled = preview.IsValid;
    }

    private void RestoreButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
