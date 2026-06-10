using System.Windows;
using Microsoft.Win32;
using RdpManager.Adapters;
using RdpManager.Models;
using RdpManager.Services;
using RdpManager.ViewModels;
using RdpManager.Views;
using WinForms = System.Windows.Forms;

namespace RdpManager;

public partial class MainWindow : Window
{
    private readonly MainWindowViewModel _viewModel;
    private readonly AppSettingsRepository _settingsRepository = new();
    private AppSettings _appSettings;

    public MainWindow()
    {
        InitializeComponent();
        _appSettings = _settingsRepository.Load();
        _viewModel = new MainWindowViewModel(
            new RdpSessionAdapter(OpenSessionTab, _appSettings.PreferExternalMstsc),
            _appSettings);
        DataContext = _viewModel;
    }

    private void TreeView_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (e.NewValue is GroupNode group)
        {
            _viewModel.SelectedGroup = group;
        }
    }

    private void AddServerButton_Click(object sender, RoutedEventArgs e)
    {
        ServerEditorWindow dialog = new()
        {
            Owner = this
        };

        if (dialog.ShowDialog() == true && dialog.Server is not null)
        {
            _viewModel.AddServer(dialog.Server);
        }
    }

    private void EditServerButton_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel.SelectedServer is null)
        {
            return;
        }

        ServerEditorWindow dialog = new(_viewModel.SelectedServer)
        {
            Owner = this
        };

        if (dialog.ShowDialog() == true && dialog.Server is not null)
        {
            _viewModel.UpdateServer(dialog.Server);
        }
    }

    private void DeleteServerButton_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel.SelectedServer is null)
        {
            return;
        }

        MessageBoxResult result = System.Windows.MessageBox.Show(
            this,
            $"确定要删除 {_viewModel.SelectedServer.Name} 吗？",
            "删除服务器",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (result == MessageBoxResult.Yes)
        {
            _viewModel.DeleteSelectedServer();
        }
    }

    private void ImportServersButton_Click(object sender, RoutedEventArgs e)
    {
        Microsoft.Win32.OpenFileDialog dialog = new()
        {
            Title = "导入服务器",
            Filter = "支持的文件|*.csv;*.rdp;*.xml|CSV 文件|*.csv|RDP 文件|*.rdp|mRemoteNG XML|*.xml",
            Multiselect = true
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        ServerImportService importService = new();
        List<ServerRecord> importedServers = [];

        try
        {
            foreach (string fileName in dialog.FileNames)
            {
                importedServers.AddRange(importService.Import(fileName));
            }
        }
        catch (Exception ex)
        {
            ErrorDialogService.Show(this, "Import failed", "The selected file could not be imported.", ex);
            return;
        }

        ShowImportPreview(importedServers);
    }

    private void ImportRdpFolderButton_Click(object sender, RoutedEventArgs e)
    {
        using WinForms.FolderBrowserDialog dialog = new()
        {
            Description = "Select a folder that contains .rdp files",
            UseDescriptionForTitle = true,
            ShowNewFolderButton = false
        };

        if (dialog.ShowDialog() != WinForms.DialogResult.OK)
        {
            return;
        }

        try
        {
            ServerImportService importService = new();
            ShowImportPreview(importService.ImportRdpFolder(dialog.SelectedPath));
        }
        catch (Exception ex)
        {
            ErrorDialogService.Show(this, "Folder import failed", "The selected folder could not be imported.", ex);
        }
    }

    private void ShowImportPreview(IEnumerable<ServerRecord> importedServers)
    {
        System.Collections.ObjectModel.ObservableCollection<ServerImportPreviewItem> previewItems = _viewModel.BuildImportPreview(importedServers);
        ImportPreviewWindow previewWindow = new(previewItems)
        {
            Owner = this
        };

        if (previewWindow.ShowDialog() == true && previewWindow.HasAccepted)
        {
            _viewModel.ApplyImportPreview(previewItems);
        }
    }

    private void ExportCsvButton_Click(object sender, RoutedEventArgs e)
    {
        Microsoft.Win32.SaveFileDialog dialog = new()
        {
            Title = "导出当前筛选服务器",
            Filter = "CSV 文件|*.csv",
            FileName = $"servers-{DateTime.Now:yyyyMMdd-HHmmss}.csv"
        };

        if (dialog.ShowDialog(this) == true)
        {
            try
            {
                _viewModel.ExportVisibleServersCsv(dialog.FileName);
            }
            catch (Exception ex)
            {
                ErrorDialogService.Show(this, "CSV export failed", "The visible server list could not be exported.", ex);
            }
        }
    }

    private void BatchSettingsButton_Click(object sender, RoutedEventArgs e)
    {
        BatchSettingsWindow dialog = new()
        {
            Owner = this
        };

        if (dialog.ShowDialog() == true)
        {
            _viewModel.ApplyBatchSettings(
                dialog.DpiPreference,
                dialog.ProxyMode,
                dialog.ProxyHost,
                dialog.ProxyPort,
                dialog.Username,
                dialog.Domain,
                dialog.GroupPath,
                dialog.Tags);
        }
    }

    private void ExportBackupButton_Click(object sender, RoutedEventArgs e)
    {
        Microsoft.Win32.SaveFileDialog dialog = new()
        {
            Title = "导出备份",
            Filter = "RDP Command Center 备份|*.rdpcc-backup.json|JSON 文件|*.json",
            FileName = $"rdp-command-center-{DateTime.Now:yyyyMMdd-HHmmss}.rdpcc-backup.json"
        };

        if (dialog.ShowDialog(this) == true)
        {
            try
            {
                _viewModel.ExportBackup(dialog.FileName);
            }
            catch (Exception ex)
            {
                ErrorDialogService.Show(this, "Backup failed", "The backup package could not be written.", ex);
            }
        }
    }

    private void RestoreBackupButton_Click(object sender, RoutedEventArgs e)
    {
        Microsoft.Win32.OpenFileDialog dialog = new()
        {
            Title = "恢复备份",
            Filter = "RDP Command Center 备份|*.rdpcc-backup.json;*.json|JSON 文件|*.json"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        BackupPreview preview;
        try
        {
            preview = _viewModel.PreviewBackup(dialog.FileName);
        }
        catch (Exception ex)
        {
            ErrorDialogService.Show(this, "Backup preview failed", "The backup package could not be read.", ex);
            return;
        }

        BackupPreviewWindow previewWindow = new(preview)
        {
            Owner = this
        };

        if (previewWindow.ShowDialog() == true)
        {
            try
            {
                _viewModel.RestoreBackup(preview);
            }
            catch (Exception ex)
            {
                ErrorDialogService.Show(this, "Restore failed", "The backup package could not be restored.", ex);
            }
        }
    }

    private void SettingsButton_Click(object sender, RoutedEventArgs e)
    {
        SettingsWindow dialog = new(_appSettings)
        {
            Owner = this
        };

        if (dialog.ShowDialog() == true)
        {
            try
            {
                _appSettings = dialog.Settings;
                _settingsRepository.Save(_appSettings);
                _viewModel.UpdateSettings(_appSettings);
            }
            catch (Exception ex)
            {
                ErrorDialogService.Show(this, "Settings failed", "Settings could not be saved.", ex);
            }
        }
    }

    private void AlertCenterButton_Click(object sender, RoutedEventArgs e)
    {
        AlertCenterWindow dialog = new(_viewModel.Alerts)
        {
            Owner = this
        };

        dialog.ShowDialog();

        if (dialog.HasChanges)
        {
            _viewModel.SaveAlerts();
        }
    }

    private void ConnectionHistoryButton_Click(object sender, RoutedEventArgs e)
    {
        ConnectionHistoryWindow dialog = new(_viewModel.ConnectionLogs)
        {
            Owner = this
        };

        dialog.ShowDialog();
    }

    private void AuditLogButton_Click(object sender, RoutedEventArgs e)
    {
        AuditLogWindow dialog = new(_viewModel.AuditLogs)
        {
            Owner = this
        };

        dialog.ShowDialog();
    }

    private void GroupManagementButton_Click(object sender, RoutedEventArgs e)
    {
        GroupManagementWindow dialog = new(_viewModel.Servers)
        {
            Owner = this
        };

        dialog.ShowDialog();
        if (dialog.HasChanges)
        {
            _viewModel.SaveServerLayoutChanges(dialog.ChangeSummary);
        }
    }

    private void OpenSessionTab(RdpConnectionSettings settings)
    {
        string header = string.IsNullOrWhiteSpace(settings.SessionTitle)
            ? settings.TargetHost
            : settings.SessionTitle;

        RdpSessionView sessionView = new(settings);
        System.Windows.Controls.TabItem tab = new()
        {
            Content = sessionView
        };
        tab.Header = CreateSessionHeader(header, tab);
        sessionView.FallbackLaunched += (_, _) =>
        {
            SessionTabs.Items.Remove(tab);
        };

        SessionTabs.Items.Add(tab);
        SessionTabs.SelectedItem = tab;
    }

    private object CreateSessionHeader(string title, System.Windows.Controls.TabItem tab)
    {
        System.Windows.Controls.DockPanel panel = new()
        {
            LastChildFill = false,
            Margin = new Thickness(0)
        };

        System.Windows.Controls.TextBlock text = new()
        {
            Text = title,
            Margin = new Thickness(0, 0, 8, 0),
            VerticalAlignment = VerticalAlignment.Center
        };

        System.Windows.Controls.Button closeButton = new()
        {
            Content = "x",
            Width = 20,
            Height = 20,
            Padding = new Thickness(0),
            ToolTip = "关闭会话"
        };
        closeButton.Click += (_, _) => SessionTabs.Items.Remove(tab);

        panel.Children.Add(text);
        panel.Children.Add(closeButton);
        return panel;
    }
}
