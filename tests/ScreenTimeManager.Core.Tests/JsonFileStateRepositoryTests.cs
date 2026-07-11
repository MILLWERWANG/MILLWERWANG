using ScreenTimeManager.Core;
using Xunit;

namespace ScreenTimeManager.Core.Tests;

public class JsonFileStateRepositoryTests : IDisposable
{
    private readonly string _tempPath = Path.Combine(Path.GetTempPath(), $"stm-state-{Guid.NewGuid():N}.json");

    // UT-12：狀態序列化 → 反序列化 round-trip 資料一致
    [Fact]
    public void SaveThenLoad_RoundTripsAllFields()
    {
        var repository = new JsonFileStateRepository(_tempPath);
        var original = new PersistedState
        {
            Phase = UsagePhase.ForcedLock,
            AccumulatedUsage = TimeSpan.FromMinutes(63.5),
            ForcedLockRemaining = TimeSpan.FromMinutes(4),
            SavedAtUtc = new DateTimeOffset(2026, 3, 15, 9, 30, 0, TimeSpan.Zero),
        };

        repository.Save(original);
        var loaded = repository.Load();

        Assert.NotNull(loaded);
        Assert.Equal(original.Phase, loaded!.Phase);
        Assert.Equal(original.AccumulatedUsage, loaded.AccumulatedUsage);
        Assert.Equal(original.ForcedLockRemaining, loaded.ForcedLockRemaining);
        Assert.Equal(original.SavedAtUtc, loaded.SavedAtUtc);
    }

    [Fact]
    public void Load_WhenFileMissing_ReturnsNull()
    {
        var repository = new JsonFileStateRepository(_tempPath);

        Assert.Null(repository.Load());
    }

    public void Dispose()
    {
        if (File.Exists(_tempPath))
        {
            File.Delete(_tempPath);
        }
    }
}
