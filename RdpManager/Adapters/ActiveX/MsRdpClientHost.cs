using System.Windows.Forms;
using RdpManager.Models;

namespace RdpManager.Adapters.ActiveX;

public sealed class MsRdpClientHost : AxHost
{
    private const string MsRdpClientClsid = "a41a4187-5a86-4e26-b40a-856f9035d9cb";

    public MsRdpClientHost()
        : base(MsRdpClientClsid)
    {
        Dock = DockStyle.Fill;
    }

    public void Connect(RdpConnectionSettings settings)
    {
        dynamic client = GetOcx();
        client.Server = settings.RdpHostForControl;

        string username = GetStringProperty(settings, "username");
        if (!string.IsNullOrWhiteSpace(username))
        {
            client.UserName = username;
        }

        TrySet(() => client.DesktopWidth = GetIntProperty(settings, "desktopwidth", 1280));
        TrySet(() => client.DesktopHeight = GetIntProperty(settings, "desktopheight", 800));
        TrySet(() => client.AdvancedSettings2.RDPPort = settings.RdpPortForControl);
        TrySet(() => client.AdvancedSettings2.SmartSizing = GetBoolProperty(settings, "smart sizing"));
        TrySet(() => client.AdvancedSettings2.EnableCredSspSupport = true);
        TrySet(() =>
        {
            if (!string.IsNullOrWhiteSpace(settings.ClearTextPassword))
            {
                client.AdvancedSettings2.ClearTextPassword = settings.ClearTextPassword;
            }
        });

        client.Connect();
    }

    public void DisconnectSession()
    {
        try
        {
            dynamic client = GetOcx();
            if (client.Connected != 0)
            {
                client.Disconnect();
            }
        }
        catch
        {
            // The hosting window may be closing after the ActiveX control has already torn down.
        }
    }

    public int GetConnectedState()
    {
        try
        {
            dynamic client = GetOcx();
            return (int)client.Connected;
        }
        catch
        {
            return -1;
        }
    }

    private static int GetIntProperty(RdpConnectionSettings settings, string name, int fallback)
    {
        string value = GetStringProperty(settings, name);
        return int.TryParse(value, out int result) ? result : fallback;
    }

    private static bool GetBoolProperty(RdpConnectionSettings settings, string name)
    {
        return GetIntProperty(settings, name, 0) == 1;
    }

    private static string GetStringProperty(RdpConnectionSettings settings, string name)
    {
        string prefix = $"{name}:";
        string? property = settings.RdpProperties.FirstOrDefault(value => value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
        if (property is null)
        {
            return string.Empty;
        }

        string[] parts = property.Split(':', 3);
        return parts.Length == 3 ? parts[2] : string.Empty;
    }

    private static void TrySet(Action action)
    {
        try
        {
            action();
        }
        catch
        {
            // Different RDP ActiveX versions expose different optional settings.
        }
    }
}
