using System.IO;

namespace RdpManager.Services;

public static class AppLogService
{
    private static readonly object SyncRoot = new();

    public static string LogFilePath
    {
        get
        {
            return AppDataPathService.GetFilePath("app.log");
        }
    }

    public static void Info(string message)
    {
        Write("INFO", message);
    }

    public static void Error(Exception exception, string message)
    {
        Write("ERROR", $"{message}{Environment.NewLine}{exception}");
    }

    private static void Write(string level, string message)
    {
        try
        {
            lock (SyncRoot)
            {
                File.AppendAllText(
                    LogFilePath,
                    $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss.fff zzz} [{level}] {message}{Environment.NewLine}");
            }
        }
        catch
        {
            // Logging must never prevent the app or command-line maintenance tasks from running.
        }
    }
}
