namespace Veadotube.Client.Internal;

/// <summary>A following, which ends once when it is disposed.</summary>
/// <param name="stop">Ends it.</param>
internal sealed class Following(Func<Task> stop) : IAsyncDisposable
{
    private Func<Task>? _stop = stop;

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _stop, value: null) is { } stop)
        {
            await stop().ConfigureAwait(false);
        }
    }
}
