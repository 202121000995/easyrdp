using System.Security.Cryptography;
using System.Text;

namespace RdpManager.Services;

public sealed class CredentialVaultService
{
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("RdpCommandCenter.Credentials.v1");

    public string ProtectPassword(string password)
    {
        if (string.IsNullOrEmpty(password))
        {
            return string.Empty;
        }

        byte[] clearBytes = Encoding.UTF8.GetBytes(password);
        byte[] encryptedBytes = ProtectedData.Protect(clearBytes, Entropy, DataProtectionScope.CurrentUser);
        return Convert.ToBase64String(encryptedBytes);
    }

    public string UnprotectPassword(string encryptedPassword)
    {
        if (string.IsNullOrWhiteSpace(encryptedPassword))
        {
            return string.Empty;
        }

        byte[] encryptedBytes = Convert.FromBase64String(encryptedPassword);
        byte[] clearBytes = ProtectedData.Unprotect(encryptedBytes, Entropy, DataProtectionScope.CurrentUser);
        return Encoding.UTF8.GetString(clearBytes);
    }
}
