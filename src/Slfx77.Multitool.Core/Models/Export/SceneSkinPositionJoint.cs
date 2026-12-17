// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains privately prepared palette references and arithmetic errors for one exact joint identity.</summary>
internal sealed class SceneSkinPositionJoint
{
    /// <summary>Takes ownership of the completed arrays and optional bind-correlation evidence.</summary>
    /// <param name="source">Completed source palette references and errors.</param>
    /// <param name="destination">Completed destination palette references and errors.</param>
    /// <param name="sourceRuntime">Complete actual stored source palette image for the same phase.</param>
    /// <param name="destinationRuntime">Complete actual stored destination palette image for the same phase.</param>
    /// <param name="bindError">Optional position-specific decomposition; null retains the existing proof.</param>
    internal SceneSkinPositionJoint(SceneScalarTaylorNode[] source, SceneScalarTaylorNode[] destination,
        SceneAffineMatrixEnvelope sourceRuntime, SceneAffineMatrixEnvelope destinationRuntime,
        SceneSkinBindError? bindError)
        : this(source, destination, sourceRuntime, destinationRuntime, bindError, null)
    {
    }

    /// <summary>Retains optional direct palette differences in the output comparison space.</summary>
    /// <param name="source">Completed source palette references and errors in document space.</param>
    /// <param name="destination">Completed destination palette references and errors in comparison space.</param>
    /// <param name="sourceRuntime">Actual stored document-space source palette.</param>
    /// <param name="destinationRuntime">Actual stored destination palette.</param>
    /// <param name="bindError">Optional position-specific reference decomposition.</param>
    /// <param name="runtimeComparisonErrors">Sixteen finite direct palette-difference bounds, or null when unavailable.</param>
    /// <exception cref="ArgumentException">Direct evidence has invalid cardinality, magnitude or affine-border entries.</exception>
    internal SceneSkinPositionJoint(SceneScalarTaylorNode[] source, SceneScalarTaylorNode[] destination,
        SceneAffineMatrixEnvelope sourceRuntime, SceneAffineMatrixEnvelope destinationRuntime,
        SceneSkinBindError? bindError,
        double[]? runtimeComparisonErrors)
    {
        if (runtimeComparisonErrors is not null)
        {
            if (runtimeComparisonErrors.Length != 16)
            {
                throw new ArgumentException("Palette comparison requires sixteen component bounds.",
                    nameof(runtimeComparisonErrors));
            }

            for (var lane = 0; lane < runtimeComparisonErrors.Length; lane++)
            {
                if (!double.IsFinite(runtimeComparisonErrors[lane]) || runtimeComparisonErrors[lane] < 0 ||
                    ((lane & 3) == 3 && !runtimeComparisonErrors[lane].Equals(0d)))
                {
                    throw new ArgumentException(
                        "Palette comparison bounds must be finite, nonnegative and zero on the affine border.",
                        nameof(runtimeComparisonErrors));
                }
            }
        }

        Source = source;
        Destination = destination;
        SourceRuntime = sourceRuntime;
        DestinationRuntime = destinationRuntime;
        BindError = bindError;
        RuntimeComparisonErrors = runtimeComparisonErrors is null ? null : Array.AsReadOnly(runtimeComparisonErrors);
    }

    /// <summary>Shares every completed generic array and runtime owner while replacing only optional bind evidence.</summary>
    /// <param name="original">The already admitted immutable generic joint.</param>
    /// <param name="bindError">Qualified additional reference-image evidence for that same joint.</param>
    private SceneSkinPositionJoint(SceneSkinPositionJoint original, SceneSkinBindError bindError)
    {
        Source = original.Source;
        Destination = original.Destination;
        SourceRuntime = original.SourceRuntime;
        DestinationRuntime = original.DestinationRuntime;
        RuntimeComparisonErrors = original.RuntimeComparisonErrors;
        BindError = bindError;
    }

    /// <summary>Source inverse-bind times document-world palette, including binary32 palette evaluation.</summary>
    internal SceneScalarTaylorNode[] Source { get; }

    /// <summary>Destination inverse-bind times output-world palette, relative to the same ideal source hierarchy.</summary>
    internal SceneScalarTaylorNode[] Destination { get; }

    /// <summary>Actual stored source palette image, retaining asymmetry independently from the ideal reference.</summary>
    internal SceneAffineMatrixEnvelope SourceRuntime { get; }

    /// <summary>Actual stored destination palette image, including its executed output root.</summary>
    internal SceneAffineMatrixEnvelope DestinationRuntime { get; }

    /// <summary>
    ///     Optional direct destination minus ideally post-transformed source bounds, including independent palette
    ///     arithmetic.
    /// </summary>
    internal IReadOnlyList<double>? RuntimeComparisonErrors { get; }

    /// <summary>Optional inherited-world and palette-rounding decomposition for position error only.</summary>
    internal SceneSkinBindError? BindError { get; }

    /// <summary>Retains every original generic owner in an immutable optional-evidence variant.</summary>
    /// <param name="bindError">Additional qualified bind evidence, with unchanged original arithmetic arrays.</param>
    /// <returns>A new joint sharing the admitted generic proof.</returns>
    internal SceneSkinPositionJoint WithBindError(SceneSkinBindError bindError)
    {
        return new SceneSkinPositionJoint(this, bindError);
    }
}
