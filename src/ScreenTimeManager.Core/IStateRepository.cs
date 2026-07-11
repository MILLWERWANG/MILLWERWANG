namespace ScreenTimeManager.Core;

public interface IStateRepository
{
    PersistedState? Load();
    void Save(PersistedState state);
}

public interface IConfigRepository
{
    AppConfig Load();
    void Save(AppConfig config);
}
