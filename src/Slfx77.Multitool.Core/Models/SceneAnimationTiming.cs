// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Preserves optional source rate declarations and their evidence without inventing a frame rate.</summary>
public sealed class SceneAnimationTiming
{
    /// <summary>Copies independent timing metadata exactly, leaving every omitted field absent.</summary>
    /// <param name="framesPerSecond">An optional positive finite interpreted frame rate.</param>
    /// <param name="rawRate">An optional positive finite original source rate; its presence does not infer FPS.</param>
    /// <param name="rawRateUnit">An optional nonblank original unit label, preserved without trimming.</param>
    /// <param name="provenance">The evidence category for the timing interpretation.</param>
    /// <param name="evidence">Optional exact source or interpretation evidence, including empty text.</param>
    /// <exception cref="ArgumentOutOfRangeException">A supplied rate is nonpositive or nonfinite, or provenance is undefined.</exception>
    /// <exception cref="ArgumentException">A supplied raw unit label is empty or whitespace only.</exception>
    public SceneAnimationTiming(double? framesPerSecond = null, double? rawRate = null, string? rawRateUnit = null,
        SceneValueProvenance provenance = SceneValueProvenance.Unknown, string? evidence = null)
    {
        if (framesPerSecond is { } fps && (!double.IsFinite(fps) || fps <= 0))
        {
            throw new ArgumentOutOfRangeException(nameof(framesPerSecond));
        }

        if (rawRate is { } rate && (!double.IsFinite(rate) || rate <= 0))
        {
            throw new ArgumentOutOfRangeException(nameof(rawRate));
        }

        if (rawRateUnit is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(rawRateUnit);
        }

        if (!Enum.IsDefined(provenance))
        {
            throw new ArgumentOutOfRangeException(nameof(provenance));
        }

        FramesPerSecond = framesPerSecond;
        RawRate = rawRate;
        RawRateUnit = rawRateUnit;
        Provenance = provenance;
        Evidence = evidence;
    }

    /// <summary>The stated frame rate, or null when unknown or absent.</summary>
    public double? FramesPerSecond { get; }

    /// <summary>The original declared numeric rate, or null when absent.</summary>
    public double? RawRate { get; }

    /// <summary>The original raw-rate unit label, or null when absent.</summary>
    public string? RawRateUnit { get; }

    /// <summary>The evidence category, independently retained even when rate fields are absent.</summary>
    public SceneValueProvenance Provenance { get; }

    /// <summary>The unchanged evidence text; it is not parsed or normalized.</summary>
    public string? Evidence { get; }
}
