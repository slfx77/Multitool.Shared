// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains complete all-influence linear-map evidence without claiming inverse, direction or angular fidelity.</summary>
/// <remarks>
///     Only the top-left three-by-three lanes describe the blended map. Translation is structurally zero and
///     the affine border is structurally identity; neither represents a normalized homogeneous skin sum. Source palette
///     components and weights are Float32, their products and ordered sum are binary64 with no final Float32 map store.
///     Destination weighted-map arithmetic uses the declared binary32 profile. Source direction evaluation may round
///     before output conversion: consumers must preserve that order rather than infer it from transformed map evidence.
/// </remarks>
public sealed class SceneSkinLinearMapEvidence
{
    /// <summary>Retains completed private arrays and immutable map envelopes after finite checks.</summary>
    internal SceneSkinLinearMapEvidence(SceneAffineMatrixEnvelope sourceDocumentReference,
        double[] sourceDocumentErrors,
        SceneAffineMatrixEnvelope reference, double[] sourceErrors, double[] destinationErrors)
    {
        SourceDocumentReference = sourceDocumentReference;
        SourceDocumentErrors = Array.AsReadOnly(sourceDocumentErrors);
        Reference = reference;
        SourceArithmeticErrors = Array.AsReadOnly(sourceErrors);
        DestinationErrors = Array.AsReadOnly(destinationErrors);
    }

    /// <summary>Common exact-real weighted source linear map before coordinate conversion.</summary>
    public SceneAffineMatrixEnvelope SourceDocumentReference { get; }

    /// <summary>Source palette and ordered binary64 weighted-map errors before output conversion.</summary>
    public IReadOnlyList<double> SourceDocumentErrors { get; }

    /// <summary>Common exact-real weighted source linear map followed by the ideal output transform.</summary>
    public SceneAffineMatrixEnvelope Reference { get; }

    /// <summary>Source weighted-map errors after ideal output amplification, with no extra source runtime multiplication.</summary>
    public IReadOnlyList<double> SourceArithmeticErrors { get; }

    /// <summary>Destination hierarchy, palette, changed-weight and binary32 weighted-map errors against Reference.</summary>
    public IReadOnlyList<double> DestinationErrors { get; }
}
