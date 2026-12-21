using System.Security.Cryptography;
using System.Text;

namespace ClubManagement.Business.Helpers;

/// <summary>
/// Same password hash as the legacy CLUtility.GetEncryptedPassword used for UsersSM:
/// MD5 of the Base64 text of the ASCII password, as lowercase hex.
/// Kept only so existing UsersSM passwords keep working.
/// </summary>
public static class LegacyPasswordHasher
{
    public static string Hash(string password)
    {
        var base64 = Convert.ToBase64String(Encoding.ASCII.GetBytes(password));
        var hash = MD5.HashData(Encoding.ASCII.GetBytes(base64));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
