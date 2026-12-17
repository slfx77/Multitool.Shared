// SPDX-License-Identifier: 0BSD

using System.Numerics;
using SharpGLTF.Transforms;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

#pragma warning disable S1244 // Exact matrix representation and cardinal constants are structural admission conditions.

namespace Slfx77.Multitool.Media.Models;

/// <summary>Connects stored rest nodes and coordinate roots to the existing hierarchy arithmetic certificate.</summary>
/// <remarks>
///     Source rest is the exact LocalTransform captured by SceneNode and restored by ScenePoseEvaluator, including
///     any earlier authored-TRS construction. Destination TRS construction uses the pinned SharpGLTF/.NET 10 profile.
///     A matrix-only destination uses Node.LocalMatrix's retained matrix branch, without a later TRS decomposition.
///     The maintained rest-matrix.1 patch retains that branch in GetLocalTransform when the selected clip has no TRS
///     channels for the node. An actually animated matrix requires the corresponding separate animation certificate.
///     The methods use constant work/storage and do not certify geometry, animation, hierarchy products or publication.
/// </remarks>
internal static class ModelGltfHierarchyLocals
{
    /// <summary>Certifies the actual stored rest source against its unchanged matrix or explicit destination TRS factors.</summary>
    /// <param name="node">The original immutable node, before helper and coordinate-parent insertion.</param>
    /// <param name="recipe">An admitted two-factor replacement, or null to retain the original representation.</param>
    /// <param name="parent">Original parent identity, not an appended helper index.</param>
    /// <param name="token">Cancels before preparation and before publication.</param>
    /// <returns>A complete local contract; factor multiplication remains the hierarchy certificate's responsibility.</returns>
    /// <exception cref="NotSupportedException">
    ///     A finite affine source, standard matrix representation or qualified TRS bound
    ///     is unavailable.
    /// </exception>
    internal static SceneHierarchyConversionNode Rest(SceneNode node, ModelGltfAffineNode? recipe, int? parent,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(node);
        token.ThrowIfCancellationRequested();
        RequireAffine(node.LocalTransform);
        var source = SceneAffineMatrixEnvelope.FromMatrix(node.LocalTransform);
        SceneAffineMatrixEnvelope[] factors;
        double[] errors;
        if (recipe is not null)
        {
            var child = Factor(recipe.Child);
            var helper = Factor(recipe.Parent);
            factors = [child, helper];
            errors = ProductDifference(child, helper, source);
        }
        else if (node.LocalTrs is { } trs)
        {
            var destination = Factor(trs);
            factors = [destination];
            errors = Difference(destination, source);
        }
        else
        {
            RequireStoredMatrix(node.LocalTransform);
            // SceneGltfBuilder writes exact Float32 JSON matrix components; SharpGLTF's matrix representation
            // copies the twelve nonconstant components and reconstructs the exact affine border without arithmetic.
            factors = [source];
            errors = new double[16];
        }

        token.ThrowIfCancellationRequested();
        return new SceneHierarchyConversionNode(parent, source, errors, factors, node.WorldComposition);
    }

    /// <summary>Separates ideal declared-unit scaling from the exact stored cardinal coordinate parent.</summary>
    /// <param name="coordinates">The same supported coordinate plan passed to ModelGltfCoordinates.Apply.</param>
    /// <param name="token">Cancels before interpretation and before publishing the immutable evidence.</param>
    /// <returns>Ideal source post-transform, actual retained-matrix root and complete per-component storage bounds.</returns>
    /// <exception cref="NotSupportedException">
    ///     The root is unsupported, noncardinal, unrepresentable or not retained by the
    ///     standard builder.
    /// </exception>
    /// <remarks>
    ///     Unknown units/basis retain the coordinate plan's disclosed arithmetic assumptions; no physical-unit
    ///     evidence is invented. Double multiplication and final Float32 factor storage are included by enclosing the
    ///     exact-real product of the declared binary64 unit scalar and output multiplier.
    /// </remarks>
    internal static SceneHierarchyOutputTransform Output(ModelGltfCoordinateResult coordinates, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(coordinates);
        token.ThrowIfCancellationRequested();
        if (!coordinates.IsSupported || coordinates.RoundedFactor is not { } scale ||
            !float.IsFinite(scale) || !(scale > 0))
        {
            throw new NotSupportedException("The coordinate plan has no supported finite stored root.");
        }

        var root = coordinates.RootTransform;
        RequireAffine(root);
        RequireStoredMatrix(root);
        if (root.Translation != Vector3.Zero)
        {
            throw new NotSupportedException(
                "A coordinate root must contain only cardinal orientation and uniform scale.");
        }

        var meters = coordinates.SourceUnits?.MetersPerUnit ?? 1;
        if (!double.IsFinite(meters) || !(meters > 0) ||
            !double.IsFinite(coordinates.InputScale) || !(coordinates.InputScale > 0))
        {
            throw new NotSupportedException("The coordinate root's declared scale is not positive and finite.");
        }

        // A unit factor preserves the other binary64 value exactly.
        var requested = meters == 1 || coordinates.InputScale == 1
            ? Bound.Exact(meters * coordinates.InputScale)
            : Bound.Exact(meters) * Bound.Exact(coordinates.InputScale);
        if (!double.IsFinite(requested.Low) || !double.IsFinite(requested.High))
        {
            throw new NotSupportedException("The ideal coordinate scale cannot be enclosed finitely.");
        }

        var ideal = new Bound[16];
        var errors = new double[16];
        Span<int> columns = stackalloc int[3];
        columns.Clear();
        for (var row = 0; row < 3; row++)
        {
            var occupied = 0;
            for (var column = 0; column < 3; column++)
            {
                var value = root[row, column];
                if (value == 0)
                {
                    continue;
                }

                if (Math.Abs(value) != scale)
                {
                    throw new NotSupportedException("The stored coordinate root is not a scaled signed permutation.");
                }

                occupied++;
                columns[column]++;
                var lane = row * 4 + column;
                var component = value > 0 ? requested : Bound.FromBounds(-requested.High, -requested.Low);
                ideal[lane] = component;
                errors[lane] = component.Low == value && component.High == value
                    ? 0
                    : (Bound.Exact(value) - component).Magnitude();
            }

            if (occupied != 1)
            {
                throw new NotSupportedException("The coordinate root does not have exactly one cardinal axis per row.");
            }
        }

        foreach (var occupied in columns)
        {
            if (occupied != 1)
            {
                throw new NotSupportedException(
                    "The coordinate root does not have exactly one cardinal axis per column.");
            }
        }

        ideal[15] = Bound.Exact(1);
        token.ThrowIfCancellationRequested();
        return new SceneHierarchyOutputTransform(new SceneAffineMatrixEnvelope(ideal),
            SceneAffineMatrixEnvelope.FromMatrix(root), errors);
    }

    /// <summary>Reuses ideal static factor enclosures and the qualified held-TRS runtime construction bound.</summary>
    /// <param name="trs">Exact stored TRS components, including negative or zero scales.</param>
    /// <returns>Actual destination local matrix enclosures with exact affine border.</returns>
    private static SceneAffineMatrixEnvelope Factor(SceneTrs trs)
    {
        var identity = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
        var endpoint = new ModelGltfAnimatedAffineEndpoint(0, trs, identity, [], 0);
        if (!ModelGltfAnimatedAffineCertificate.TryBound(endpoint, endpoint, true, out _, out var ideal, out _))
        {
            throw new NotSupportedException("The stored rest TRS has no finite ideal matrix enclosure.");
        }

        var errors = ModelGltfTrsDestinationArithmetic.FactorErrors(trs, trs, false, 0);
        for (var lane = 0; lane < ideal.Length; lane++)
        {
            if (errors[lane] > 0)
            {
                ideal[lane] += Bound.Around(0, errors[lane]);
            }

            if (!double.IsFinite(ideal[lane].Low) || !double.IsFinite(ideal[lane].High) ||
                ideal[lane].Magnitude() > float.MaxValue)
            {
                throw new NotSupportedException("The destination rest matrix may leave finite binary32.");
            }
        }

        // Symmetric bounds around ideal normalized factors lose the stored images' asymmetry.
        // Preserve raw held images only when sanitation is independently proved; the original finite
        // checks above still govern admission. Both ranges enclose the same executed destination.
        if (ModelGltfHeldTrsDestinationArithmetic.TryImages(trs, out var stored))
        {
            var intersection = new Bound[16];
            for (var lane = 0; lane < ideal.Length; lane++)
            {
                var low = Math.Max(ideal[lane].Low, stored[lane].Low);
                var high = Math.Min(ideal[lane].High, stored[lane].High);
                if (low > high)
                {
                    return new SceneAffineMatrixEnvelope(ideal);
                }

                intersection[lane] = Bound.FromBounds(low, high);
            }

            return new SceneAffineMatrixEnvelope(intersection);
        }

        return new SceneAffineMatrixEnvelope(ideal);
    }

    /// <summary>Bounds every nonconstant local component without normalizing or recomputing the stored source rest.</summary>
    /// <param name="actual">Actual destination factor envelope.</param>
    /// <param name="source">Stored source local.</param>
    /// <returns>Sixteen finite local component differences, with exact zero on the affine border.</returns>
    /// <exception cref="NotSupportedException">A component difference cannot be enclosed finitely.</exception>
    private static double[] Difference(SceneAffineMatrixEnvelope actual, SceneAffineMatrixEnvelope source)
    {
        var errors = new double[16];
        for (var lane = 0; lane < 16; lane++)
        {
            if ((lane & 3) == 3)
            {
                continue;
            }

            var error = (actual.Components[lane] - source.Components[lane]).Magnitude();
            if (!double.IsFinite(error))
            {
                throw new NotSupportedException("The rest local-component error is not finite.");
            }

            errors[lane] = error;
        }

        return errors;
    }

    /// <summary>Bounds the exact factor product against source rest; executed hierarchy multiplication is charged later.</summary>
    /// <param name="child">Actual child factor.</param>
    /// <param name="parent">Actual helper factor.</param>
    /// <param name="source">The original stored affine matrix.</param>
    /// <returns>Sixteen finite reconstruction and local-runtime bounds, with exact zero on the affine border.</returns>
    /// <exception cref="NotSupportedException">A factor-product component difference cannot be enclosed finitely.</exception>
    private static double[] ProductDifference(SceneAffineMatrixEnvelope child, SceneAffineMatrixEnvelope parent,
        SceneAffineMatrixEnvelope source)
    {
        var errors = new double[16];
        for (var row = 0; row < 4; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                var value = Bound.Exact(0);
                for (var inner = 0; inner < 4; inner++)
                {
                    value += child.Components[row * 4 + inner] * parent.Components[inner * 4 + column];
                }

                var lane = row * 4 + column;
                var error = (value - source.Components[lane]).Magnitude();
                if (!double.IsFinite(error))
                {
                    throw new NotSupportedException("The rest factor-product error is not finite.");
                }

                errors[lane] = error;
            }
        }

        return errors;
    }

    /// <summary>Rejects matrices outside the exact finite affine domain before constructing an envelope.</summary>
    /// <param name="matrix">The original or generated matrix.</param>
    private static void RequireAffine(Matrix4x4 matrix)
    {
        if (!SceneAffineTransform.IsFiniteAffine(matrix))
        {
            throw new NotSupportedException("Hierarchy local evidence requires an exactly affine finite matrix.");
        }
    }

    /// <summary>Mirrors only the builder's representation admission, never substituting an identity viewer sidecar.</summary>
    /// <param name="matrix">Matrix that must be emitted through the standard retained matrix field.</param>
    private static void RequireStoredMatrix(Matrix4x4 matrix)
    {
        if (matrix != Matrix4x4.Identity &&
            !Matrix4x4Factory.IsValid(matrix, Matrix4x4Factory.MatrixCheck.LocalTransform))
        {
            throw new NotSupportedException(
                "The standard builder requires a separately certified affine replacement for this matrix.");
        }
    }
}
#pragma warning restore S1244
