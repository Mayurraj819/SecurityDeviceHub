namespace SecureDeviceHub.MAUI.Services;

// A singleton: HttpClientFactory can create multiple handler instances.
public sealed class SessionCoordinator
{
    internal SemaphoreSlim Gate { get; } = new(1, 1);
    private long _version;
    internal long Version => Interlocked.Read(ref _version);
    internal void SessionChanged() => Interlocked.Increment(ref _version);
}
