// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Maps independently lowered morph targets into the shared numeric union-knot packer.</summary>
/// <remarks>
///     One glTF weights sampler has one interpolation policy. Varying STEP and continuous drivers cannot
///     share that policy without changing a discontinuity, so that combination is explicitly refused. Continuous
///     LINEAR/cubic curves use exact one-sided source derivatives at union knots. The convex hull of interval
///     Bezier-control differences bounds every segment continuously, including Float32 output rounding.
/// </remarks>
internal static class ModelGltfMorphPacking
{
    /// <summary>Certifies or emits one exact node's complete weight sampler without changing any source arrays.</summary>
    /// <param name="targets">Original independent targets in stable order.</param>
    /// <param name="scalars">Corresponding standard, clock-free width-one channels.</param>
    /// <param name="width">Complete target count of the node's mesh.</param>
    /// <param name="defaults">Node override, mesh rest weights, or null for zero.</param>
    /// <param name="emit">Whether to allocate a complete immutable output track after admission.</param>
    /// <param name="token">Cancels key collection, certification and emission.</param>
    /// <param name="keyCount">Complete union-knot count, charged to the document budget.</param>
    /// <param name="workingBytes">Conservative numeric bytes including immutable output copies.</param>
    /// <param name="maximumError">Continuous absolute component error introduced by packing alone.</param>
    /// <returns>The packed channel when emitting, otherwise null.</returns>
    /// <exception cref="NotSupportedException">Policy, extent or numeric precision cannot be preserved.</exception>
    internal static SceneMorphTrack? Build(IReadOnlyList<SceneMorphTargetTrack> targets,
        IReadOnlyList<SceneMorphTrack> scalars, int width, IReadOnlyList<float>? defaults, bool emit,
        CancellationToken token, out int keyCount, out long workingBytes, out double maximumError)
    {
        token.ThrowIfCancellationRequested();
        if (targets.Count != scalars.Count)
        {
            throw new InvalidDataException(
                "Independent morph targets and lowered scalar channels must have matching counts.");
        }

        var components = new ModelGltfNumericComponent[scalars.Count];
        for (var index = 0; index < components.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            var scalar = scalars[index];
            if (scalar.TargetCount != 1 || scalar.Clock is not null)
            {
                throw new InvalidDataException("Morph packing requires already lowered clock-free scalar channels.");
            }

            var curve = new ModelGltfNumericCurve(scalar.Times, scalar.Weights, 1, scalar.Interpolation);
            components[index] = new ModelGltfNumericComponent(curve, 0, targets[index].TargetIndex);
        }

        var packed = ModelGltfNumericPacking.Build(components, width, defaults, emit, token,
            out keyCount, out workingBytes, out maximumError);
        return packed is null
            ? null
            : new SceneMorphTrack(targets[0].NodeIndex, packed.Width, packed.Times, packed.Values,
                packed.Interpolation);
    }
}
