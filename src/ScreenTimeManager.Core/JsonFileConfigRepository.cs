using System.Text.Json;

namespace ScreenTimeManager.Core;

/// <summary>
/// 設定檔（密碼雜湊、時間參數、縮時模式）持久化。首次執行時若檔案不存在，
/// 會以 <see cref="AppConfig.CreateDefault"/>（Pin67074）建立並寫入磁碟。
/// </summary>
public sealed class JsonFileConfigRepository : IConfigRepository
{
    private static readonly JsonSerializerOptions SerializerOptions = new() { WriteIndented = true };

    private readonly string _path;

    public JsonFileConfigRepository(string path)
    {
        _path = path;
    }

    public AppConfig Load()
    {
        if (!File.Exists(_path))
        {
            var defaultConfig = AppConfig.CreateDefault();
            Save(defaultConfig);
            return defaultConfig;
        }

        var json = File.ReadAllText(_path);
        return JsonSerializer.Deserialize<AppConfig>(json) ?? AppConfig.CreateDefault();
    }

    public void Save(AppConfig config)
    {
        var dir = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var json = JsonSerializer.Serialize(config, SerializerOptions);
        File.WriteAllText(_path, json);
    }
}
