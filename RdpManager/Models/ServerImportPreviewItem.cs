namespace RdpManager.Models;

public sealed class ServerImportPreviewItem
{
    public bool IsSelected { get; set; } = true;
    public bool OverwriteProfileFields { get; set; } = true;
    public bool OverwriteCredentialFields { get; set; } = true;
    public bool OverwriteRoutingFields { get; set; } = true;
    public bool OverwriteDpiFields { get; set; } = true;
    public bool OverwriteCertificateFields { get; set; } = true;
    public string Action { get; set; } = string.Empty;
    public string ExistingServerId { get; set; } = string.Empty;
    public string ExistingName { get; set; } = string.Empty;
    public string ChangeSummary { get; set; } = string.Empty;
    public ServerRecord ImportedServer { get; set; } = new();

    public string Name => ImportedServer.Name;
    public string HostPort => ImportedServer.HostPort;
    public string GroupPath => ImportedServer.GroupPath;
    public string Username => ImportedServer.Credential.Username;
    public string PasswordPolicy => string.IsNullOrWhiteSpace(ImportedServer.Credential.EncryptedPassword)
        ? "Keep existing saved password"
        : "Use imported encrypted password";
}
