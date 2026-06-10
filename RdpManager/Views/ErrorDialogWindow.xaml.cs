using System.Windows;

namespace RdpManager.Views;

public partial class ErrorDialogWindow : Window
{
    public ErrorDialogWindow(string title, string message, string details)
    {
        InitializeComponent();
        Title = title;
        TitleTextBlock.Text = title;
        MessageTextBlock.Text = message;
        DetailTextBox.Text = details;
    }

    private void CopyButton_Click(object sender, RoutedEventArgs e)
    {
        System.Windows.Clipboard.SetText(DetailTextBox.Text);
    }

    private void OkButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
    }
}
