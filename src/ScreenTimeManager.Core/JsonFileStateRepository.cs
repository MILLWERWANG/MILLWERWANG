using System.Text.Json;

namespace ScreenTimeManager.Core;

/// <summary>
/// 以 JSON 檔持久化計時快照。部署時應放在 %ProgramData%\ScreenTimeManager\state.json，
/// 並設定僅系統管理員可寫，避免孩子帳戶自行竄改（見 development-plan.md 4.3 防規避設計）。
/// </summary>
public sealed class JsonFileStateRepository : IStateRepository
{
    private static readonly JsonSerializerOptions SerializerOptions = new() { WriteIndented = true };

    private readonly string _path;

    public JsonFileStateRepository(string path)
    {
        _path = path;
    }

    public PersistedState? Load()
    {
        if (!File.Exists(_path))
        {
            return null;
        }

        var json = File.ReadAllText(_path);
        return JsonSerializer.Deserialize<PersistedState>(json);
    }

    public void Save(PersistedState state)
    {
        var dir = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var json = JsonSerializer.Serialize(state, SerializerOptions);
        File.WriteAllText(_path, json);
    }
}
