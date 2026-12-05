using System.Security.Cryptography;
using System.Text;
using WatchLists.Services.ReliableSync;

namespace WatchList.Web;

internal sealed class WebCloudPairingStore(string path)
{
    public bool Exists => File.Exists(path);

    public WebCloudPairing Read()
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("Web pairing requires Windows user storage.");

        var protectedData = File.ReadAllBytes(path);
        var clearData = ProtectedData.Unprotect(protectedData, null, DataProtectionScope.CurrentUser);
        try
        {
            return SyncJson.Read<WebCloudPairing>(Encoding.UTF8.GetString(clearData));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(clearData);
        }
    }

    public void Save(WebCloudPairing pairing)
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("Web pairing requires Windows user storage.");

        var clearData = Encoding.UTF8.GetBytes(SyncJson.Write(pairing));
        var temporary = path + "." + Guid.NewGuid().ToString("N");
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(temporary, ProtectedData.Protect(clearData, null, DataProtectionScope.CurrentUser));
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(clearData);
            File.Delete(temporary);
        }
    }

    public void Remove() => File.Delete(path);
}
