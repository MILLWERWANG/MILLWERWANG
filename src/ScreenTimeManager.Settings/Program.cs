using ScreenTimeManager.Core;

namespace ScreenTimeManager.Settings;

/// <summary>
/// 家長設定工具（development-plan.md M6）：修改解鎖密碼、時間參數、縮時測試模式。
/// 需以系統管理員身分執行，因為 config.json 依 deploy/install.ps1 的 ACL 僅系統管理員可寫。
/// </summary>
public static class Program
{
    public static int Main(string[] args)
    {
        var repository = new JsonFileConfigRepository(AppPaths.ConfigFilePath);

        if (args.Length > 0)
        {
            return RunNonInteractive(args, repository);
        }

        RunInteractiveMenu(repository);
        return 0;
    }

    private static void RunInteractiveMenu(IConfigRepository repository)
    {
        while (true)
        {
            var config = repository.Load();
            Console.WriteLine();
            Console.WriteLine("=== 使用時間管理工具：家長設定 ===");
            Console.WriteLine($"設定檔位置：{AppPaths.ConfigFilePath}");
            PrintCurrentSettings(config);
            Console.WriteLine();
            Console.WriteLine("1) 修改解鎖密碼");
            Console.WriteLine("2) 修改時間參數（分鐘）");
            Console.WriteLine("3) 切換縮時測試模式 (目前: " + (config.DebugMode ? "開啟" : "關閉") + ")");
            Console.WriteLine("0) 離開");
            Console.Write("請選擇：");

            switch (Console.ReadLine()?.Trim())
            {
                case "1":
                    ChangePassword(config, repository);
                    break;
                case "2":
                    ChangeTimeParameters(config, repository);
                    break;
                case "3":
                    config.DebugMode = !config.DebugMode;
                    repository.Save(config);
                    Console.WriteLine(config.DebugMode ? "已開啟縮時測試模式。" : "已關閉縮時測試模式。");
                    break;
                case "0":
                    return;
                default:
                    Console.WriteLine("無效的選項。");
                    break;
            }
        }
    }

    private static void ChangePassword(AppConfig config, IConfigRepository repository)
    {
        var password = ReadMaskedLine("請輸入新的解鎖密碼：");
        if (string.IsNullOrEmpty(password))
        {
            Console.WriteLine("密碼不可為空，已取消。");
            return;
        }

        var confirm = ReadMaskedLine("請再輸入一次以確認：");
        if (password != confirm)
        {
            Console.WriteLine("兩次輸入不一致，已取消。");
            return;
        }

        config.SetPassword(password);
        repository.Save(config);
        Console.WriteLine("密碼已更新。");
    }

    private static void ChangeTimeParameters(AppConfig config, IConfigRepository repository)
    {
        config.ReminderThresholdSeconds = ReadMinutesAsSeconds("提醒門檻（分鐘）", config.ReminderThresholdSeconds);
        config.ForcedLockThresholdSeconds = ReadMinutesAsSeconds("強制鎖定門檻（分鐘）", config.ForcedLockThresholdSeconds);
        config.RequiredRestSeconds = ReadMinutesAsSeconds("必要休息時間（分鐘）", config.RequiredRestSeconds);
        config.ForcedLockDurationSeconds = ReadMinutesAsSeconds("強制鎖定時長（分鐘）", config.ForcedLockDurationSeconds);
        repository.Save(config);
        Console.WriteLine("時間參數已更新（下次程式啟動後生效）。");
    }

    private static double ReadMinutesAsSeconds(string label, double currentSeconds)
    {
        Console.Write($"{label}（目前 {currentSeconds / 60:0.##} 分，直接按 Enter 保留不變）：");
        var input = Console.ReadLine();
        if (string.IsNullOrWhiteSpace(input))
        {
            return currentSeconds;
        }

        if (double.TryParse(input, out var minutes) && minutes > 0)
        {
            return minutes * 60;
        }

        Console.WriteLine("輸入無效，保留原值。");
        return currentSeconds;
    }

    private static void PrintCurrentSettings(AppConfig config)
    {
        var options = config.ToOptions();
        Console.WriteLine($"提醒門檻：{options.ReminderThreshold.TotalMinutes:0.##} 分");
        Console.WriteLine($"強制鎖定門檻：{options.ForcedLockThreshold.TotalMinutes:0.##} 分");
        Console.WriteLine($"必要休息時間：{options.RequiredRestDuration.TotalMinutes:0.##} 分");
        Console.WriteLine($"強制鎖定時長：{options.ForcedLockDuration.TotalMinutes:0.##} 分");
        Console.WriteLine($"縮時測試模式：{(config.DebugMode ? "開啟" : "關閉")}");
    }

    private static string ReadMaskedLine(string prompt)
    {
        Console.Write(prompt);
        var buffer = new List<char>();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter)
            {
                Console.WriteLine();
                return new string(buffer.ToArray());
            }

            if (key.Key == ConsoleKey.Backspace)
            {
                if (buffer.Count > 0)
                {
                    buffer.RemoveAt(buffer.Count - 1);
                    Console.Write("\b \b");
                }

                continue;
            }

            if (!char.IsControl(key.KeyChar))
            {
                buffer.Add(key.KeyChar);
                Console.Write('*');
            }
        }
    }

    /// <summary>非互動模式，供腳本／CI 呼叫：--set-password &lt;pwd&gt;、--show</summary>
    private static int RunNonInteractive(string[] args, IConfigRepository repository)
    {
        var config = repository.Load();

        switch (args[0])
        {
            case "--show":
                PrintCurrentSettings(config);
                return 0;

            case "--set-password" when args.Length > 1:
                config.SetPassword(args[1]);
                repository.Save(config);
                Console.WriteLine("密碼已更新。");
                return 0;

            case "--debug-mode" when args.Length > 1 && bool.TryParse(args[1], out var enabled):
                config.DebugMode = enabled;
                repository.Save(config);
                Console.WriteLine($"縮時測試模式：{(enabled ? "開啟" : "關閉")}");
                return 0;

            default:
                Console.Error.WriteLine("用法：ScreenTimeManager.Settings [--show | --set-password <新密碼> | --debug-mode <true|false>]");
                return 1;
        }
    }
}
