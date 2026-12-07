using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace WatchList.Web;

public sealed class FullClientAccess
{
    private readonly byte[] _digest;

    private FullClientAccess(byte[] digest) => _digest = digest;

    public static X509Certificate2 LoadCertificate(string thumbprint)
    {
        using var store = new X509Store(StoreName.My, StoreLocation.CurrentUser);
        store.Open(OpenFlags.ReadOnly);
        var matches = store.Certificates.Find(X509FindType.FindByThumbprint, thumbprint, validOnly: false);
        var certificate = matches.Count == 1 ? matches[0] : null;

        if (certificate is null || !certificate.HasPrivateKey
            || DateTime.Now < certificate.NotBefore || DateTime.Now >= certificate.NotAfter)
        {
            certificate?.Dispose();
            throw new InvalidOperationException("Install a current HTTPS certificate with a private key in the Windows user certificate store.");
        }

        return certificate;
    }

    public static string Create(string path)
    {
        var code = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        var digest = SHA256.HashData(Encoding.UTF8.GetBytes(code));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var file = File.Open(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        file.Write(digest);
        return code;
    }

    public static FullClientAccess Load(string path)
    {
        var digest = File.ReadAllBytes(path);
        if (digest.Length != SHA256.HashSizeInBytes)
            throw new InvalidDataException("The browser access file is invalid.");

        return new FullClientAccess(digest);
    }

    public bool Verify(string? code)
    {
        if (code is null || code.Length != 48)
            return false;

        return CryptographicOperations.FixedTimeEquals(_digest, SHA256.HashData(Encoding.UTF8.GetBytes(code.ToUpperInvariant())));
    }
}
