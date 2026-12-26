namespace Veadotube.Client;

/// <summary>veadotube refused a request, did not answer it, or could not be reached.</summary>
public class VeadotubeException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="VeadotubeException"/> class.</summary>
    public VeadotubeException() { }

    /// <summary>Initializes a new instance of the <see cref="VeadotubeException"/> class with a message.</summary>
    /// <param name="message">What happened.</param>
    public VeadotubeException(string message)
        : base(message) { }

    /// <summary>
    /// Initializes a new instance of the <see cref="VeadotubeException"/> class with a message and its cause.
    /// </summary>
    /// <param name="message">What happened.</param>
    /// <param name="innerException">The cause.</param>
    public VeadotubeException(string message, Exception innerException)
        : base(message, innerException) { }
}
