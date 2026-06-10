using System.Windows;
using System.Windows.Threading;
using RdpManager.Adapters;
using RdpManager.Adapters.ActiveX;
using RdpManager.Models;

namespace RdpManager.Views;

public partial class RdpSessionView : System.Windows.Controls.UserControl
{
    private readonly RdpConnectionSettings _settings;
    private readonly MsRdpClientHost _rdpClientHost = new();
    private readonly DispatcherTimer _stateTimer = new();
    private WindowState _previousWindowState;
    private WindowStyle _previousWindowStyle;
    private ResizeMode _previousResizeMode;
    private bool _isFullScreen;

    public event EventHandler? FallbackLaunched;

    public RdpSessionView(RdpConnectionSettings settings)
    {
        _settings = settings;
        InitializeComponent();
        RdpHost.Child = _rdpClientHost;
        StatusText.Text = $"{settings.RdpHostForControl}:{settings.RdpPortForControl}";
        _stateTimer.Interval = TimeSpan.FromSeconds(1);
        _stateTimer.Tick += StateTimer_Tick;
        Loaded += RdpSessionView_Loaded;
        Unloaded += RdpSessionView_Unloaded;
    }

    private void RdpSessionView_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            _rdpClientHost.Connect(_settings);
            StatusText.Text = $"连接中 {_settings.RdpHostForControl}:{_settings.RdpPortForControl}";
            _stateTimer.Start();
        }
        catch (Exception ex)
        {
            StatusText.Text = "内嵌连接失败，已回退 mstsc";
            RdpSessionAdapter.LaunchExternal(_settings);
            FallbackLaunched?.Invoke(this, EventArgs.Empty);
            System.Windows.MessageBox.Show(ex.Message, "RDP ActiveX 连接失败，已回退 mstsc", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void RdpSessionView_Unloaded(object sender, RoutedEventArgs e)
    {
        _stateTimer.Stop();
        _rdpClientHost.DisconnectSession();
    }

    private void StateTimer_Tick(object? sender, EventArgs e)
    {
        int connectedState = _rdpClientHost.GetConnectedState();
        StatusText.Text = connectedState switch
        {
            0 => "已断开",
            1 => $"已连接 {_settings.RdpHostForControl}:{_settings.RdpPortForControl}",
            _ => "连接状态未知"
        };
    }

    private void DisconnectButton_Click(object sender, RoutedEventArgs e)
    {
        _rdpClientHost.DisconnectSession();
        _stateTimer.Stop();
        StatusText.Text = "已断开";
    }

    private void ReconnectButton_Click(object sender, RoutedEventArgs e)
    {
        Reconnect();
    }

    private void RefreshDpiButton_Click(object sender, RoutedEventArgs e)
    {
        Reconnect();
        StatusText.Text = "已刷新 DPI 策略";
    }

    private void FullScreenButton_Click(object sender, RoutedEventArgs e)
    {
        Window? window = Window.GetWindow(this);
        if (window is null)
        {
            return;
        }

        if (!_isFullScreen)
        {
            _previousWindowState = window.WindowState;
            _previousWindowStyle = window.WindowStyle;
            _previousResizeMode = window.ResizeMode;
            window.WindowStyle = WindowStyle.None;
            window.ResizeMode = ResizeMode.NoResize;
            window.WindowState = WindowState.Maximized;
            _isFullScreen = true;
        }
        else
        {
            window.WindowStyle = _previousWindowStyle;
            window.ResizeMode = _previousResizeMode;
            window.WindowState = _previousWindowState;
            _isFullScreen = false;
        }
    }

    private void CopyHostButton_Click(object sender, RoutedEventArgs e)
    {
        System.Windows.Clipboard.SetText($"{_settings.TargetHost}:{_settings.TargetPort}");
        StatusText.Text = "已复制 IP";
    }

    private void CopyUsernameButton_Click(object sender, RoutedEventArgs e)
    {
        string username = GetStringProperty("username");
        if (!string.IsNullOrWhiteSpace(username))
        {
            System.Windows.Clipboard.SetText(username);
            StatusText.Text = "已复制用户名";
        }
    }

    private void Reconnect()
    {
        try
        {
            _rdpClientHost.DisconnectSession();
            _rdpClientHost.Connect(_settings);
            _stateTimer.Start();
            StatusText.Text = "已重连";
        }
        catch (Exception ex)
        {
            StatusText.Text = "重连失败";
            System.Windows.MessageBox.Show(ex.Message, "RDP ActiveX 重连失败", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private string GetStringProperty(string name)
    {
        string prefix = $"{name}:";
        string? property = _settings.RdpProperties.FirstOrDefault(value => value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
        if (property is null)
        {
            return string.Empty;
        }

        string[] parts = property.Split(':', 3);
        return parts.Length == 3 ? parts[2] : string.Empty;
    }
}
