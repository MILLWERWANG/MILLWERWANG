using ScreenTimeManager.Core;
using Xunit;

namespace ScreenTimeManager.Core.Tests;

public class PasswordVerifierTests
{
    private static PasswordVerifier CreateDefaultVerifier(out byte[] salt)
    {
        salt = PasswordVerifier.GenerateSalt();
        var hash = PasswordVerifier.ComputeHash("Pin67074", salt);
        return new PasswordVerifier(hash, salt);
    }

    // UT-09：正確密碼 Pin67074 → 通過
    [Fact]
    public void Verify_CorrectPassword_ReturnsTrue()
    {
        var verifier = CreateDefaultVerifier(out _);

        Assert.True(verifier.Verify("Pin67074"));
    }

    // UT-10：錯誤密碼、空字串、大小寫錯誤（如 pin67074）→ 全部拒絕
    [Theory]
    [InlineData("1234")]
    [InlineData("")]
    [InlineData("pin67074")]
    [InlineData("Pin67074 ")]
    [InlineData("PIN67074")]
    public void Verify_IncorrectPassword_ReturnsFalse(string attempt)
    {
        var verifier = CreateDefaultVerifier(out _);

        Assert.False(verifier.Verify(attempt));
    }

    [Fact]
    public void Verify_Null_ReturnsFalse()
    {
        var verifier = CreateDefaultVerifier(out _);

        Assert.False(verifier.Verify(null!));
    }
}
