// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Owns native Granny 2 matrix samples at exact output instants, retaining the original source owners.</summary>
/// <remarks>
///     These samples carry no bound on interpolation, interior arithmetic definedness or output fidelity.
///     Matrices use native frame composition against identity; hierarchical native composition requires separate
///     evaluation.
/// </remarks>
public sealed class SceneGranny2AnimationSamples
{
    /// <summary>Publishes completed private sample buffers without copying or rewriting original sources.</summary>
    /// <param name="clip">The exact original clip supplying its unchanged outer clock.</param>
    /// <param name="track">The exact original raw track and inner clock.</param>
    /// <param name="playbackDurationSeconds">The writer-selected complete output extent.</param>
    /// <param name="times">Exclusively owned sorted unique output instants, including both window endpoints.</param>
    /// <param name="values">Exclusively owned sixteen row-major native matrix components per instant.</param>
    internal SceneGranny2AnimationSamples(SceneAnimation clip, SceneMatrixTrack track, float playbackDurationSeconds,
        float[] times, float[] values)
    {
        Clip = clip;
        Track = track;
        PlaybackDurationSeconds = playbackDurationSeconds;
        Times = Array.AsReadOnly(times);
        Values = Array.AsReadOnly(values);
    }

    /// <summary>The exact original clip, including its clock and unchanged channel owners.</summary>
    public SceneAnimation Clip { get; }

    /// <summary>The exact raw source track retained by <see cref="Clip" />, including original controls and its clock.</summary>
    public SceneMatrixTrack Track { get; }

    /// <summary>The explicitly selected output end in seconds; Core does not infer or change the writer's extent.</summary>
    public float PlaybackDurationSeconds { get; }

    /// <summary>Strictly increasing owned Float32 output seconds, starting at zero and retaining the exact terminal instant.</summary>
    public IReadOnlyList<float> Times { get; }

    /// <summary>Sixteen owned row-major native matrix components per key, with no decomposition or extra normalization.</summary>
    public IReadOnlyList<float> Values { get; }

    /// <summary>Bytes reserved for this owner by incremental sampling, including its fixed storage allowance.</summary>
    public long RetainedBytes => 4096L + ((long)Times.Count + Values.Count) * sizeof(float);
}
