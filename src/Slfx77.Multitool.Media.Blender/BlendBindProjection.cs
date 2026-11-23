// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Owns a measured static bind approximation and the exact source joint worlds used to establish it.</summary>
/// <remarks>
///     Matrices use sixteen row-major elements and row vectors. The error describes only the document's
///     default pose; it is not an animation or normal-direction bound. Blender must independently validate its evaluated
///     output.
/// </remarks>
public sealed class BlendBindProjection
{
    /// <summary>Snapshots finite parallel matrix palettes and their established output-space position bound.</summary>
    /// <param name="restMatrices">Projected rigid rests after float32 storage rounding, in skin-palette order.</param>
    /// <param name="jointWorldMatrices">Exact typed node worlds composed in double, in the same palette order.</param>
    /// <param name="maximumErrorMeters">Largest observed static source-versus-projection error in output meters.</param>
    /// <param name="maximumAllowedErrorMeters">Finite positive position limit applied to this projection.</param>
    /// <exception cref="ArgumentException">The palettes differ, exceed their bound, or contain incomplete/nonfinite matrices.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The observed error is invalid or exceeds the finite positive limit.</exception>
    public BlendBindProjection(IReadOnlyList<IReadOnlyList<float>> restMatrices,
        IReadOnlyList<IReadOnlyList<double>> jointWorldMatrices, double maximumErrorMeters,
        double maximumAllowedErrorMeters)
    {
        ArgumentNullException.ThrowIfNull(restMatrices);
        ArgumentNullException.ThrowIfNull(jointWorldMatrices);
        if (restMatrices.Count is < 1 or > 65536 || restMatrices.Count != jointWorldMatrices.Count)
        {
            throw new ArgumentException("Bind projection requires matching bounded matrix palettes.",
                nameof(restMatrices));
        }

        if (!double.IsFinite(maximumAllowedErrorMeters) || maximumAllowedErrorMeters <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumAllowedErrorMeters));
        }

        if (!double.IsFinite(maximumErrorMeters) || maximumErrorMeters < 0 ||
            maximumErrorMeters > maximumAllowedErrorMeters)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumErrorMeters));
        }

        var rests = new IReadOnlyList<float>[restMatrices.Count];
        var worlds = new IReadOnlyList<double>[rests.Length];
        for (var index = 0; index < rests.Length; index++)
        {
            if (restMatrices[index] is not { Count: 16 } rest || jointWorldMatrices[index] is not { Count: 16 } world)
            {
                throw new ArgumentException("Every bind projection matrix must contain sixteen values.");
            }

            var restCopy = rest.ToArray();
            var worldCopy = world.ToArray();
            if (restCopy.Any(static value => !float.IsFinite(value)) ||
                worldCopy.Any(static value => !double.IsFinite(value)))
            {
                throw new ArgumentException("Bind projection matrices must be finite.");
            }

            rests[index] = Array.AsReadOnly(restCopy);
            worlds[index] = Array.AsReadOnly(worldCopy);
        }

        RestMatrices = Array.AsReadOnly(rests);
        JointWorldMatrices = Array.AsReadOnly(worlds);
        MaximumErrorMeters = maximumErrorMeters;
        MaximumAllowedErrorMeters = maximumAllowedErrorMeters;
    }

    /// <summary>Gets owned float32 projected rests in the original skin-palette order.</summary>
    public IReadOnlyList<IReadOnlyList<float>> RestMatrices { get; }

    /// <summary>Gets owned double source joint worlds without bind projection or output-root multiplication.</summary>
    public IReadOnlyList<IReadOnlyList<double>> JointWorldMatrices { get; }

    /// <summary>Gets the measured default-pose displacement in output meters.</summary>
    public double MaximumErrorMeters { get; }

    /// <summary>Gets the maximum allowed default-pose displacement in output meters.</summary>
    public double MaximumAllowedErrorMeters { get; }
}
