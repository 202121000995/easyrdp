using System.Windows;
using RdpManager.Models;

namespace RdpManager.Views;

public partial class BatchSettingsWindow : Window
{
    public DpiPreference DpiPreference { get; private set; } = DpiPreference.Balanced;
    public ProxyMode ProxyMode { get; private set; } = ProxyMode.Direct;
    public string ProxyHost { get; private set; } = string.Empty;
    public int ProxyPort { get; private set; }
    public string Username { get; private set; } = string.Empty;
    public string Domain { get; private set; } = string.Empty;
    public string GroupPath { get; private set; } = string.Empty;
    public string Tags { get; private set; } = string.Empty;

    public BatchSettingsWindow()
    {
        InitializeComponent();
    }

    private void ApplyButton_Click(object sender, RoutedEventArgs e)
    {
        DpiPreference = DpiPreferenceComboBox.SelectedIndex switch
        {
            1 => DpiPreference.ClarityFirst,
            2 => DpiPreference.ReadabilityFirst,
            3 => DpiPreference.PerformanceFirst,
            _ => DpiPreference.Balanced
        };

        ProxyMode = ProxyModeComboBox.SelectedIndex switch
        {
            1 => ProxyMode.Socks5,
            2 => ProxyMode.RdGateway,
            _ => ProxyMode.Direct
        };

        int.TryParse(ProxyPortTextBox.Text.Trim(), out int proxyPort);
        ProxyPort = proxyPort;
        ProxyHost = ProxyHostTextBox.Text.Trim();
        Username = UsernameTextBox.Text.Trim();
        Domain = DomainTextBox.Text.Trim();
        GroupPath = GroupPathTextBox.Text.Trim();
        Tags = TagsTextBox.Text.Trim();

        DialogResult = true;
        Close();
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
