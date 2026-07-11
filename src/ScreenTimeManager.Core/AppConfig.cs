namespace ScreenTimeManager.Core;

/// <summary>
/// 家長可調整的設定：解鎖密碼雜湊、時間參數、縮時測試模式（見 development-plan.md M6）。
/// 預設密碼為 Pin67074，僅在 <see cref="CreateDefault"/> 首次產生設定檔時計算一次雜湊，
/// 之後只有雜湊值與亂數 salt 會被寫入磁碟。
/// </summary>
public sealed class AppConfig
{
    public string PasswordHashHex { get; set; } = "";
    public string PasswordSaltHex { get; set; } = "";
    public bool DebugMode { get; set; }
    public double ReminderThresholdSeconds { get; set; } = 1800;
    public double ForcedLockThresholdSeconds { get; set; } = 3600;
    public double RequiredRestSeconds { get; set; } = 600;
    public double ForcedLockDurationSeconds { get; set; } = 600;

    public const string DefaultPassword = "Pin67074";

    public static AppConfig CreateDefault()
    {
        var salt = PasswordVerifier.GenerateSalt();
        var hash = PasswordVerifier.ComputeHash(DefaultPassword, salt);
        return new AppConfig
        {
            PasswordHashHex = Convert.ToHexString(hash),
            PasswordSaltHex = Convert.ToHexString(salt),
        };
    }

    public void SetPassword(string newPassword)
    {
        var salt = PasswordVerifier.GenerateSalt();
        var hash = PasswordVerifier.ComputeHash(newPassword, salt);
        PasswordHashHex = Convert.ToHexString(hash);
        PasswordSaltHex = Convert.ToHexString(salt);
    }

    public IPasswordVerifier CreatePasswordVerifier()
    {
        return new PasswordVerifier(Convert.FromHexString(PasswordHashHex), Convert.FromHexString(PasswordSaltHex));
    }

    public ScreenTimeOptions ToOptions()
    {
        if (DebugMode)
        {
            return ScreenTimeOptions.DebugFast;
        }

        return new ScreenTimeOptions
        {
            ReminderThreshold = TimeSpan.FromSeconds(ReminderThresholdSeconds),
            ForcedLockThreshold = TimeSpan.FromSeconds(ForcedLockThresholdSeconds),
            RequiredRestDuration = TimeSpan.FromSeconds(RequiredRestSeconds),
            ForcedLockDuration = TimeSpan.FromSeconds(ForcedLockDurationSeconds),
        };
    }
}
