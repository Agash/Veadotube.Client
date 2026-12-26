using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Veadotube.Client.Internal;

namespace Veadotube.Client;

/// <summary>
/// Finds the veadotube programs that run on this computer. Each keeps a file about itself in a folder of the user's
/// profile and renews it every few seconds.
/// </summary>
/// <param name="directory">The folder to look in, or null for <see cref="DefaultDirectory"/>.</param>
/// <param name="timeProvider">The clock.</param>
/// <param name="logger">The logger.</param>
public sealed partial class VeadotubeInstances(
    string? directory = null,
    TimeProvider? timeProvider = null,
    ILogger<VeadotubeInstances>? logger = null
)
{
    // veadotube's documentation: ignore what is older, its program is gone.
    private static readonly TimeSpan _oldest = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan _interval = TimeSpan.FromSeconds(1);

    private readonly string _directory = directory ?? DefaultDirectory;
    private readonly TimeProvider _time = timeProvider ?? TimeProvider.System;
    private readonly ILogger _logger = logger ?? NullLogger<VeadotubeInstances>.Instance;

    /// <summary>Gets the folder veadotube uses: <c>.veadotube/instances</c> in the user's profile.</summary>
    public static string DefaultDirectory { get; } =
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".veadotube",
            "instances"
        );

    /// <summary>Gets the programs that run, the one started first in front.</summary>
    /// <param name="ct">Cancels the reading.</param>
    /// <returns>The programs. One whose WebSocket server is off has no <see cref="VeadotubeInstance.Endpoint"/>.</returns>
    public async Task<ImmutableArray<VeadotubeInstance>> GetRunningAsync(
        CancellationToken ct = default
    ) => Running(await ReadAsync([], ct).ConfigureAwait(false));

    /// <summary>Gets the program that was started first among those with an open WebSocket server.</summary>
    /// <param name="program">
    /// Which program, such as <see cref="VeadotubeInstance.Mini"/>, or null for any.
    /// </param>
    /// <param name="ct">Cancels the reading.</param>
    /// <returns>The program, or null when there is none.</returns>
    public async Task<VeadotubeInstance?> FindAsync(
        string? program = null,
        CancellationToken ct = default
    ) =>
        (await GetRunningAsync(ct).ConfigureAwait(false)).FirstOrDefault(instance =>
            instance.Endpoint is not null
            && (
                string.IsNullOrEmpty(program)
                || string.Equals(instance.Program, program, StringComparison.Ordinal)
            )
        );

    /// <summary>Follows which programs run: gives them at once, and again whenever one starts, ends or changes.</summary>
    /// <param name="ct">Ends the following.</param>
    /// <returns>All programs that run, each time.</returns>
    public async IAsyncEnumerable<ImmutableArray<VeadotubeInstance>> WatchAsync(
        [EnumeratorCancellation] CancellationToken ct = default
    )
    {
        using PeriodicTimer timer = new(_interval, _time);
        ImmutableDictionary<string, InstanceFile> files = await ReadAsync([], ct)
            .ConfigureAwait(false);
        ImmutableArray<VeadotubeInstance> running = Running(files);
        yield return running;
        while (await timer.WaitForNextTickAsync(ct).ConfigureAwait(false))
        {
            files = await ReadAsync(files, ct).ConfigureAwait(false);
            ImmutableArray<VeadotubeInstance> now = Running(files);
            if (!now.AsSpan().SequenceEqual(running.AsSpan()))
            {
                running = now;
                yield return running;
            }
        }
    }

    [LoggerMessage(
        EventId = 10,
        Level = LogLevel.Debug,
        Message = "The file {Path} about a veadotube program cannot be read."
    )]
    private static partial void LogUnreadable(ILogger logger, string path, Exception exception);

    private static ImmutableArray<VeadotubeInstance> Running(
        ImmutableDictionary<string, InstanceFile> files
    ) =>
        [
            .. files
                .Values.Select(static file => file.ToInstance())
                .OrderBy(static instance => instance.Started, StringComparer.Ordinal)
                .ThenBy(static instance => instance.Id, StringComparer.Ordinal),
        ];

    // A file that cannot be read at the moment, as veadotube is writing it, counts as it was before.
    private async Task<ImmutableDictionary<string, InstanceFile>> ReadAsync(
        ImmutableDictionary<string, InstanceFile> before,
        CancellationToken ct
    )
    {
        if (!Directory.Exists(_directory))
        {
            return before.Clear();
        }

        long oldest = (_time.GetUtcNow() - _oldest).ToUnixTimeSeconds();
        var files = before.Clear().ToBuilder();
        foreach (string path in Directory.EnumerateFiles(_directory))
        {
            InstanceFile? file = await ReadAsync(path, ct).ConfigureAwait(false)
                ?? before.GetValueOrDefault(path);
            if (file is not null && file.Time >= oldest)
            {
                files[path] = file;
            }
        }

        return files.ToImmutable();
    }

    private async Task<InstanceFile?> ReadAsync(string path, CancellationToken ct)
    {
        try
        {
            FileStream stream = new(
                path,
                new FileStreamOptions
                {
                    Options = FileOptions.Asynchronous,
                    Share = FileShare.ReadWrite | FileShare.Delete,
                }
            );
            await using (stream.ConfigureAwait(false))
            {
                return await JsonSerializer
                    .DeserializeAsync(stream, VeadotubeJsonContext.Default.InstanceFile, ct)
                    .ConfigureAwait(false);
            }
        }
        catch (Exception ex)
            when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            LogUnreadable(_logger, path, ex);
            return null;
        }
    }
}
