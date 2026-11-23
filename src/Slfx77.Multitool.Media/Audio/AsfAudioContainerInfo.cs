namespace Slfx77.Multitool.Media.Audio;

/// <summary>Describes admitted ASF timing and its first audio declaration without claiming codec availability.</summary>
public sealed class AsfAudioContainerInfo
{
    /// <summary>Retains the admitted duration and complete source extent.</summary>
    /// <param name="durationSeconds">Positive play duration minus preroll, or null when no positive duration was declared.</param>
    /// <param name="totalLength">Verified bytes from the inspected ASF origin through EOF, including opaque suffix bytes.</param>
    /// <param name="firstAudioStream">Literal base format and stream flags of the first audio declaration in header order.</param>
    internal AsfAudioContainerInfo(double? durationSeconds, long totalLength, AsfAudioStreamFormat firstAudioStream)
    {
        DurationSeconds = durationSeconds;
        TotalLength = totalLength;
        FirstAudioStream = firstAudioStream;
    }

    /// <summary>Gets the last positive finite file-properties duration minus preroll, retaining earlier positive values.</summary>
    public double? DurationSeconds { get; }

    /// <summary>Gets the verified actual bytes from the inspected header through EOF, including opaque suffix bytes.</summary>
    public long TotalLength { get; }

    /// <summary>
    ///     Gets the first declared audio stream in header order, without selecting playback or merging duplicate
    ///     identities.
    /// </summary>
    /// <remarks>Later audio declarations are still validated. Codec-private extension bytes remain opaque.</remarks>
    public AsfAudioStreamFormat FirstAudioStream { get; }
}
