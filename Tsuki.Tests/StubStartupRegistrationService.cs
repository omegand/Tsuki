using Tsuki.Core.Settings;

namespace Tsuki.Tests;

internal sealed class StubStartupRegistrationService : IStartupRegistrationService
{
    public bool IsSupported { get; init; } = true;

    public bool EnabledState { get; set; }

    public int IsEnabledCallCount { get; private set; }

    public int SetEnabledCallCount { get; private set; }

    public bool? LastSetEnabledValue { get; private set; }

    public Exception? ExceptionToThrowOnGet { get; set; }

    public Exception? ExceptionToThrowOnSet { get; set; }

    public bool IsEnabled()
    {
        IsEnabledCallCount++;
        if (ExceptionToThrowOnGet is not null)
            throw ExceptionToThrowOnGet;

        return EnabledState;
    }

    public void SetEnabled(bool enabled)
    {
        SetEnabledCallCount++;
        LastSetEnabledValue = enabled;
        if (ExceptionToThrowOnSet is not null)
            throw ExceptionToThrowOnSet;

        EnabledState = enabled;
    }
}
