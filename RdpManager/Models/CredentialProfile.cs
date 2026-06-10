namespace RdpManager.Models;

public sealed class CredentialProfile
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = string.Empty;
    public string Domain { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string EncryptedPassword { get; set; } = string.Empty;

    public bool HasPassword => !string.IsNullOrWhiteSpace(EncryptedPassword);

    public string DisplayName
    {
        get
        {
            if (string.IsNullOrWhiteSpace(Username))
            {
                return "-";
            }

            return string.IsNullOrWhiteSpace(Domain) ? Username : $"{Domain}\\{Username}";
        }
    }
}
