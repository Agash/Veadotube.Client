using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.Extensions.Logging;

namespace Veadotube.Client.Internal;

/// <summary>
/// One kind of value that veadotube sends. It sends the same message to answer a request and to tell of a change, and
/// without an id of the request: a value goes to everybody who follows it, and then to the request that waits longest.
/// </summary>
/// <typeparam name="TKey">What tells whose value it is, such as the node's id.</typeparam>
/// <typeparam name="TValue">The type of the value.</typeparam>
/// <param name="options">How long to wait, and on which clock.</param>
/// <param name="logger">The logger.</param>
[SuppressMessage(
    "Design",
    "CA1001",
    Justification = "The semaphore holds nothing to free while its wait handle is unused, and a follower may still release it."
)]
internal sealed partial class Feed<TKey, TValue>(VeadotubeClientOptions options, ILogger logger)
    where TKey : notnull
{
    private readonly ConcurrentDictionary<
        TKey,
        ConcurrentQueue<TaskCompletionSource<TValue>>
    > _waiting = new();
    private readonly ConcurrentDictionary<TKey, ImmutableList<Action<TValue>>> _following = new();

    private readonly SemaphoreSlim _changing = new(1, 1);
    private volatile bool _hasEnded;

    /// <summary>Asks for a value and waits for it.</summary>
    public async Task<TValue> AskAsync(TKey key, Func<Task> ask, CancellationToken ct)
    {
        TaskCompletionSource<TValue> answer = new(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        _waiting.GetOrAdd(key, static _ => new()).Enqueue(answer);
        try
        {
            if (_hasEnded)
            {
                throw Closed();
            }

            await ask().ConfigureAwait(false);
            return await answer
                .Task.WaitAsync(options.RequestTimeout, options.TimeProvider, ct)
                .ConfigureAwait(false);
        }
        catch (TimeoutException ex)
        {
            throw new VeadotubeException(
                $"veadotube did not answer within {options.RequestTimeout.TotalSeconds.ToString(CultureInfo.InvariantCulture)} seconds.",
                ex
            );
        }
        finally
        {
            // A request that was given up must not take the answer to the next one.
            _ = answer.TrySetCanceled(CancellationToken.None);
        }
    }

    /// <summary>Takes a value from veadotube.</summary>
    public void Take(TKey key, TValue value)
    {
        foreach (Action<TValue> follower in _following.GetValueOrDefault(key, []))
        {
            Tell(follower, value);
        }

        if (_waiting.TryGetValue(key, out ConcurrentQueue<TaskCompletionSource<TValue>>? waiting))
        {
            bool isTaken = false;
            while (!isTaken && waiting.TryDequeue(out TaskCompletionSource<TValue>? answer))
            {
                // False for a request that was given up; the value is for the next one.
                isTaken = answer.TrySetResult(value);
            }
        }
    }

    /// <summary>
    /// Follows a value. veadotube is told once however many follow, and again when the last one stops.
    /// </summary>
    public async Task<IAsyncDisposable> FollowAsync(
        TKey key,
        Action<TValue> changed,
        Func<string, CancellationToken, Task> tell,
        CancellationToken ct
    )
    {
        ArgumentNullException.ThrowIfNull(changed);
        // A delegate of its own, so that one handler can follow twice and stop once.
        Action<TValue> follower = new(value => changed(value));
        await _changing.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            // First the follower and then the request, as the first value can come at once.
            bool isFirst = _following.GetValueOrDefault(key, []).IsEmpty;
            _following[key] = _following.GetValueOrDefault(key, []).Add(follower);
            if (isFirst)
            {
                await tell("listen", ct).ConfigureAwait(false);
            }
        }
        catch
        {
            _following[key] = _following[key].Remove(follower);
            throw;
        }
        finally
        {
            _ = _changing.Release();
        }

        return new Following(() => StopAsync(key, follower, tell));
    }

    /// <summary>Fails what still waits, as the connection has ended.</summary>
    public void End()
    {
        // Set before the waiting requests are failed: a request that comes later sees it and fails itself.
        _hasEnded = true;
        foreach (ConcurrentQueue<TaskCompletionSource<TValue>> waiting in _waiting.Values)
        {
            while (waiting.TryDequeue(out TaskCompletionSource<TValue>? answer))
            {
                _ = answer.TrySetException(Closed());
            }
        }
    }

    private static VeadotubeException Closed() =>
        new("The connection to veadotube closed before it answered.");

    [LoggerMessage(
        EventId = 6,
        Level = LogLevel.Error,
        Message = "A handler of a value from veadotube failed."
    )]
    private static partial void LogFollowerFailed(ILogger logger, Exception exception);

    private async Task StopAsync(
        TKey key,
        Action<TValue> follower,
        Func<string, CancellationToken, Task> tell
    )
    {
        await _changing.WaitAsync().ConfigureAwait(false);
        try
        {
            _following[key] = _following[key].Remove(follower);
            if (_following[key].IsEmpty && !_hasEnded)
            {
                await tell("unlisten", CancellationToken.None).ConfigureAwait(false);
            }
        }
        catch (VeadotubeException)
        {
            // Deliberately not logged: the connection or the node is gone, and the following with it.
        }
        finally
        {
            _ = _changing.Release();
        }
    }

    [SuppressMessage(
        "Design",
        "CA1031",
        Justification = "The application's handlers can throw anything, which must not end the connection."
    )]
    private void Tell(Action<TValue> follower, TValue value)
    {
        try
        {
            follower(value);
        }
        catch (Exception ex)
        {
            LogFollowerFailed(logger, ex);
        }
    }
}
