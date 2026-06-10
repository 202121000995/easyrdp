using System.Collections.ObjectModel;
using System.Windows;
using RdpManager.Models;
using RdpManager.Services;

namespace RdpManager.Views;

public partial class ServerEditorWindow : Window
{
    private readonly DpiRecommendationService _dpiRecommendationService = new();
    private readonly CredentialVaultService _credentialVaultService = new();
    private readonly ServerRecord? _editingServer;

    public ServerRecord? Server { get; private set; }

    public ServerEditorWindow()
    {
        InitializeComponent();
    }

    public ServerEditorWindow(ServerRecord server)
        : this()
    {
        _editingServer = server;
        Title = "编辑服务器";
        LoadServer(server);
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        string name = NameTextBox.Text.Trim();
        string host = HostTextBox.Text.Trim();

        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(host))
        {
            System.Windows.MessageBox.Show(this, "请填写服务器名称和地址。", "缺少信息", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!int.TryParse(PortTextBox.Text.Trim(), out int port) || port is <= 0 or > 65535)
        {
            System.Windows.MessageBox.Show(this, "端口必须是 1 到 65535 之间的数字。", "端口无效", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        ServerOsFamily osFamily = OsComboBox.SelectedIndex switch
        {
            0 => ServerOsFamily.Legacy2008R2,
            1 => ServerOsFamily.Transitional2012,
            2 => ServerOsFamily.Modern2016Plus,
            _ => ServerOsFamily.Unknown
        };

        ProxyMode proxyMode = ProxyModeComboBox.SelectedIndex switch
        {
            1 => ProxyMode.Socks5,
            2 => ProxyMode.RdGateway,
            _ => ProxyMode.Direct
        };

        int.TryParse(ProxyPortTextBox.Text.Trim(), out int proxyPort);
        string encryptedPassword = string.Empty;

        if (SavePasswordCheckBox.IsChecked == true)
        {
            encryptedPassword = string.IsNullOrEmpty(PasswordBox.Password)
                ? _editingServer?.Credential.EncryptedPassword ?? string.Empty
                : _credentialVaultService.ProtectPassword(PasswordBox.Password);
        }

        Server = new ServerRecord
        {
            Id = _editingServer?.Id ?? Guid.NewGuid().ToString("N"),
            Name = name,
            Host = host,
            Port = port,
            OsFamily = osFamily,
            OsHint = GetOsHint(osFamily),
            GroupPath = string.IsNullOrWhiteSpace(GroupTextBox.Text) ? "Default" : GroupTextBox.Text.Trim(),
            Owner = OwnerTextBox.Text.Trim(),
            Description = DescriptionTextBox.Text.Trim(),
            PinnedCertificateThumbprint = CertificateThumbprintTextBox.Text.Trim(),
            Tags = ParseTags(TagsTextBox.Text),
            Credential = new CredentialProfile
            {
                Id = _editingServer?.Credential.Id ?? Guid.NewGuid().ToString("N"),
                Name = string.IsNullOrWhiteSpace(name) ? host : name,
                Domain = DomainTextBox.Text.Trim(),
                Username = UsernameTextBox.Text.Trim(),
                EncryptedPassword = encryptedPassword
            },
            DpiProfile = _dpiRecommendationService.Recommend(osFamily, 2560, 1440, 150, DpiPreference.Balanced),
            ProxyProfile = new ProxyProfile
            {
                Name = proxyMode == ProxyMode.Direct ? "Direct" : proxyMode.ToString(),
                Mode = proxyMode,
                Host = ProxyHostTextBox.Text.Trim(),
                Port = proxyPort,
                DnsMode = proxyMode == ProxyMode.Socks5 ? "Proxy" : "Local"
            },
            Monitor = new MonitorSnapshot
            {
                Status = _editingServer?.Monitor.Status ?? MonitorStatus.Warning,
                PingLatencyMs = _editingServer?.Monitor.PingLatencyMs,
                RdpPortLatencyMs = _editingServer?.Monitor.RdpPortLatencyMs,
                HandshakeMs = _editingServer?.Monitor.HandshakeMs,
                LastOnlineAt = _editingServer?.Monitor.LastOnlineAt ?? DateTimeOffset.Now,
                FailureCount = _editingServer?.Monitor.FailureCount ?? 0,
                AlertCount = _editingServer?.Monitor.AlertCount ?? 0
            },
            LastConnectedAt = _editingServer?.LastConnectedAt
        };

        DialogResult = true;
        Close();
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private static ObservableCollection<string> ParseTags(string text)
    {
        char[] separators = [',', ';', ' '];
        IEnumerable<string> tags = text
            .Split(separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase);

        return new ObservableCollection<string>(tags);
    }

    private static string GetOsHint(ServerOsFamily osFamily)
    {
        return osFamily switch
        {
            ServerOsFamily.Legacy2008R2 => "Windows Server 2008 R2",
            ServerOsFamily.Transitional2012 => "Windows Server 2012 / 2012 R2",
            ServerOsFamily.Modern2016Plus => "Windows Server 2016+",
            _ => "Unknown"
        };
    }

    private void LoadServer(ServerRecord server)
    {
        NameTextBox.Text = server.Name;
        HostTextBox.Text = server.Host;
        PortTextBox.Text = server.Port.ToString();
        OsComboBox.SelectedIndex = server.OsFamily switch
        {
            ServerOsFamily.Legacy2008R2 => 0,
            ServerOsFamily.Transitional2012 => 1,
            ServerOsFamily.Modern2016Plus => 2,
            _ => 3
        };
        GroupTextBox.Text = server.GroupPath;
        OwnerTextBox.Text = server.Owner;
        DomainTextBox.Text = server.Credential.Domain;
        UsernameTextBox.Text = server.Credential.Username;
        SavePasswordCheckBox.IsChecked = server.Credential.HasPassword;
        TagsTextBox.Text = string.Join(", ", server.Tags);
        CertificateThumbprintTextBox.Text = server.PinnedCertificateThumbprint;
        DescriptionTextBox.Text = server.Description;
        ProxyModeComboBox.SelectedIndex = server.ProxyProfile.Mode switch
        {
            ProxyMode.Socks5 => 1,
            ProxyMode.RdGateway => 2,
            _ => 0
        };
        ProxyHostTextBox.Text = server.ProxyProfile.Host;
        ProxyPortTextBox.Text = server.ProxyProfile.Port > 0 ? server.ProxyProfile.Port.ToString() : string.Empty;
    }
}
