using System.Globalization;
using System.IO;
using System.Text;
using RdpManager.Models;

namespace RdpManager.Services;

public sealed class ServerExportService
{
    public void ExportCsv(string filePath, IEnumerable<ServerRecord> servers)
    {
        StringBuilder builder = new();
        builder.AppendLine("name,host,port,group,os,tags,owner,domain,username,proxyMode,proxyHost,proxyPort,thumbprint,description");

        foreach (ServerRecord server in servers)
        {
            string[] values =
            [
                server.Name,
                server.Host,
                server.Port.ToString(CultureInfo.InvariantCulture),
                server.GroupPath,
                server.OsHint,
                server.TagText,
                server.Owner,
                server.Credential.Domain,
                server.Credential.Username,
                server.ProxyProfile.Mode.ToString(),
                server.ProxyProfile.Host,
                server.ProxyProfile.Port > 0 ? server.ProxyProfile.Port.ToString(CultureInfo.InvariantCulture) : string.Empty,
                server.PinnedCertificateThumbprint,
                server.Description
            ];

            builder.AppendLine(string.Join(",", values.Select(EscapeCsv)));
        }

        File.WriteAllText(filePath, builder.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    private static string EscapeCsv(string value)
    {
        if (!value.Contains(',') && !value.Contains('"') && !value.Contains('\n') && !value.Contains('\r'))
        {
            return value;
        }

        return $"\"{value.Replace("\"", "\"\"")}\"";
    }
}
