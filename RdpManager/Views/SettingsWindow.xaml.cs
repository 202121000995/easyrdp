using System.Windows;
using RdpManager.Models;

namespace RdpManager.Views;

public partial class SettingsWindow : Window
{
    public AppSettings Settings { get; private set; }

    public SettingsWindow(AppSettings settings)
    {
        Settings = new AppSettings
        {
            DefaultPort = settings.DefaultPort,
            DefaultUsername = settings.DefaultUsername,
            DefaultGroup = settings.DefaultGroup,
            DefaultDpiPreference = settings.DefaultDpiPreference,
            PrecheckTimeoutMilliseconds = settings.PrecheckTimeoutMilliseconds,
            LogRetentionDays = settings.LogRetentionDays,
            EnforceCertificateForTunnels = settings.EnforceCertificateForTunnels,
            PreferExternalMstsc = settings.PreferExternalMstsc,
            EnableBackgroundMonitoring = settings.EnableBackgroundMonitoring,
            BackgroundMonitorIntervalSeconds = settings.BackgroundMonitorIntervalSeconds,
            BackgroundMonitorConcurrency = settings.BackgroundMonitorConcurrency,
            AlertAfterFailureCount = settings.AlertAfterFailureCount,
            SlowResponseThresholdMilliseconds = settings.SlowResponseThresholdMilliseconds,
            AlertOnPingUnreachable = settings.AlertOnPingUnreachable,
            AlertOnRdpPortClosed = settings.AlertOnRdpPortClosed,
            AlertOnCertificateChanged = settings.AlertOnCertificateChanged,
            AlertOnSlowResponse = settings.AlertOnSlowResponse,
            CreateBackupBeforeRestore = settings.CreateBackupBeforeRestore,
            AutomaticBackupRetentionCount = settings.AutomaticBackupRetentionCount
        };

        InitializeComponent();
        LoadSettings();
    }

    private void LoadSettings()
    {
        DefaultPortTextBox.Text = Settings.DefaultPort.ToString();
        DefaultUsernameTextBox.Text = Settings.DefaultUsername;
        DefaultGroupTextBox.Text = Settings.DefaultGroup;
        DefaultDpiComboBox.SelectedIndex = Settings.DefaultDpiPreference switch
        {
            DpiPreference.ClarityFirst => 1,
            DpiPreference.ReadabilityFirst => 2,
            DpiPreference.PerformanceFirst => 3,
            _ => 0
        };
        PrecheckTimeoutTextBox.Text = Settings.PrecheckTimeoutMilliseconds.ToString();
        LogRetentionTextBox.Text = Settings.LogRetentionDays.ToString();
        EnforceCertificateCheckBox.IsChecked = Settings.EnforceCertificateForTunnels;
        PreferExternalMstscCheckBox.IsChecked = Settings.PreferExternalMstsc;
        EnableBackgroundMonitoringCheckBox.IsChecked = Settings.EnableBackgroundMonitoring;
        BackgroundMonitorIntervalTextBox.Text = Settings.BackgroundMonitorIntervalSeconds.ToString();
        BackgroundMonitorConcurrencyTextBox.Text = Settings.BackgroundMonitorConcurrency.ToString();
        AlertAfterFailureCountTextBox.Text = Settings.AlertAfterFailureCount.ToString();
        SlowResponseThresholdTextBox.Text = Settings.SlowResponseThresholdMilliseconds.ToString();
        AlertOnPingUnreachableCheckBox.IsChecked = Settings.AlertOnPingUnreachable;
        AlertOnRdpPortClosedCheckBox.IsChecked = Settings.AlertOnRdpPortClosed;
        AlertOnCertificateChangedCheckBox.IsChecked = Settings.AlertOnCertificateChanged;
        AlertOnSlowResponseCheckBox.IsChecked = Settings.AlertOnSlowResponse;
        CreateBackupBeforeRestoreCheckBox.IsChecked = Settings.CreateBackupBeforeRestore;
        AutomaticBackupRetentionTextBox.Text = Settings.AutomaticBackupRetentionCount.ToString();
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(DefaultPortTextBox.Text.Trim(), out int port) || port is <= 0 or > 65535)
        {
            System.Windows.MessageBox.Show(this, "默认端口无效。", "设置", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        Settings.DefaultPort = port;
        Settings.DefaultUsername = DefaultUsernameTextBox.Text.Trim();
        Settings.DefaultGroup = string.IsNullOrWhiteSpace(DefaultGroupTextBox.Text) ? "Default" : DefaultGroupTextBox.Text.Trim();
        Settings.DefaultDpiPreference = DefaultDpiComboBox.SelectedIndex switch
        {
            1 => DpiPreference.ClarityFirst,
            2 => DpiPreference.ReadabilityFirst,
            3 => DpiPreference.PerformanceFirst,
            _ => DpiPreference.Balanced
        };
        Settings.PrecheckTimeoutMilliseconds = int.TryParse(PrecheckTimeoutTextBox.Text.Trim(), out int timeout)
            ? Math.Clamp(timeout, 500, 30000)
            : 1500;
        Settings.LogRetentionDays = int.TryParse(LogRetentionTextBox.Text.Trim(), out int retention)
            ? Math.Clamp(retention, 1, 3650)
            : 30;
        Settings.EnforceCertificateForTunnels = EnforceCertificateCheckBox.IsChecked == true;
        Settings.PreferExternalMstsc = PreferExternalMstscCheckBox.IsChecked == true;
        Settings.EnableBackgroundMonitoring = EnableBackgroundMonitoringCheckBox.IsChecked == true;
        Settings.BackgroundMonitorIntervalSeconds = int.TryParse(BackgroundMonitorIntervalTextBox.Text.Trim(), out int interval)
            ? Math.Clamp(interval, 10, 86400)
            : 60;
        Settings.BackgroundMonitorConcurrency = int.TryParse(BackgroundMonitorConcurrencyTextBox.Text.Trim(), out int concurrency)
            ? Math.Clamp(concurrency, 1, 16)
            : 4;
        Settings.AlertAfterFailureCount = int.TryParse(AlertAfterFailureCountTextBox.Text.Trim(), out int alertFailures)
            ? Math.Clamp(alertFailures, 1, 100)
            : 1;
        Settings.SlowResponseThresholdMilliseconds = int.TryParse(SlowResponseThresholdTextBox.Text.Trim(), out int slowThreshold)
            ? Math.Clamp(slowThreshold, 50, 30000)
            : 800;
        Settings.AlertOnPingUnreachable = AlertOnPingUnreachableCheckBox.IsChecked == true;
        Settings.AlertOnRdpPortClosed = AlertOnRdpPortClosedCheckBox.IsChecked == true;
        Settings.AlertOnCertificateChanged = AlertOnCertificateChangedCheckBox.IsChecked == true;
        Settings.AlertOnSlowResponse = AlertOnSlowResponseCheckBox.IsChecked == true;
        Settings.CreateBackupBeforeRestore = CreateBackupBeforeRestoreCheckBox.IsChecked == true;
        Settings.AutomaticBackupRetentionCount = int.TryParse(AutomaticBackupRetentionTextBox.Text.Trim(), out int backupRetention)
            ? Math.Clamp(backupRetention, 1, 100)
            : 10;

        DialogResult = true;
        Close();
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
