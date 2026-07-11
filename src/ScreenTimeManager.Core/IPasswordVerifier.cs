namespace ScreenTimeManager.Core;

public interface IPasswordVerifier
{
    bool Verify(string password);
}
