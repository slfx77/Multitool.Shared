namespace Slfx77.Multitool.Media.Audio;

/// <summary>Identifies malformed ordinary RIFF/WAVE framing without classifying transport failures as format failures.</summary>
/// <remarks>Formatter-based serialization is obsolete and is not part of this .NET 10 API.</remarks>
#pragma warning disable RCS1194 // All three ordinary constructors exist; obsolete formatter serialization is outside this API.
public sealed class InvalidWaveContainerException : IOException
{
    /// <summary>Creates the ordinary malformed-container diagnostic.</summary>
    public InvalidWaveContainerException()
        : base("Not a complete, playable RIFF/WAVE container.")
    {
    }

    /// <summary>Creates a diagnostic for the specific malformed container boundary.</summary>
    /// <param name="message">The explanation of the invalid container, or null.</param>
    public InvalidWaveContainerException(string? message)
        : base(message)
    {
    }

    /// <summary>Creates a diagnostic with its explicit format-related cause.</summary>
    /// <param name="message">The explanation of the invalid container, or null.</param>
    /// <param name="innerException">The original format-related cause, or null.</param>
    public InvalidWaveContainerException(string? message, Exception? innerException)
        : base(message, innerException)
    {
    }

}
#pragma warning restore RCS1194
