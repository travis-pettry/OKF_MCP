using OkfMcp.Models;

namespace OkfMcp.Services;

public sealed class OkfBundleCatalog
{
    private OkfBundle? _bundle;

    public bool IsLoaded => Volatile.Read(ref _bundle) is not null;

    public OkfBundle Bundle => Volatile.Read(ref _bundle)
        ?? throw new InvalidOperationException("The OKF documentation bundle has not loaded.");

    public void Initialize(OkfBundle bundle)
    {
        ArgumentNullException.ThrowIfNull(bundle);
        if (Interlocked.CompareExchange(ref _bundle, bundle, null) is not null)
        {
            throw new InvalidOperationException("The OKF documentation bundle was already initialized.");
        }
    }
}
