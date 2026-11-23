// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Separates an ideal source output transform from the actual destination root evaluated before its descendants.</summary>
/// <remarks>
///     Source document-world arithmetic completes before ideal postmultiplication; this is not a synthetic source parent.
///     The destination root is an actual finite Float32 matrix envelope, including its storage and evaluation behavior.
///     Root errors must prove actual destination root minus ideal source transform, component by component, throughout the
///     common parameter window. For an importer that decomposes a matrix into object TRS, serialized matrix bits alone
///     are not this proof: the supplied envelope and errors must also include decomposition and reconstruction.
///     The hierarchy certificate trusts this local claim and separately charges executed destination matrix products.
/// </remarks>
public sealed class SceneHierarchyOutputTransform
{
    /// <summary>Retains immutable ideal/actual envelopes and copies complete finite root-conversion error evidence.</summary>
    /// <param name="idealSourceTransform">The affine transform applied exactly after source document-world composition.</param>
    /// <param name="actualDestinationRoot">The actual stored/evaluated root, before descendant hierarchy products.</param>
    /// <param name="maximumRootComponentErrors">Sixteen nonnegative absolute bounds; affine-border errors must be zero.</param>
    /// <exception cref="ArgumentNullException">An envelope or error list is null.</exception>
    /// <exception cref="ArgumentException">The error count or affine-border error is invalid.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A component error is negative or nonfinite.</exception>
    public SceneHierarchyOutputTransform(SceneAffineMatrixEnvelope idealSourceTransform,
        SceneAffineMatrixEnvelope actualDestinationRoot, IReadOnlyList<double> maximumRootComponentErrors)
    {
        ArgumentNullException.ThrowIfNull(idealSourceTransform);
        ArgumentNullException.ThrowIfNull(actualDestinationRoot);
        ArgumentNullException.ThrowIfNull(maximumRootComponentErrors);
        if (maximumRootComponentErrors.Count != 16)
        {
            throw new ArgumentException("Output-root conversion requires sixteen component error bounds.",
                nameof(maximumRootComponentErrors));
        }

        var errors = new double[16];
        for (var index = 0; index < errors.Length; index++)
        {
            var error = maximumRootComponentErrors[index];
            if (!double.IsFinite(error) || error < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maximumRootComponentErrors),
                    "Root errors must be finite and nonnegative.");
            }

            if ((index & 3) == 3 && error > 0)
            {
                throw new ArgumentException("An affine output root requires exact structural-border errors.",
                    nameof(maximumRootComponentErrors));
            }

            errors[index] = error;
        }

        IdealSourceTransform = idealSourceTransform;
        ActualDestinationRoot = actualDestinationRoot;
        MaximumRootComponentErrors = Array.AsReadOnly(errors);
    }

    /// <summary>
    ///     The ideal transform postmultiplied after native document-world arithmetic; it creates no source hierarchy
    ///     edge.
    /// </summary>
    public SceneAffineMatrixEnvelope IdealSourceTransform { get; }

    /// <summary>The actual destination-root matrix envelope before any descendant matrix products.</summary>
    public SceneAffineMatrixEnvelope ActualDestinationRoot { get; }

    /// <summary>Immutable absolute actual-root-versus-ideal errors, before their descendant amplification.</summary>
    public IReadOnlyList<double> MaximumRootComponentErrors { get; }
}
