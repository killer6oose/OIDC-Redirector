using System.Security.Cryptography;
using System.Text;

namespace Redirector.Services;

public static class CryptoHelpers
{
    public static string Base64UrlEncode(byte[] data) =>
        Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    public static string NewState() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    public static string NewCodeVerifier() => Base64UrlEncode(RandomNumberGenerator.GetBytes(32));

    public static string CodeChallengeFromVerifier(string verifier)
    {
        var bytes = SHA256.HashData(Encoding.ASCII.GetBytes(verifier));
        return Base64UrlEncode(bytes);
    }

    public static string NewNonce() => Base64UrlEncode(RandomNumberGenerator.GetBytes(24));
}
