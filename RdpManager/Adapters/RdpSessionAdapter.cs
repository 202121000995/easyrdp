using RdpManager.Models;
using System.Diagnostics;
using System.IO;
using System.Text;
using RdpManager.Adapters.Forwarding;
using RdpManager.Views;

namespace RdpManager.Adapters;

public interface IRdpSessionAdapter
{
    void Connect(RdpConnectionSettings settings);
    void Disconnect();
}

public sealed class RdpSessionAdapter : IRdpSessionAdapter
{
    private readonly Dictionary<int, Socks5Forwarder> _socksForwarders = [];
    private readonly Action<RdpConnectionSettings>? _openEmbeddedSession;
    private readonly bool _preferExternalMstsc;

    public RdpSessionAdapter(Action<RdpConnectionSettings>? openEmbeddedSession = null, bool preferExternalMstsc = false)
    {
        _openEmbeddedSession = openEmbeddedSession;
        _preferExternalMstsc = preferExternalMstsc;
    }

    public void Connect(RdpConnectionSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        if (settings.RequiresLocalForwarder)
        {
            StartLocalForwarder(settings.LocalForwarder);
        }

        try
        {
            if (!_preferExternalMstsc && _openEmbeddedSession is not null)
            {
                _openEmbeddedSession(settings);
            }
            else
            {
                RdpSessionWindow window = new(settings, string.IsNullOrWhiteSpace(settings.SessionTitle) ? settings.TargetHost : settings.SessionTitle);
                window.Show();
            }
        }
        catch
        {
            LaunchExternal(settings);
        }
    }

    public static void LaunchExternal(RdpConnectionSettings settings)
    {
        SaveCredentialsForMstsc(settings);

        string rdpFilePath = WriteRdpFile(settings);
        ProcessStartInfo startInfo = new()
        {
            FileName = "mstsc.exe",
            Arguments = $"\"{rdpFilePath}\"",
            UseShellExecute = true
        };
        Process.Start(startInfo);
    }

    private static void SaveCredentialsForMstsc(RdpConnectionSettings settings)
    {
        if (string.IsNullOrWhiteSpace(settings.Username) || string.IsNullOrWhiteSpace(settings.ClearTextPassword))
        {
            return;
        }

        SaveCredential($"TERMSRV/{settings.TargetHost}", settings.Username, settings.ClearTextPassword);
        SaveCredential($"TERMSRV/{settings.TargetHost}:{settings.TargetPort}", settings.Username, settings.ClearTextPassword);
    }

    private static void SaveCredential(string target, string username, string password)
    {
        ProcessStartInfo startInfo = new()
        {
            FileName = "cmdkey.exe",
            Arguments = $"/generic:{Quote(target)} /user:{Quote(username)} /pass:{Quote(password)}",
            CreateNoWindow = true,
            UseShellExecute = false
        };

        using Process? process = Process.Start(startInfo);
        process?.WaitForExit(3000);
    }

    private static string Quote(string value)
    {
        return $"\"{value.Replace("\"", "\\\"")}\"";
    }

    public void Disconnect()
    {
        foreach (Socks5Forwarder forwarder in _socksForwarders.Values)
        {
            forwarder.Dispose();
        }

        _socksForwarders.Clear();
    }

    private void StartLocalForwarder(LocalForwarderSettings? settings)
    {
        if (settings is null)
        {
            throw new InvalidOperationException("Local forwarding settings are missing.");
        }

        if (settings.Mode != ProxyMode.Socks5)
        {
            throw new InvalidOperationException($"{settings.Mode} forwarding is not implemented yet.");
        }

        if (_socksForwarders.ContainsKey(settings.ListenPort))
        {
            return;
        }

        Socks5Forwarder forwarder = new(settings);
        forwarder.Start();
        _socksForwarders.Add(settings.ListenPort, forwarder);
    }

    private static string WriteRdpFile(RdpConnectionSettings settings)
    {
        string directory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "RdpCommandCenter",
            "Sessions");
        Directory.CreateDirectory(directory);

        string safeTarget = string.Join("_", $"{settings.RdpHostForControl}_{settings.RdpPortForControl}".Split(Path.GetInvalidFileNameChars()));
        string filePath = Path.Combine(directory, $"{safeTarget}.rdp");

        StringBuilder builder = new();
        builder.AppendLine($"full address:s:{settings.RdpHostForControl}:{settings.RdpPortForControl}");

        foreach (string property in settings.RdpProperties.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            builder.AppendLine(property);
        }

        File.WriteAllText(filePath, builder.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        return filePath;
    }
}
