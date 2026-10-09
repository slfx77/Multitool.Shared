namespace Slfx77.Multitool.Media.Audio;

/// <summary>Describes admitted ASF audio-container timing without claiming that its audio codec is available.</summary>
public sealed class AsfAudioContainerInfo
{
    /// <summary>Retains the admitted duration and complete source extent.</summary>
    /// <param name="durationSeconds">Positive play duration minus preroll, or null when no positive duration was declared.</param>
    /// <param name="totalLength">Verified bytes from the inspected ASF origin through EOF, including opaque suffix bytes.</param>
    internal AsfAudioContainerInfo(double? durationSeconds, long totalLength)
    {
        DurationSeconds = durationSeconds;
        TotalLength = totalLength;
    }

    /// <summary>Gets the last positive finite file-properties duration minus preroll, retaining earlier positive values.</summary>
    public double? DurationSeconds { get; }

    /// <summary>Gets the verified actual bytes from the inspected header through EOF, including opaque suffix bytes.</summary>
    public long TotalLength { get; }
}
