using System.IO;
using System.Security.Cryptography;
using System.Text;
using CallPeek.Core.Storage;

namespace CallPeek.Infrastructure;

/// <summary>
/// Stores the QRZ password encrypted with Windows DPAPI (CurrentUser scope):
/// only your Windows account on this PC can decrypt it.
/// </summary>
public sealed class DpapiSecretStore(string path) : ISecretStore
{
    private static readonly byte[] Entropy = "CallPeek.QRZ.v1"u8.ToArray();

    public void Save(string secret)
    {
        var plain = Encoding.UTF8.GetBytes(secret);
        try
        {
            var protectedBytes = ProtectedData.Protect(plain, Entropy, DataProtectionScope.CurrentUser);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, protectedBytes);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plain);
        }
    }

    public string? Load()
    {
        try
        {
            if (!File.Exists(path)) return null;
            var plain = ProtectedData.Unprotect(File.ReadAllBytes(path), Entropy, DataProtectionScope.CurrentUser);
            try { return Encoding.UTF8.GetString(plain); }
            finally { CryptographicOperations.ZeroMemory(plain); }
        }
        catch (Exception ex) when (ex is CryptographicException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public void Delete()
    {
        try { File.Delete(path); } catch (IOException) { }
    }
}
