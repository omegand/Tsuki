namespace Tsuki.Core.Settings;

internal interface IStartupRegistrationService
{
    bool IsSupported { get; }

    bool IsEnabled();

    void SetEnabled(bool enabled);
}
