using System.Security.Cryptography;
using System.Text;

namespace ScreenTimeManager.Core;

/// <summary>
/// R5：強制鎖定解鎖密碼驗證。密碼以「salt + SHA-256」雜湊比對，
/// 不在程式碼或設定檔中儲存明碼（見 development-plan.md 第 7 節）。
/// </summary>
public sealed class PasswordVerifier : IPasswordVerifier
{
    private readonly byte[] _hash;
    private readonly byte[] _salt;

    public PasswordVerifier(byte[] hash, byte[] salt)
    {
        _hash = hash;
        _salt = salt;
    }

    public bool Verify(string password)
    {
        if (string.IsNullOrEmpty(password))
        {
            return false;
        }

        var computed = ComputeHash(password, _salt);
        return CryptographicOperations.FixedTimeEquals(computed, _hash);
    }

    public static byte[] ComputeHash(string password, byte[] salt)
    {
        var passwordBytes = Encoding.UTF8.GetBytes(password);
        var combined = new byte[salt.Length + passwordBytes.Length];
        Buffer.BlockCopy(salt, 0, combined, 0, salt.Length);
        Buffer.BlockCopy(passwordBytes, 0, combined, salt.Length, passwordBytes.Length);
        return SHA256.HashData(combined);
    }

    public static byte[] GenerateSalt()
    {
        return RandomNumberGenerator.GetBytes(16);
    }
}
