namespace RdpManager;

public partial class App : System.Windows.Application
{
    protected override void OnStartup(System.Windows.StartupEventArgs e)
    {
        base.OnStartup(e);

        RdpManager.Services.AppLogService.Info("Application starting.");

        DispatcherUnhandledException += (_, args) =>
        {
            RdpManager.Services.AppLogService.Error(args.Exception, "Dispatcher unhandled exception.");
            args.Handled = true;
            System.Windows.MessageBox.Show(args.Exception.Message, "程序异常", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
        };

        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception exception)
            {
                RdpManager.Services.AppLogService.Error(exception, "AppDomain unhandled exception.");
            }
        };

        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            RdpManager.Services.AppLogService.Error(args.Exception, "Unobserved task exception.");
            args.SetObserved();
        };

        if (TryHandleCommandLine(Environment.GetCommandLineArgs().Skip(1).ToArray()))
        {
            Shutdown(0);
            return;
        }

        MainWindow window = new();
        window.Show();
    }

    private static bool TryHandleCommandLine(string[] args)
    {
        WriteCommandStatus($"Args: {string.Join(" ", args.Select((value, index) => index == 4 ? "***" : value))}");

        if (args.Length == 0)
        {
            return false;
        }

        if (!string.Equals(args[0], "--set-credential", StringComparison.OrdinalIgnoreCase) || args.Length < 5)
        {
            WriteCommandStatus("Unsupported command.");
            return false;
        }

        string host = args[1];
        int port = int.TryParse(args[2], out int parsedPort) ? parsedPort : 3389;
        string username = args[3];
        string password = args[4];

        RdpManager.Services.ServerRepository repository = new();
        List<RdpManager.Models.ServerRecord> servers = repository.Load().ToList();
        RdpManager.Models.ServerRecord? server = servers.FirstOrDefault(item =>
            string.Equals(item.Host, host, StringComparison.OrdinalIgnoreCase) && item.Port == port);

        if (server is null)
        {
            WriteCommandStatus($"Server not found: {host}:{port}. Loaded {servers.Count} server(s).");
            return true;
        }

        RdpManager.Services.CredentialVaultService vault = new();
        server.Credential.Username = username;
        server.Credential.EncryptedPassword = vault.ProtectPassword(password);
        repository.Save(servers);
        WriteCommandStatus($"Credential updated for {host}:{port}. HasPassword={server.Credential.HasPassword}.");
        RdpManager.Services.AppLogService.Info($"Credential updated for {host}:{port}.");
        return true;
    }

    private static void WriteCommandStatus(string message)
    {
        try
        {
            RdpManager.Services.AppLogService.Info($"Command: {message}");
            System.IO.File.WriteAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "last-command.txt"), message);
        }
        catch
        {
        }
    }
}
