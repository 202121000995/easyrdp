using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;
using RdpManager.Adapters;
using RdpManager.Models;
using RdpManager.Services;

namespace RdpManager.ViewModels;

public sealed class MainWindowViewModel : INotifyPropertyChanged
{
    private readonly ConnectionProfileBuilder _connectionProfileBuilder;
    private readonly IRdpSessionAdapter _rdpSessionAdapter;
    private readonly ServerRepository _serverRepository;
    private readonly ConnectionLogRepository _connectionLogRepository;
    private readonly AlertRepository _alertRepository;
    private readonly AuditLogRepository _auditLogRepository;
    private readonly MonitorProbeService _monitorProbeService;
    private readonly DpiRecommendationService _dpiRecommendationService;
    private readonly SearchFilterService _searchFilterService;
    private readonly CertificatePolicyService _certificatePolicyService;
    private readonly RdpCertificateProbeService _certificateProbeService;
    private readonly BackupService _backupService;
    private readonly ServerExportService _serverExportService;
    private readonly DispatcherTimer _backgroundMonitorTimer = new();
    private AppSettings _appSettings;
    private bool _backgroundMonitorRunning;
    private CancellationTokenSource? _monitorCancellation;
    private string _searchText = string.Empty;
    private string _connectionStatusText = "Ready";
    private GroupNode? _selectedGroup;
    private ServerRecord? _selectedServer;
    private RdpConnectionSettings? _activeSettings;

    public MainWindowViewModel(IRdpSessionAdapter? rdpSessionAdapter = null, AppSettings? appSettings = null)
    {
        _appSettings = appSettings ?? new AppSettings();
        DpiRecommendationService dpiService = new();
        _dpiRecommendationService = dpiService;
        ProxyRouteService proxyRouteService = new();
        _connectionProfileBuilder = new ConnectionProfileBuilder(dpiService, proxyRouteService);
        _rdpSessionAdapter = rdpSessionAdapter ?? new RdpSessionAdapter();
        _serverRepository = new ServerRepository();
        _connectionLogRepository = new ConnectionLogRepository();
        _alertRepository = new AlertRepository();
        _auditLogRepository = new AuditLogRepository();
        _monitorProbeService = new MonitorProbeService();
        _searchFilterService = new SearchFilterService();
        _certificatePolicyService = new CertificatePolicyService();
        _certificateProbeService = new RdpCertificateProbeService();
        _backupService = new BackupService();
        _serverExportService = new ServerExportService();

        Groups = BuildGroups();
        IReadOnlyList<ServerRecord> storedServers = _serverRepository.Load();
        Servers = storedServers.Count > 0
            ? new ObservableCollection<ServerRecord>(storedServers)
            : BuildServers(dpiService);
        ServersView = CollectionViewSource.GetDefaultView(Servers);
        ServersView.Filter = FilterServer;
        ConnectionLogs = new ObservableCollection<ConnectionLogEntry>(_connectionLogRepository.Load());
        Alerts = new ObservableCollection<AlertRecord>(_alertRepository.Load());
        AuditLogs = new ObservableCollection<AuditLogEntry>(_auditLogRepository.Load());

        SelectedGroup = Groups.FirstOrDefault();
        SelectedServer = Servers.FirstOrDefault();

        ConnectCommand = new RelayCommand(_ => ConnectSelectedServer(), _ => SelectedServer is not null);
        RefreshStatusCommand = new RelayCommand(_ => _ = RefreshSelectedStatusAsync(), _ => SelectedServer is not null);
        BatchProbeCommand = new RelayCommand(_ => _ = RefreshVisibleServersAsync(), _ => Servers.Count > 0);
        CancelMonitorCommand = new RelayCommand(_ => CancelMonitoring(), _ => _backgroundMonitorRunning);
        _backgroundMonitorTimer.Tick += BackgroundMonitorTimer_Tick;
        ConfigureBackgroundMonitoring();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<GroupNode> Groups { get; }
    public ObservableCollection<ServerRecord> Servers { get; }
    public ObservableCollection<ConnectionLogEntry> ConnectionLogs { get; }
    public ObservableCollection<AlertRecord> Alerts { get; }
    public ObservableCollection<AuditLogEntry> AuditLogs { get; }
    public ICollectionView ServersView { get; }

    public ICommand ConnectCommand { get; }
    public ICommand RefreshStatusCommand { get; }
    public ICommand BatchProbeCommand { get; }
    public ICommand CancelMonitorCommand { get; }

    public int TotalServers => Servers.Count;
    public int OnlineServers => Servers.Count(server => server.Monitor.Status == MonitorStatus.Online);
    public int OfflineServers => Servers.Count(server => server.Monitor.Status is MonitorStatus.PingUnreachable or MonitorStatus.RdpPortClosed or MonitorStatus.ProxyUnavailable);
    public int WarningServers => Servers.Count(server => server.Monitor.Status is MonitorStatus.SlowResponse or MonitorStatus.CertificateChanged or MonitorStatus.Warning);
    public int OpenAlertCount => Alerts.Count(alert => alert.IsOpen);
    public int RecentConnections => Servers.Count(server => server.LastConnectedAt >= DateTimeOffset.Now.AddDays(-7));
    public int FavoriteServers => Servers.Count(server => server.Tags.Contains("production") || server.Tags.Contains("admin"));
    public string OnlineRateText => TotalServers == 0 ? "0%" : $"{OnlineServers * 100 / TotalServers}%";
    public IEnumerable<ServerRecord> RecentServers => Servers.OrderByDescending(server => server.LastConnectedAt).Take(5);
    public IEnumerable<ConnectionLogEntry> RecentConnectionLogs => ConnectionLogs.Take(5);
    public IEnumerable<ConnectionLogEntry> SelectedServerConnectionLogs => SelectedServer is null
        ? []
        : ConnectionLogs
            .Where(log => log.ServerId == SelectedServer.Id || string.Equals(log.HostPort, SelectedServer.HostPort, StringComparison.OrdinalIgnoreCase))
            .Take(8);
    public IEnumerable<AlertRecord> RecentAlerts => Alerts.Where(alert => alert.IsOpen).Take(5);
    public IEnumerable<AuditLogEntry> RecentAuditLogs => AuditLogs.Take(6);

    public string ConnectionStatusText
    {
        get => _connectionStatusText;
        private set => SetField(ref _connectionStatusText, value);
    }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetField(ref _searchText, value))
            {
                ServersView.Refresh();
            }
        }
    }

    public GroupNode? SelectedGroup
    {
        get => _selectedGroup;
        set
        {
            if (SetField(ref _selectedGroup, value))
            {
                ServersView.Refresh();
            }
        }
    }

    public ServerRecord? SelectedServer
    {
        get => _selectedServer;
        set
        {
            if (SetField(ref _selectedServer, value))
            {
                ActiveSettings = null;
                (ConnectCommand as RelayCommand)?.RaiseCanExecuteChanged();
                (RefreshStatusCommand as RelayCommand)?.RaiseCanExecuteChanged();
            }
        }
    }

    public RdpConnectionSettings? ActiveSettings
    {
        get => _activeSettings;
        private set => SetField(ref _activeSettings, value);
    }

    public string DetailTitle => SelectedServer is null ? "No server selected" : SelectedServer.Name;

    public string CheckSummary => ActiveSettings is null
        ? "Run pre-check to preview DPI, routing, and certificate policy."
        : $"{ActiveSettings.RouteSummary} | {ActiveSettings.CertificatePolicy}";

    public void AddServer(ServerRecord server)
    {
        Servers.Add(server);
        SelectedServer = server;
        ServersView.Refresh();
        _serverRepository.Save(Servers);
        ConnectionStatusText = $"Saved {server.Name}";
        AddAuditLog("AddServer", "Server", server.Name, server.HostPort, "Server was created.");
        NotifyDashboardChanged();
    }

    public void AddServers(IEnumerable<ServerRecord> servers)
    {
        ApplyImportPreview(BuildImportPreview(servers));
    }

    public ObservableCollection<ServerImportPreviewItem> BuildImportPreview(IEnumerable<ServerRecord> servers)
    {
        ObservableCollection<ServerImportPreviewItem> previewItems = [];

        foreach (ServerRecord imported in servers)
        {
            ServerRecord? existing = FindServerByEndpoint(imported.Host, imported.Port);
            string changeSummary = existing is null
                ? "New endpoint"
                : BuildImportChangeSummary(existing, imported);

            previewItems.Add(new ServerImportPreviewItem
            {
                Action = existing is null ? "Add" : string.IsNullOrWhiteSpace(changeSummary) ? "Skip" : "Update",
                IsSelected = existing is null || !string.IsNullOrWhiteSpace(changeSummary),
                ExistingServerId = existing?.Id ?? string.Empty,
                ExistingName = existing?.Name ?? string.Empty,
                ChangeSummary = string.IsNullOrWhiteSpace(changeSummary) ? "No field changes" : changeSummary,
                ImportedServer = imported
            });
        }

        return previewItems;
    }

    public void ApplyImportPreview(IEnumerable<ServerImportPreviewItem> previewItems)
    {
        List<ServerImportPreviewItem> selectedItems = previewItems
            .Where(item => item.IsSelected && item.Action != "Skip")
            .ToList();

        if (selectedItems.Count == 0)
        {
            ConnectionStatusText = "No servers were imported";
            AddAuditLog("ImportServers", "Server", "Batch import", string.Empty, "No selected records to import.", "Skipped");
            return;
        }

        int added = 0;
        int updated = 0;
        ServerRecord? firstImportedTarget = null;

        foreach (ServerImportPreviewItem item in selectedItems)
        {
            ServerRecord server = item.ImportedServer;
            ServerRecord? existing = string.IsNullOrWhiteSpace(item.ExistingServerId)
                ? FindServerByEndpoint(server.Host, server.Port)
                : Servers.FirstOrDefault(candidate => candidate.Id == item.ExistingServerId) ?? FindServerByEndpoint(server.Host, server.Port);

            if (existing is null)
            {
                Servers.Add(server);
                firstImportedTarget ??= server;
                added++;
            }
            else
            {
                MergeImportedServer(existing, server, item);
                firstImportedTarget ??= existing;
                updated++;
            }
        }

        SelectedServer = firstImportedTarget;
        ServersView.Refresh();
        _serverRepository.Save(Servers);
        ConnectionStatusText = $"Import complete. Added {added}, updated {updated}";
        AddAuditLog("ImportServers", "Server", "Batch import", string.Empty, $"Added {added}, updated {updated}, skipped {previewItems.Count() - selectedItems.Count}.");
        NotifyDashboardChanged();
    }

    public void UpdateServer(ServerRecord updatedServer)
    {
        int index = Servers
            .Select((server, serverIndex) => new { server, serverIndex })
            .FirstOrDefault(item => item.server.Id == updatedServer.Id)
            ?.serverIndex ?? -1;

        if (index < 0)
        {
            return;
        }

        Servers[index] = updatedServer;
        SelectedServer = updatedServer;
        ActiveSettings = null;
        ServersView.Refresh();
        _serverRepository.Save(Servers);
        ConnectionStatusText = $"Updated {updatedServer.Name}";
        AddAuditLog("UpdateServer", "Server", updatedServer.Name, updatedServer.HostPort, "Server details were updated.");
        NotifyDashboardChanged();
    }

    public void DeleteSelectedServer()
    {
        if (SelectedServer is null)
        {
            return;
        }

        string deletedName = SelectedServer.Name;
        Servers.Remove(SelectedServer);
        SelectedServer = Servers.FirstOrDefault();
        ActiveSettings = null;
        ServersView.Refresh();
        _serverRepository.Save(Servers);
        ConnectionStatusText = $"Deleted {deletedName}";
        AddAuditLog("DeleteServer", "Server", deletedName, string.Empty, "Server was deleted.");
        NotifyDashboardChanged();
    }

    public void ApplyBatchSettings(
        DpiPreference dpiPreference,
        ProxyMode proxyMode,
        string proxyHost,
        int proxyPort,
        string username = "",
        string domain = "",
        string groupPath = "",
        string tags = "")
    {
        List<ServerRecord> visibleServers = ServersView.Cast<ServerRecord>().ToList();
        if (visibleServers.Count == 0)
        {
            ConnectionStatusText = "No visible servers to update";
            return;
        }

        foreach (ServerRecord server in visibleServers)
        {
            server.DpiProfile = _dpiRecommendationService.Recommend(server.OsFamily, 2560, 1440, 150, dpiPreference);
            server.ProxyProfile = new ProxyProfile
            {
                Name = proxyMode == ProxyMode.Direct ? "Direct" : proxyMode.ToString(),
                Mode = proxyMode,
                Host = proxyMode == ProxyMode.Direct ? string.Empty : proxyHost,
                Port = proxyMode == ProxyMode.Direct ? 0 : proxyPort,
                DnsMode = proxyMode == ProxyMode.Socks5 ? "Proxy" : "Local"
            };

            if (!string.IsNullOrWhiteSpace(username))
            {
                server.Credential.Username = username.Trim();
            }

            if (!string.IsNullOrWhiteSpace(domain))
            {
                server.Credential.Domain = domain.Trim();
            }

            if (!string.IsNullOrWhiteSpace(groupPath))
            {
                server.GroupPath = groupPath.Trim();
            }

            if (!string.IsNullOrWhiteSpace(tags))
            {
                server.Tags = new ObservableCollection<string>(
                    tags.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                        .Distinct(StringComparer.OrdinalIgnoreCase));
            }
        }

        ActiveSettings = null;
        ServersView.Refresh();
        _serverRepository.Save(Servers);
        ConnectionStatusText = $"Updated {visibleServers.Count} visible server(s)";
        AddAuditLog("BatchSettings", "Server", "Visible servers", string.Empty, $"Updated {visibleServers.Count} visible server(s).");
        NotifyDashboardChanged();
        OnPropertyChanged(nameof(SelectedServer));
    }

    public void ExportBackup(string filePath)
    {
        _backupService.Export(filePath, Servers, ConnectionLogs, Alerts, AuditLogs);
        ConnectionStatusText = $"Backup exported: {filePath}";
        AddAuditLog("ExportBackup", "Backup", Path.GetFileName(filePath), filePath, $"Exported {Servers.Count} servers, {ConnectionLogs.Count} connection logs, {Alerts.Count} alerts, {AuditLogs.Count} audit logs.");
    }

    public void ExportVisibleServersCsv(string filePath)
    {
        List<ServerRecord> visibleServers = ServersView.Cast<ServerRecord>().ToList();
        _serverExportService.ExportCsv(filePath, visibleServers);
        ConnectionStatusText = $"Exported {visibleServers.Count} visible server(s): {filePath}";
        AddAuditLog("ExportCsv", "Server", Path.GetFileName(filePath), filePath, $"Exported {visibleServers.Count} visible server(s).");
    }

    public BackupPreview PreviewBackup(string filePath)
    {
        return _backupService.Preview(filePath);
    }

    public void RestoreBackup(BackupPreview preview)
    {
        if (!preview.IsValid)
        {
            ConnectionStatusText = preview.ErrorMessage;
            return;
        }

        if (_appSettings.CreateBackupBeforeRestore)
        {
            string autoBackupPath = _backupService.ExportAutomatic(
                Servers,
                ConnectionLogs,
                Alerts,
                AuditLogs,
                _appSettings.AutomaticBackupRetentionCount);
            AddAuditLog("AutoBackup", "Backup", Path.GetFileName(autoBackupPath), autoBackupPath, "Created before restore.");
        }

        BackupPackage package = preview.Package;

        Servers.Clear();
        foreach (ServerRecord server in package.Servers)
        {
            Servers.Add(server);
        }

        ConnectionLogs.Clear();
        foreach (ConnectionLogEntry log in package.ConnectionLogs.OrderByDescending(log => log.Timestamp))
        {
            ConnectionLogs.Add(log);
        }

        Alerts.Clear();
        foreach (AlertRecord alert in package.Alerts.OrderByDescending(alert => alert.CreatedAt))
        {
            Alerts.Add(alert);
        }

        AuditLogs.Clear();
        foreach (AuditLogEntry auditLog in package.AuditLogs.OrderByDescending(log => log.Timestamp))
        {
            AuditLogs.Add(auditLog);
        }

        SelectedServer = Servers.FirstOrDefault();
        ActiveSettings = null;
        ServersView.Refresh();
        _serverRepository.Save(Servers);
        _connectionLogRepository.Save(ConnectionLogs);
        _alertRepository.Save(Alerts);
        _auditLogRepository.Save(AuditLogs);
        ConnectionStatusText = $"Backup restored: {preview.FilePath}";
        AddAuditLog("RestoreBackup", "Backup", Path.GetFileName(preview.FilePath), preview.FilePath, $"Restored {Servers.Count} servers, {ConnectionLogs.Count} connection logs, {Alerts.Count} alerts, {AuditLogs.Count} audit logs.");
        NotifyDashboardChanged();
    }

    public void SaveAlerts()
    {
        _alertRepository.Save(Alerts);
        NotifyDashboardChanged();
        ConnectionStatusText = "Alerts saved";
    }

    public void SaveServerLayoutChanges(string details)
    {
        ServersView.Refresh();
        _serverRepository.Save(Servers);
        ConnectionStatusText = details;
        AddAuditLog("GroupManagement", "Server", "Groups", string.Empty, details);
        NotifyDashboardChanged();
        OnPropertyChanged(nameof(SelectedServer));
    }

    public void UpdateSettings(AppSettings settings)
    {
        _appSettings = settings;
        ConfigureBackgroundMonitoring();
        (CancelMonitorCommand as RelayCommand)?.RaiseCanExecuteChanged();
        ConnectionStatusText = "Settings saved";
        AddAuditLog("UpdateSettings", "Settings", "Application settings", string.Empty, "Settings were saved.");
    }

    private bool FilterServer(object item)
    {
        if (item is not ServerRecord server)
        {
            return false;
        }

        bool groupMatches = SelectedGroup is null
            || SelectedGroup.Path == "All"
            || server.GroupPath.StartsWith(SelectedGroup.Path, StringComparison.OrdinalIgnoreCase);

        if (!groupMatches)
        {
            return false;
        }

        return _searchFilterService.Matches(server, SearchText);
    }

    private RdpConnectionSettings? BuildActiveSettings()
    {
        if (SelectedServer is null)
        {
            return null;
        }

        ActiveSettings = _connectionProfileBuilder.Build(SelectedServer);
        OnPropertyChanged(nameof(CheckSummary));
        return ActiveSettings;
    }

    private void ConnectSelectedServer()
    {
        if (SelectedServer is null)
        {
            return;
        }

        RdpConnectionSettings? settings = null;

        try
        {
            settings = BuildActiveSettings();
            if (settings is null)
            {
                return;
            }

            if (_appSettings.EnforceCertificateForTunnels && !_certificatePolicyService.CanConnect(SelectedServer, settings, out string certificateMessage))
            {
                AddConnectionLog(SelectedServer, settings, "Failed", certificateMessage);
                ConnectionStatusText = certificateMessage;
                return;
            }

            _rdpSessionAdapter.Connect(settings);
            SelectedServer.LastConnectedAt = DateTimeOffset.Now;
            _serverRepository.Save(Servers);
            AddConnectionLog(SelectedServer, settings, "Started", "mstsc.exe was launched.");
            AddAuditLog("Connect", "Server", SelectedServer.Name, SelectedServer.HostPort, settings.RouteSummary);
            ConnectionStatusText = $"Started mstsc for {SelectedServer.Name}";
            NotifyDashboardChanged();
        }
        catch (Exception ex)
        {
            if (settings is not null)
            {
                AddConnectionLog(SelectedServer, settings, "Failed", ex.Message);
            }

            AddAuditLog("Connect", "Server", SelectedServer.Name, SelectedServer.HostPort, ex.Message, "Failed");
            ConnectionStatusText = ex.Message;
        }
    }

    private async Task RefreshSelectedStatusAsync()
    {
        if (SelectedServer is null)
        {
            return;
        }

        ConnectionStatusText = $"Checking {SelectedServer.Name}...";
        SelectedServer.Monitor = await _monitorProbeService.ProbeAsync(
            SelectedServer,
            _appSettings.PrecheckTimeoutMilliseconds,
            _appSettings.SlowResponseThresholdMilliseconds);
        await RefreshCertificateThumbprintAsync(SelectedServer);
        RefreshAlertState(SelectedServer);
        BuildActiveSettings();
        ServersView.Refresh();
        _serverRepository.Save(Servers);
        ConnectionStatusText = $"{SelectedServer.Name}: {SelectedServer.Monitor.StatusLabel}";
        AddAuditLog("Precheck", "Server", SelectedServer.Name, SelectedServer.HostPort, SelectedServer.Monitor.StatusLabel);
        NotifyDashboardChanged();
        OnPropertyChanged(nameof(SelectedServer));
    }

    private async Task RefreshVisibleServersAsync()
    {
        List<ServerRecord> visibleServers = ServersView.Cast<ServerRecord>().ToList();
        if (visibleServers.Count == 0)
        {
            ConnectionStatusText = "No visible servers to check";
            return;
        }

        _monitorCancellation?.Dispose();
        _monitorCancellation = new CancellationTokenSource();
        _backgroundMonitorRunning = true;
        (CancelMonitorCommand as RelayCommand)?.RaiseCanExecuteChanged();
        try
        {
            await RefreshServersWithQueueAsync(visibleServers, "Batch monitoring", _monitorCancellation.Token);
            _serverRepository.Save(Servers);
            ConnectionStatusText = $"Checked {visibleServers.Count} visible server(s)";
            AddAuditLog("BatchProbe", "Server", "Visible servers", string.Empty, $"Checked {visibleServers.Count} visible server(s).");
            NotifyDashboardChanged();
            OnPropertyChanged(nameof(SelectedServer));
        }
        catch (OperationCanceledException)
        {
            ConnectionStatusText = "Batch monitoring cancelled";
            AddAuditLog("CancelMonitoring", "Monitor", "Batch monitoring", string.Empty, "Batch monitoring was cancelled.", "Cancelled");
        }
        finally
        {
            _backgroundMonitorRunning = false;
            (CancelMonitorCommand as RelayCommand)?.RaiseCanExecuteChanged();
        }
    }

    private async void BackgroundMonitorTimer_Tick(object? sender, EventArgs e)
    {
        await RefreshAllServersInBackgroundAsync();
    }

    private void ConfigureBackgroundMonitoring()
    {
        _backgroundMonitorTimer.Stop();

        if (!_appSettings.EnableBackgroundMonitoring)
        {
            return;
        }

        _backgroundMonitorTimer.Interval = TimeSpan.FromSeconds(Math.Max(10, _appSettings.BackgroundMonitorIntervalSeconds));
        _backgroundMonitorTimer.Start();
    }

    private async Task RefreshAllServersInBackgroundAsync()
    {
        if (_backgroundMonitorRunning || Servers.Count == 0)
        {
            return;
        }

        _monitorCancellation?.Dispose();
        _monitorCancellation = new CancellationTokenSource();
        _backgroundMonitorRunning = true;
        (CancelMonitorCommand as RelayCommand)?.RaiseCanExecuteChanged();
        try
        {
            ConnectionStatusText = "Background monitoring running...";
            await RefreshServersWithQueueAsync(Servers.ToList(), "Background monitoring", _monitorCancellation.Token);
            _serverRepository.Save(Servers);
            ConnectionStatusText = $"Background monitoring checked {Servers.Count} server(s)";
            NotifyDashboardChanged();
            OnPropertyChanged(nameof(SelectedServer));
        }
        catch (OperationCanceledException)
        {
            ConnectionStatusText = "Monitoring cancelled";
            AddAuditLog("CancelMonitoring", "Monitor", "Background monitoring", string.Empty, "Monitoring run was cancelled.", "Cancelled");
        }
        finally
        {
            _backgroundMonitorRunning = false;
            (CancelMonitorCommand as RelayCommand)?.RaiseCanExecuteChanged();
        }
    }

    private void CancelMonitoring()
    {
        _monitorCancellation?.Cancel();
        ConnectionStatusText = "Cancelling monitoring...";
    }

    private async Task RefreshServersWithQueueAsync(IReadOnlyList<ServerRecord> servers, string label, CancellationToken cancellationToken)
    {
        int concurrency = Math.Clamp(_appSettings.BackgroundMonitorConcurrency, 1, 16);
        int completed = 0;
        using SemaphoreSlim semaphore = new(concurrency);

        List<Task> tasks = servers.Select(async server =>
        {
            await semaphore.WaitAsync(cancellationToken);
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                MonitorSnapshot snapshot = await _monitorProbeService.ProbeAsync(
                    server,
                    _appSettings.PrecheckTimeoutMilliseconds,
                    _appSettings.SlowResponseThresholdMilliseconds);
                server.Monitor = snapshot;
                await RefreshCertificateThumbprintAsync(server);
                RefreshAlertState(server);

                completed++;
                ConnectionStatusText = $"{label} {completed}/{servers.Count}: {server.Name}";
                ServersView.Refresh();
                NotifyDashboardChanged();
                OnPropertyChanged(nameof(SelectedServer));
            }
            finally
            {
                semaphore.Release();
            }
        }).ToList();

        await Task.WhenAll(tasks);
    }

    private static ObservableCollection<GroupNode> BuildGroups()
    {
        return
        [
            new GroupNode
            {
                Name = "All servers",
                Path = "All",
                Children =
                {
                    new GroupNode
                    {
                        Name = "Client A",
                        Path = "Client A",
                        Children =
                        {
                            new GroupNode { Name = "Production", Path = "Client A/Production" },
                            new GroupNode { Name = "Testing", Path = "Client A/Testing" },
                            new GroupNode { Name = "Database", Path = "Client A/Database" }
                        }
                    },
                    new GroupNode
                    {
                        Name = "Internal",
                        Path = "Internal",
                        Children =
                        {
                            new GroupNode { Name = "Operations", Path = "Internal/Operations" },
                            new GroupNode { Name = "Jump hosts", Path = "Internal/Jump hosts" }
                        }
                    }
                }
            }
        ];
    }

    private static ObservableCollection<ServerRecord> BuildServers(DpiRecommendationService dpiService)
    {
        ProxyProfile direct = new()
        {
            Name = "Direct LAN",
            Mode = ProxyMode.Direct,
            TimeoutSeconds = 5
        };

        ProxyProfile socks = new()
        {
            Name = "Ops SOCKS5",
            Mode = ProxyMode.Socks5,
            Host = "127.0.0.1",
            Port = 1080,
            DnsMode = "Proxy",
            TimeoutSeconds = 10,
            FallbackPolicy = "Fallback to backup proxy"
        };

        ProxyProfile gateway = new()
        {
            Name = "Corporate RD Gateway",
            Mode = ProxyMode.RdGateway,
            Host = "rdg.corp.example",
            Port = 443,
            TimeoutSeconds = 30
        };

        return
        [
            CreateServer(
                "FIN-ERP-LEGACY",
                "Client A/Production",
                "10.20.8.12",
                ServerOsFamily.Legacy2008R2,
                "Windows Server 2008 R2",
                "Alice",
                ["production", "finance", "2008R2", "high-risk"],
                dpiService.Recommend(ServerOsFamily.Legacy2008R2, 3000, 2000, 200, DpiPreference.ReadabilityFirst),
                socks,
                new MonitorSnapshot
                {
                    Status = MonitorStatus.SlowResponse,
                    PingLatencyMs = 86,
                    RdpPortLatencyMs = 120,
                    HandshakeMs = 440,
                    LastOnlineAt = DateTimeOffset.Now.AddMinutes(-4),
                    FailureCount = 2,
                    AlertCount = 1
                },
                "Legacy finance workload; use pinned certificate thumbprint."),
            CreateServer(
                "WEB-2019-01",
                "Client A/Production",
                "10.20.16.31",
                ServerOsFamily.Modern2016Plus,
                "Windows Server 2019",
                "Ben",
                ["production", "web", "modern"],
                dpiService.Recommend(ServerOsFamily.Modern2016Plus, 3000, 2000, 200, DpiPreference.ClarityFirst),
                direct,
                new MonitorSnapshot
                {
                    Status = MonitorStatus.Online,
                    PingLatencyMs = 12,
                    RdpPortLatencyMs = 19,
                    HandshakeMs = 95,
                    CpuPercent = 34,
                    MemoryPercent = 61,
                    DiskFreePercent = 38,
                    LastOnlineAt = DateTimeOffset.Now.AddMinutes(-1)
                },
                "Primary IIS node."),
            CreateServer(
                "DB-2012R2-QA",
                "Client A/Database",
                "10.20.24.44",
                ServerOsFamily.Transitional2012,
                "Windows Server 2012 R2",
                "Chen",
                ["database", "testing"],
                dpiService.Recommend(ServerOsFamily.Transitional2012, 2560, 1440, 150, DpiPreference.Balanced),
                gateway,
                new MonitorSnapshot
                {
                    Status = MonitorStatus.RdpPortClosed,
                    PingLatencyMs = 18,
                    LastOnlineAt = DateTimeOffset.Now.AddHours(-2),
                    FailureCount = 7,
                    AlertCount = 2
                },
                "QA SQL box; check maintenance window before restart."),
            CreateServer(
                "JUMP-OPS-01",
                "Internal/Jump hosts",
                "172.16.4.10",
                ServerOsFamily.Modern2016Plus,
                "Windows Server 2022",
                "Ops",
                ["jump-host", "admin"],
                dpiService.Recommend(ServerOsFamily.Modern2016Plus, 3840, 2160, 200, DpiPreference.ClarityFirst),
                direct,
                new MonitorSnapshot
                {
                    Status = MonitorStatus.CertificateChanged,
                    PingLatencyMs = 8,
                    RdpPortLatencyMs = 11,
                    HandshakeMs = 80,
                    LastOnlineAt = DateTimeOffset.Now.AddMinutes(-1),
                    AlertCount = 1
                },
                "Certificate thumbprint changed; require operator confirmation.")
        ];
    }

    private static ServerRecord CreateServer(
        string name,
        string groupPath,
        string host,
        ServerOsFamily osFamily,
        string osHint,
        string owner,
        IEnumerable<string> tags,
        DpiProfile dpiProfile,
        ProxyProfile proxyProfile,
        MonitorSnapshot monitor,
        string description)
    {
        ServerRecord server = new()
        {
            Name = name,
            GroupPath = groupPath,
            Host = host,
            OsFamily = osFamily,
            OsHint = osHint,
            Owner = owner,
            Description = description,
            DpiProfile = dpiProfile,
            ProxyProfile = proxyProfile,
            Monitor = monitor,
            LastConnectedAt = DateTimeOffset.Now.AddDays(-1).AddHours(-2)
        };

        foreach (string tag in tags)
        {
            server.Tags.Add(tag);
        }

        return server;
    }

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);

        if (propertyName is nameof(SelectedServer))
        {
            OnPropertyChanged(nameof(DetailTitle));
            OnPropertyChanged(nameof(CheckSummary));
            OnPropertyChanged(nameof(SelectedServerConnectionLogs));
        }

        if (propertyName is nameof(ActiveSettings))
        {
            OnPropertyChanged(nameof(CheckSummary));
        }

        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    private void NotifyDashboardChanged()
    {
        OnPropertyChanged(nameof(TotalServers));
        OnPropertyChanged(nameof(OnlineServers));
        OnPropertyChanged(nameof(OfflineServers));
        OnPropertyChanged(nameof(WarningServers));
        OnPropertyChanged(nameof(RecentConnections));
        OnPropertyChanged(nameof(FavoriteServers));
        OnPropertyChanged(nameof(OpenAlertCount));
        OnPropertyChanged(nameof(OnlineRateText));
        OnPropertyChanged(nameof(RecentServers));
        OnPropertyChanged(nameof(RecentConnectionLogs));
        OnPropertyChanged(nameof(SelectedServerConnectionLogs));
        OnPropertyChanged(nameof(RecentAlerts));
        OnPropertyChanged(nameof(RecentAuditLogs));
    }

    private void AddConnectionLog(ServerRecord server, RdpConnectionSettings settings, string result, string message)
    {
        ConnectionLogs.Insert(0, new ConnectionLogEntry
        {
            ServerId = server.Id,
            ServerName = server.Name,
            HostPort = server.HostPort,
            ProxyMode = server.ProxyProfile.ModeLabel,
            DpiMode = server.DpiProfile.ModeLabel,
            RouteSummary = settings.RouteSummary,
            Result = result,
            Message = message
        });

        while (ConnectionLogs.Count > 1000)
        {
            ConnectionLogs.RemoveAt(ConnectionLogs.Count - 1);
        }

        _connectionLogRepository.Save(ConnectionLogs);
        OnPropertyChanged(nameof(RecentConnectionLogs));
        OnPropertyChanged(nameof(SelectedServerConnectionLogs));
    }

    private void AddAuditLog(string action, string targetType, string targetName, string targetKey, string details, string result = "Success")
    {
        AuditLogEntry entry = new()
        {
            Action = action,
            TargetType = targetType,
            TargetName = targetName,
            TargetKey = targetKey,
            Result = result,
            Details = details
        };

        AuditLogs.Insert(0, entry);
        while (AuditLogs.Count > 3000)
        {
            AuditLogs.RemoveAt(AuditLogs.Count - 1);
        }

        _auditLogRepository.Save(AuditLogs);
        AppLogService.Info($"AUDIT {entry.Action} {entry.TargetType} {entry.TargetName} {entry.Result}: {entry.Details}");
        OnPropertyChanged(nameof(RecentAuditLogs));
    }

    private ServerRecord? FindServerByEndpoint(string host, int port)
    {
        return Servers.FirstOrDefault(server =>
            string.Equals(server.Host, host, StringComparison.OrdinalIgnoreCase) && server.Port == port);
    }

    private static string BuildImportChangeSummary(ServerRecord existing, ServerRecord imported)
    {
        List<string> changes = [];
        AddChange(changes, "name", existing.Name, imported.Name);
        AddChange(changes, "group", existing.GroupPath, imported.GroupPath);
        AddChange(changes, "os", existing.OsHint, imported.OsHint);
        AddChange(changes, "owner", existing.Owner, imported.Owner);
        AddChange(changes, "description", existing.Description, imported.Description);
        AddChange(changes, "certificate", existing.PinnedCertificateThumbprint, imported.PinnedCertificateThumbprint);
        AddChange(changes, "username", existing.Credential.Username, imported.Credential.Username);
        AddChange(changes, "domain", existing.Credential.Domain, imported.Credential.Domain);

        if (!TagsEqual(existing.Tags, imported.Tags) && imported.Tags.Count > 0)
        {
            changes.Add("tags");
        }

        if (existing.DpiProfile.ModeLabel != imported.DpiProfile.ModeLabel)
        {
            changes.Add("dpi");
        }

        if (existing.ProxyProfile.Mode != imported.ProxyProfile.Mode
            || !string.Equals(existing.ProxyProfile.Host, imported.ProxyProfile.Host, StringComparison.OrdinalIgnoreCase)
            || existing.ProxyProfile.Port != imported.ProxyProfile.Port)
        {
            changes.Add("proxy");
        }

        if (!string.IsNullOrWhiteSpace(imported.Credential.EncryptedPassword))
        {
            changes.Add("encrypted password");
        }

        return string.Join(", ", changes);
    }

    private static void AddChange(List<string> changes, string label, string existingValue, string importedValue)
    {
        if (!string.IsNullOrWhiteSpace(importedValue)
            && !string.Equals(existingValue, importedValue, StringComparison.OrdinalIgnoreCase))
        {
            changes.Add(label);
        }
    }

    private static bool TagsEqual(IEnumerable<string> left, IEnumerable<string> right)
    {
        return left.Order(StringComparer.OrdinalIgnoreCase)
            .SequenceEqual(right.Order(StringComparer.OrdinalIgnoreCase), StringComparer.OrdinalIgnoreCase);
    }

    private void RefreshAlertState(ServerRecord server)
    {
        if (server.Monitor.Status == MonitorStatus.Online)
        {
            foreach (AlertRecord alert in Alerts.Where(alert => alert.ServerId == server.Id && alert.IsOpen))
            {
                alert.ResolvedAt = DateTimeOffset.Now;
            }

            _alertRepository.Save(Alerts);
            NotifyDashboardChanged();
            return;
        }

        string type = server.Monitor.Status.ToString();
        if (!ShouldCreateAlert(server))
        {
            return;
        }

        AlertRecord? existing = Alerts.FirstOrDefault(alert => alert.ServerId == server.Id && alert.Type == type && alert.IsOpen);
        if (existing is not null)
        {
            return;
        }

        Alerts.Insert(0, new AlertRecord
        {
            ServerId = server.Id,
            ServerName = server.Name,
            Type = type,
            Level = GetAlertLevel(server.Monitor.Status),
            Message = BuildAlertMessage(server)
        });

        _alertRepository.Save(Alerts);
        NotifyDashboardChanged();
    }

    private bool ShouldCreateAlert(ServerRecord server)
    {
        return server.Monitor.Status switch
        {
            MonitorStatus.PingUnreachable => _appSettings.AlertOnPingUnreachable
                && server.Monitor.FailureCount >= _appSettings.AlertAfterFailureCount,
            MonitorStatus.RdpPortClosed => _appSettings.AlertOnRdpPortClosed
                && server.Monitor.FailureCount >= _appSettings.AlertAfterFailureCount,
            MonitorStatus.CertificateChanged => _appSettings.AlertOnCertificateChanged,
            MonitorStatus.SlowResponse => _appSettings.AlertOnSlowResponse,
            MonitorStatus.ProxyUnavailable => server.Monitor.FailureCount >= _appSettings.AlertAfterFailureCount,
            _ => true
        };
    }

    private static AlertLevel GetAlertLevel(MonitorStatus status)
    {
        return status switch
        {
            MonitorStatus.CertificateChanged => AlertLevel.Critical,
            MonitorStatus.PingUnreachable => AlertLevel.Critical,
            MonitorStatus.RdpPortClosed => AlertLevel.Critical,
            MonitorStatus.ProxyUnavailable => AlertLevel.Critical,
            MonitorStatus.AuthenticationFailed => AlertLevel.Warning,
            MonitorStatus.RdpHandshakeFailed => AlertLevel.Warning,
            MonitorStatus.SlowResponse => AlertLevel.Warning,
            _ => AlertLevel.Info
        };
    }

    private static string BuildAlertMessage(ServerRecord server)
    {
        return server.Monitor.Status switch
        {
            MonitorStatus.PingUnreachable => $"{server.Name} ping 不可达。",
            MonitorStatus.RdpPortClosed => $"{server.Name} 的 RDP 端口不可达。",
            MonitorStatus.CertificateChanged => $"{server.Name} 的 RDP 证书指纹发生变化。",
            MonitorStatus.ProxyUnavailable => $"{server.Name} 的代理链路不可用。",
            MonitorStatus.SlowResponse => $"{server.Name} 响应较慢。",
            _ => $"{server.Name}: {server.Monitor.StatusLabel}"
        };
    }

    private async Task RefreshCertificateThumbprintAsync(ServerRecord server)
    {
        if (server.Monitor.Status is MonitorStatus.PingUnreachable or MonitorStatus.RdpPortClosed)
        {
            return;
        }

        CertificateProbeResult certificate = await _certificateProbeService.ProbeAsync(server, _appSettings.PrecheckTimeoutMilliseconds);
        if (!certificate.Success || string.IsNullOrWhiteSpace(certificate.Thumbprint))
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(server.PinnedCertificateThumbprint))
        {
            server.PinnedCertificateThumbprint = certificate.Thumbprint;
            return;
        }

        if (!string.Equals(server.PinnedCertificateThumbprint, certificate.Thumbprint, StringComparison.OrdinalIgnoreCase))
        {
            server.Monitor = new MonitorSnapshot
            {
                Status = MonitorStatus.CertificateChanged,
                PingLatencyMs = server.Monitor.PingLatencyMs,
                RdpPortLatencyMs = server.Monitor.RdpPortLatencyMs,
                HandshakeMs = server.Monitor.HandshakeMs,
                LastOnlineAt = server.Monitor.LastOnlineAt,
                FailureCount = server.Monitor.FailureCount,
                AlertCount = server.Monitor.AlertCount + 1
            };
        }
    }

    private static void MergeImportedServer(ServerRecord existing, ServerRecord imported, ServerImportPreviewItem? importOptions = null)
    {
        bool overwriteProfile = importOptions?.OverwriteProfileFields ?? true;
        bool overwriteCredentials = importOptions?.OverwriteCredentialFields ?? true;
        bool overwriteRouting = importOptions?.OverwriteRoutingFields ?? true;
        bool overwriteDpi = importOptions?.OverwriteDpiFields ?? true;
        bool overwriteCertificate = importOptions?.OverwriteCertificateFields ?? true;

        if (overwriteProfile)
        {
            existing.Name = string.IsNullOrWhiteSpace(imported.Name) ? existing.Name : imported.Name;
            existing.GroupPath = string.IsNullOrWhiteSpace(imported.GroupPath) ? existing.GroupPath : imported.GroupPath;
            existing.OsFamily = imported.OsFamily;
            existing.OsHint = string.IsNullOrWhiteSpace(imported.OsHint) ? existing.OsHint : imported.OsHint;
            existing.Owner = string.IsNullOrWhiteSpace(imported.Owner) ? existing.Owner : imported.Owner;
            existing.Description = string.IsNullOrWhiteSpace(imported.Description) ? existing.Description : imported.Description;
            existing.Tags = imported.Tags.Count == 0 ? existing.Tags : imported.Tags;
        }

        if (overwriteCertificate)
        {
            existing.PinnedCertificateThumbprint = string.IsNullOrWhiteSpace(imported.PinnedCertificateThumbprint)
                ? existing.PinnedCertificateThumbprint
                : imported.PinnedCertificateThumbprint;
        }

        if (overwriteDpi)
        {
            existing.DpiProfile = imported.DpiProfile;
        }

        if (overwriteRouting)
        {
            existing.ProxyProfile = imported.ProxyProfile;
        }

        if (overwriteCredentials && !string.IsNullOrWhiteSpace(imported.Credential.Username))
        {
            existing.Credential.Domain = imported.Credential.Domain;
            existing.Credential.Username = imported.Credential.Username;
        }

        if (overwriteCredentials && !string.IsNullOrWhiteSpace(imported.Credential.EncryptedPassword))
        {
            existing.Credential.EncryptedPassword = imported.Credential.EncryptedPassword;
        }
    }
}
