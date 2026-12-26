using System.Globalization;
using System.Text;

namespace Veadotube.Client;

/// <summary>
/// Sends single commands to veadotube over HTTP, without a connection. They are the arguments of veadotube's command
/// line, listed at https://veado.tube/docs/tech/api/nodes/.
/// </summary>
/// <param name="http">The HTTP client to send them with.</param>
/// <param name="endpoint">The address of veadotube's server, the same as for the WebSocket.</param>
public sealed class VeadotubeCommands(HttpClient http, Uri endpoint)
{
    private const string ResultHeader = "Veadotube-Command";

    private readonly HttpClient _http = http;
    private readonly Uri _endpoint = new UriBuilder(endpoint)
    {
        Scheme = endpoint.Scheme is "wss" or "https" ? Uri.UriSchemeHttps : Uri.UriSchemeHttp,
    }.Uri;

    // The documentation says the header is Success or Error, and veadotube mini 2.2 has the two the wrong way round.
    // What it says of a command that cannot fail tells which one means success.
    private string? _success;

    /// <summary>Runs a command.</summary>
    /// <param name="command">
    /// Its words, such as <c>["nodes", "stateEvents", "mini", "push", "happy"]</c>.
    /// </param>
    /// <param name="ct">Cancels the wait for the answer.</param>
    /// <returns>What veadotube answered; empty for a command without an answer.</returns>
    /// <exception cref="VeadotubeException">veadotube is not running, or the command failed.</exception>
    public async Task<string> RunAsync(IEnumerable<string> command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        string[] words = [.. command];
        ArgumentOutOfRangeException.ThrowIfZero(words.Length, nameof(command));
        try
        {
            string success = _success ??= (
                await AskAsync(["instance"], ct).ConfigureAwait(false)
            ).Result;
            (string result, string answer) = await AskAsync(words, ct).ConfigureAwait(false);
            return result.Equals(success, StringComparison.Ordinal)
                ? answer
                : throw new VeadotubeException(
                    $"veadotube refused '{string.Join(' ', words)}': {answer}"
                );
        }
        catch (HttpRequestException ex)
        {
            throw new VeadotubeException(
                $"Could not reach veadotube at {_endpoint.AbsoluteUri}. Is its WebSocket server on?",
                ex
            );
        }
    }

    private async Task<(string Result, string Answer)> AskAsync(
        string[] words,
        CancellationToken ct
    )
    {
        using HttpResponseMessage response = await _http
            .GetAsync(Address(words), ct)
            .ConfigureAwait(false);
        return response.IsSuccessStatusCode
            ? (
                response.Headers.TryGetValues(ResultHeader, out IEnumerable<string>? results)
                    ? string.Join(',', results)
                    : string.Empty,
                (await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false)).TrimEnd()
            )
            : throw new VeadotubeException(
                $"veadotube does not know '{string.Join(' ', words)}' ({response.StatusCode})."
            );
    }

    private Uri Address(string[] words)
    {
        StringBuilder query = new();
        for (int i = 0; i < words.Length; i++)
        {
            _ = query
                .Append(i == 0 ? "cmd" : "&cmd")
                .Append(CultureInfo.InvariantCulture, $"{i}")
                .Append('=')
                .Append(Uri.EscapeDataString(words[i]));
        }

        return new UriBuilder(_endpoint) { Query = query.ToString() }.Uri;
    }
}
