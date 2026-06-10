using System.Windows;
using RdpManager.Adapters.ActiveX;
using RdpManager.Models;

namespace RdpManager.Views;

public partial class RdpSessionWindow : Window
{
    private readonly RdpConnectionSettings _settings;
    private readonly MsRdpClientHost _rdpClientHost = new();

    public RdpSessionWindow(RdpConnectionSettings settings, string title)
    {
        _settings = settings;
        InitializeComponent();
        Title = title;
        RdpHost.Child = _rdpClientHost;
        Loaded += RdpSessionWindow_Loaded;
        Closing += RdpSessionWindow_Closing;
    }

    private void RdpSessionWindow_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            _rdpClientHost.Connect(_settings);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(this, ex.Message, "RDP ActiveX 连接失败", MessageBoxButton.OK, MessageBoxImage.Warning);
            Close();
        }
    }

    private void RdpSessionWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        _rdpClientHost.DisconnectSession();
    }
}
