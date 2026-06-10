using System.IO;

namespace RdpManager.Services;

public static class AppDataPathService
{
    public static string DirectoryPath
    {
        get
        {
            string directory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "RdpCommandCenter");
            Directory.CreateDirectory(directory);
            return directory;
        }
    }

    public static string GetFilePath(string fileName)
    {
        return Path.Combine(DirectoryPath, fileName);
    }
}
