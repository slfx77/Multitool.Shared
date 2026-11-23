namespace Slfx77.Multitool.Core.Models.Sources;

/// <summary>Identifies the nonempty content byte range supporting a reader's format recognition.</summary>
public sealed class ModelProbeEvidence
{
    /// <summary>Records bounded source bytes and the content rule they satisfy; extensions are not evidence.</summary>
    /// <param name="byteOffset">Offset into the candidate prefix.</param>
    /// <param name="byteLength">Positive number of bytes examined for recognition.</param>
    /// <param name="description">A nonblank content signature/header rule, at most 4096 characters.</param>
    /// <exception cref="ArgumentException">The range or description is outside its bounded domain.</exception>
    public ModelProbeEvidence(int byteOffset, int byteLength, string description)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(byteOffset);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(byteLength);
        if ((long)byteOffset + byteLength > ModelSourceCandidate.MaximumProbeBytes)
        {
            throw new ArgumentOutOfRangeException(nameof(byteLength), "Evidence exceeds the bounded probe.");
        }

        ModelSourceGuard.Text(description, nameof(description), 4096);
        ByteOffset = byteOffset;
        ByteLength = byteLength;
        Description = description;
    }

    /// <summary>The first examined byte in the prefix.</summary>
    public int ByteOffset { get; }

    /// <summary>The nonempty examined byte extent.</summary>
    public int ByteLength { get; }

    /// <summary>The content-based recognition rule, preserved verbatim.</summary>
    public string Description { get; }
}
