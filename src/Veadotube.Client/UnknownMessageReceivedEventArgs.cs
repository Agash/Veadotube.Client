namespace Veadotube.Client;

/// <summary>A message the client has no type for.</summary>
/// <param name="channel">The channel it came through.</param>
/// <param name="content">Its content, which is JSON in the UTF-8 encoding on the channels known so far.</param>
public sealed class UnknownMessageReceivedEventArgs(string channel, ReadOnlyMemory<byte> content)
    : EventArgs
{
    /// <summary>Gets the channel it came through.</summary>
    public string Channel { get; } = channel;

    /// <summary>Gets its content, which is JSON in the UTF-8 encoding on the channels known so far.</summary>
    public ReadOnlyMemory<byte> Content { get; } = content;
}
