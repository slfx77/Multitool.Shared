// SPDX-License-Identifier: 0BSD

using System.Collections.ObjectModel;
using System.Globalization;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Checks stored point and normal bounds for one original vertex and its written counterpart.</summary>
internal static class ModelGltfGranny2VertexEvidence
{
    private static readonly ReadOnlyCollection<double> CompletedMapErrors = Array.AsReadOnly(new double[16]);

    /// <summary>Uses completed destination matrix inputs without charging source-relative map width as target arithmetic.</summary>
    /// <param name="source">Complete unchanged native source normal stores for the current phase.</param>
    /// <param name="influences">The same palette and actual written influence owner used by this vertex.</param>
    /// <param name="local">Completed destination local normal stores, including any generated morph arithmetic.</param>
    /// <param name="output">Source and destination output context for the vertex.</param>
    /// <param name="token">Cancellation for both bounded certificate calls and return.</param>
    /// <returns>One complete certificate with matching ideal/runtime attribution, never mixed fields from two proofs.</returns>
    /// <remarks>
    ///     The completed hull already includes hierarchy, output, inverse binds and blend arithmetic;
    ///     zero additional map errors do not remove any of those costs. Subsequent normal execution is still charged.
    ///     Optional domain refusal or an over-limit result retries the original source-relative proof. Only this
    ///     constant-work normal certificate is inside the refusal catch; source traversal, budgets and factor work
    ///     remain outside. An admitted runtime proof avoids duplicate evaluation, and cancellation always propagates.
    /// </remarks>
    internal static SceneStoredNormalRangeError EncloseStoredNormal(IReadOnlyList<Bound> source,
        SceneSkinPositionInfluences influences, IReadOnlyList<Bound> local, SceneHierarchyOutputTransform output,
        CancellationToken token)
    {
        SceneStoredNormalRangeError? runtimeProof = null;
        if (influences.DestinationRuntimeLinearMap is { } runtime)
        {
            try
            {
                runtimeProof = SceneDirectionTransportCertificate.EncloseStoredNormalRange(source, runtime,
                    CompletedMapErrors, local, output, cancellationToken: token);
            }
            catch (NotSupportedException failure) when (!SceneBoundResourceFailure.IsResourceFailure(failure))
            {
                token.ThrowIfCancellationRequested();
            }
        }

        if (runtimeProof is { MaximumErrorDegrees: <= ModelGltfHierarchyDirections.MaximumDegrees })
        {
            return runtimeProof;
        }

        var original = influences.LinearMap;
        try
        {
            var originalProof = SceneDirectionTransportCertificate.EncloseStoredNormalRange(source, original.Reference,
                original.DestinationErrors, local, output, cancellationToken: token);
            return runtimeProof is not null && runtimeProof.MaximumErrorDegrees < originalProof.MaximumErrorDegrees
                ? runtimeProof
                : originalProof;
        }
        catch (NotSupportedException failure) when (runtimeProof is not null &&
                                                    !SceneBoundResourceFailure.IsResourceFailure(failure))
        {
            token.ThrowIfCancellationRequested();
            return runtimeProof;
        }
    }

    /// <summary>Compares an actual completed rigid source point with destination-only reference/error evidence.</summary>
    internal static double StoredPointDifference(Vector3 source, SceneHierarchyPositionError destination,
        SceneHierarchyOutputTransform output)
    {
        if (!float.IsFinite(source.X) || !float.IsFinite(source.Y) || !float.IsFinite(source.Z))
        {
            throw new NotSupportedException("Static Granny 2 rigid source point is not finite.");
        }

        Span<double> errors = stackalloc double[3];
        double maximum = 0;
        for (var axis = 0; axis < 3; axis++)
        {
            var actual = output.IdealSourceTransform.Components[12 + axis];
            for (var component = 0; component < 3; component++)
            {
                actual += Bound.Exact(source[component]) * output.IdealSourceTransform.Components[component * 4 + axis];
            }

            var difference = (actual - destination.ReferencePosition[axis]).Magnitude();
            errors[axis] = (Bound.Exact(difference) + Bound.Exact(destination.DestinationErrors[axis])).High;
            maximum = Math.Max(maximum, errors[axis]);
        }

        if (!double.IsFinite(maximum))
        {
            throw new NotSupportedException("Static Granny 2 rigid displacement is not finite.");
        }

        if (!(maximum > 0))
        {
            return 0;
        }

        var sum = Bound.Exact(0);
        foreach (var error in errors)
        {
            sum += (Bound.Exact(error) / Bound.Exact(maximum)).Square();
        }

        return (sum.Sqrt() * Bound.Exact(maximum)).High;
    }

    /// <summary>Requires the exact normal storage profile used by the existing ordinary direction certificate.</summary>
    internal static void RequireWrittenNormal(Vector3 original, Vector3 written)
    {
        if (!SameVector(ModelGltfDirectionStorage.Normal(original), written))
        {
            throw new NotSupportedException(
                "An ordinary final normal differs from its certified written normalization.");
        }
    }

    /// <summary>Checks unchanged Float32 vector storage without introducing an equality tolerance or losing signed zero.</summary>
    internal static bool SameVector(Vector3 first, Vector3 last)
    {
        return BitConverter.SingleToInt32Bits(first.X) == BitConverter.SingleToInt32Bits(last.X) &&
               BitConverter.SingleToInt32Bits(first.Y) == BitConverter.SingleToInt32Bits(last.Y) &&
               BitConverter.SingleToInt32Bits(first.Z) == BitConverter.SingleToInt32Bits(last.Z);
    }

    /// <summary>Rejects nonfinite or excessive complete maxima without weakening the writer's fixed allowances.</summary>
    internal static void Require(double error, double limit, string domain)
    {
        if (!double.IsFinite(error) || error > limit)
        {
            throw new NotSupportedException(string.Create(CultureInfo.InvariantCulture,
                $"Static Granny 2 {domain} exceeds its complete allowance: {error:R} > {limit:R}."));
        }
    }
}
