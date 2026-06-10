using RdpManager.Models;
using RdpManager.Services;

if (args.Length < 5 || !string.Equals(args[0], "set-credential", StringComparison.OrdinalIgnoreCase))
{
    Console.WriteLine("Usage: RdpManager.Cli set-credential <host> <port> <username> <password>");
    return 2;
}

string host = args[1];
int port = int.TryParse(args[2], out int parsedPort) ? parsedPort : 3389;
string username = args[3];
string password = args[4];

ServerRepository repository = new();
List<ServerRecord> servers = repository.Load().ToList();
ServerRecord? server = servers.FirstOrDefault(item =>
    string.Equals(item.Host, host, StringComparison.OrdinalIgnoreCase) && item.Port == port);

if (server is null)
{
    Console.WriteLine($"Server not found: {host}:{port}");
    return 1;
}

CredentialVaultService vault = new();
server.Credential.Username = username;
server.Credential.EncryptedPassword = vault.ProtectPassword(password);
repository.Save(servers);

Console.WriteLine($"Credential updated for {host}:{port}. HasPassword={server.Credential.HasPassword}");
return 0;
