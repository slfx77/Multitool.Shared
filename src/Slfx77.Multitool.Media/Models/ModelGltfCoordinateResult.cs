// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Retains a coordinate-conversion decision without retaining source geometry or hierarchy.</summary>
internal sealed class ModelGltfCoordinateResult
{
    /// <summary>Freezes original declarations, the requested scale, the output matrix, and explicit conversion evidence.</summary>
    /// <param name="units">The original unit declaration, including null or unknown provenance.</param>
    /// <param name="basis">The original basis declaration, including reader normalization provenance.</param>
    /// <param name="inputScale">The caller's positive finite multiplier of meter units.</param>
    /// <param name="requestedFactor">The exact double product of source units and the caller's multiplier.</param>
    /// <param name="roundedFactor">The finite positive float32 output factor, or null when unrepresentable.</param>
    /// <param name="rootTransform">The row-vector coordinate parent matrix; unsupported results must not apply it.</param>
    /// <param name="unitsEstablished">Whether source units have declared non-unknown provenance.</param>
    /// <param name="basisEstablished">Whether axes, handedness, and their provenance establish the orientation.</param>
    /// <param name="limitationCode">An invariant unsupported-conversion code, or null when applicable.</param>
    /// <param name="description">The concrete handling or reason conversion is unsupported.</param>
    /// <param name="fidelity">Independent bounded unit and basis feature classifications.</param>
    internal ModelGltfCoordinateResult(SceneUnits? units, SceneSourceBasis? basis, double inputScale,
        double requestedFactor, float? roundedFactor, Matrix4x4 rootTransform, bool unitsEstablished,
        bool basisEstablished, string? limitationCode, string description, IEnumerable<ModelFidelityRow> fidelity)
    {
        SourceUnits = units;
        SourceBasis = basis;
        InputScale = inputScale;
        RequestedFactor = requestedFactor;
        RoundedFactor = roundedFactor;
        RootTransform = rootTransform;
        UnitsEstablished = unitsEstablished;
        BasisEstablished = basisEstablished;
        LimitationCode = limitationCode;
        Description = description;
        Fidelity = Array.AsReadOnly(fidelity.ToArray());
    }

    /// <summary>The original immutable units for provenance and output metadata.</summary>
    internal SceneUnits? SourceUnits { get; }

    /// <summary>The original immutable axes for provenance and output metadata.</summary>
    internal SceneSourceBasis? SourceBasis { get; }

    /// <summary>The caller's exact multiplier in meter space.</summary>
    internal double InputScale { get; }

    /// <summary>The source factor times the requested multiplier, before float32 conversion.</summary>
    internal double RequestedFactor { get; }

    /// <summary>The positive float32 factor actually used, or null if it cannot be represented.</summary>
    internal float? RoundedFactor { get; }

    /// <summary>The exact cardinal orientation and float32 uniform scale applied to coordinate parent nodes.</summary>
    internal Matrix4x4 RootTransform { get; }

    /// <summary>Whether the declaration establishes source unit interpretation rather than an unknown arithmetic fallback.</summary>
    internal bool UnitsEstablished { get; }

    /// <summary>Whether axes, handedness, and provenance establish source orientation.</summary>
    internal bool BasisEstablished { get; }

    /// <summary>Whether applying the planned matrix is supported; false is never permission to apply identity.</summary>
    internal bool IsSupported => LimitationCode is null;

    /// <summary>The explicit unsupported-conversion identity, or null when supported.</summary>
    internal string? LimitationCode { get; }

    /// <summary>The concrete conversion policy or unsupported behavior.</summary>
    internal string Description { get; }

    /// <summary>Unit and basis classifications with unknown assumptions kept distinct from exact orientation evidence.</summary>
    internal IReadOnlyList<ModelFidelityRow> Fidelity { get; }
}
