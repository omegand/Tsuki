namespace Tsuki.Core.Settings;

internal sealed class NoOpStartupRegistrationService : IStartupRegistrationService
{
    public bool IsSupported => false;

    public bool IsEnabled() => false;

    public void SetEnabled(bool enabled)
    {
    }
}
