// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using System.Diagnostics.CodeAnalysis;
using System.Collections.ObjectModel;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Owns exact evaluated chan_mat storage for true rest under one immutable original-node layout.</summary>
internal sealed class BlendArmatureRestChannels
{
    private readonly BlendNativeHierarchyLayout _layout;
    private readonly double _optionScale;
    private readonly int _skinIndex;

    /// <summary>Retains privately owned channel and serialization arrays after complete Float32 validation.</summary>
    private BlendArmatureRestChannels(BlendNativeHierarchyLayout layout, int skinIndex, double optionScale,
        BlendMatrixEnvelope[] matrices,
        IReadOnlyList<double>[] stored)
    {
        _layout = layout;
        _skinIndex = skinIndex;
        _optionScale = optionScale;
        Matrices = Array.AsReadOnly(matrices);
        Stored = Array.AsReadOnly(stored);
    }

    /// <summary>All sixteen actual runtime lanes in original skin joint order, without affine normalization.</summary>
    internal ReadOnlyCollection<BlendMatrixEnvelope> Matrices { get; }

    /// <summary>Exact Float32 values promoted to binary64 for lossless final-import conditions.</summary>
    internal ReadOnlyCollection<IReadOnlyList<double>> Stored { get; }

    /// <summary>Validates and copies complete singleton storage before publishing a layout-associated owner.</summary>
    [SuppressMessage("Sonar", "S1244", Justification =
        "Exact singleton Float32 storage is the native readback contract, not a numerical tolerance comparison.")]
    internal static BlendArmatureRestChannels Create(BlendNativeHierarchyLayout layout, int skinIndex,
        double optionScale,
        IReadOnlyList<BlendMatrixEnvelope> matrices, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(matrices);
        token.ThrowIfCancellationRequested();
        if ((uint)skinIndex >= (uint)layout.Source.Skins.Count || !double.IsFinite(optionScale) || optionScale <= 0 ||
            matrices.Count != layout.Source.Skins[skinIndex].JointNodeIndices.Count)
        {
            throw new ArgumentException(
                "Measured rest channels require their original skin palette and positive scale.", nameof(matrices));
        }

        if (matrices.Count is < 1 or > BlendArmatureDestinationPalette.MaximumJoints)
        {
            throw new ArgumentException("Measured rest channels require a bounded nonempty joint palette.",
                nameof(matrices));
        }

        var copy = new BlendMatrixEnvelope[matrices.Count];
        var stored = new IReadOnlyList<double>[matrices.Count];
        for (var joint = 0; joint < copy.Length; joint++)
        {
            token.ThrowIfCancellationRequested();
            var matrix = matrices[joint] ??
                         throw new ArgumentException("A measured rest channel is absent.", nameof(matrices));
            var lanes = new double[16];
            for (var lane = 0; lane < lanes.Length; lane++)
            {
                var value = matrix.Components[lane];
                if (!value.Low.Equals(value.High) || !value.Low.Equals((float)value.Low))
                {
                    throw new ArgumentException("Measured rest channels require exact singleton Float32 lanes.",
                        nameof(matrices));
                }

                lanes[lane] = value.Low;
            }

            copy[joint] = matrix;
            stored[joint] = Array.AsReadOnly(lanes);
        }

        token.ThrowIfCancellationRequested();
        return new BlendArmatureRestChannels(layout, skinIndex, optionScale, copy, stored);
    }

    /// <summary>Rejects reassociation with another source, skin or exact output scale.</summary>
    internal void RequireSource(ModelDocument source, int skinIndex, double optionScale)
    {
        _layout.RequireSource(source);
        if (_skinIndex != skinIndex ||
            BitConverter.DoubleToInt64Bits(_optionScale) != BitConverter.DoubleToInt64Bits(optionScale))
        {
            throw new ArgumentException("Measured rest channels belong to their original skin and exact output scale.",
                nameof(source));
        }
    }

    /// <summary>Rejects another source or destination layout before consuming measured rest evidence.</summary>
    internal void RequireLayout(BlendNativeHierarchyLayout layout)
    {
        if (!ReferenceEquals(_layout, layout))
        {
            throw new ArgumentException("Measured rest channels belong to their exact original hierarchy layout.",
                nameof(layout));
        }
    }

    /// <summary>Checks measured values against the independently admitted full native graph before narrowing true rest.</summary>
    internal void RequireContained(IReadOnlyList<BlendMatrixEnvelope> admitted, CancellationToken token)
    {
        if (admitted.Count != Matrices.Count)
        {
            throw new ArgumentException("Measured rest channels must cover every admitted joint.", nameof(admitted));
        }

        for (var joint = 0; joint < Matrices.Count; joint++)
        {
            token.ThrowIfCancellationRequested();
            for (var lane = 0; lane < 16; lane++)
            {
                var value = Matrices[joint].Components[lane].Low;
                var bound = admitted[joint].Components[lane];
                if (value < bound.Low || value > bound.High)
                {
                    throw new InvalidDataException(
                        $"Measured rest channel joint {joint}, lane {lane} lies outside its admitted native graph.");
                }
            }
        }

        token.ThrowIfCancellationRequested();
    }
}
