// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Collections.ObjectModel;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Constructs and encloses nine generated NORMAL morph lanes using explicitly supplied linear maps.</summary>
/// <remarks>
///     No source-engine normal policy, normalization or destination palette is inferred here.
///     The caller owns complete source/destination direction certification and aggregate allocation admission.
/// </remarks>
internal static class ModelGltfNormalCorrectionBasis
{
    /// <summary>The complete row-major three-by-three correction basis target count.</summary>
    internal const int TargetCount = 9;

    /// <summary>Reports conservative live target/scratch storage to charge to the caller's existing budget.</summary>
    /// <param name="vertexCount">Complete prepared primitive vertex count.</param>
    /// <returns>Bytes for eighteen retained Vector3 arrays, two reusable scratch arrays and fixed object overhead.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The vertex count is negative.</exception>
    internal static long WorkingBytes(int vertexCount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(vertexCount);
        return checked(240L * vertexCount + 4096);
    }

    /// <summary>Creates exactly nine row-major normal basis targets without replacing any source primitive data.</summary>
    /// <param name="prepared">The immutable primitive containing the actual written base normals.</param>
    /// <param name="chargeBytes">Caller-owned aggregate admission, invoked before proportional allocation.</param>
    /// <param name="token">Cancels before admission, during vertex traversal and before returning targets.</param>
    /// <returns>Immutable targets with n[i] * axis(j) normal deltas and complete zero position deltas.</returns>
    /// <exception cref="ArgumentNullException">The primitive or admission callback is null.</exception>
    /// <exception cref="InvalidDataException">Any base normal, including an unreferenced vertex, is nonfinite.</exception>
    /// <exception cref="NotSupportedException">The primitive derives flat normals instead of carrying a vertex basis.</exception>
    /// <exception cref="OperationCanceledException">Cancellation was requested; no partial target list is returned.</exception>
    /// <remarks>
    ///     The callback's original failures propagate. Charges remain consumed after a failed attempt;
    ///     there is no separate allowance or budget refund here. Existing targets, attributes, indices, positions,
    ///     tangents and metadata are neither modified nor silently copied into replacement geometry.
    /// </remarks>
    internal static IReadOnlyList<SceneMorphTarget> BuildTargets(ScenePrimitive prepared, Action<long> chargeBytes,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(prepared);
        ArgumentNullException.ThrowIfNull(chargeBytes);
        token.ThrowIfCancellationRequested();
        if (prepared.NormalMode != SceneNormalMode.Vertex)
        {
            throw new NotSupportedException("Normal correction requires an explicit vertex-normal basis.");
        }

        chargeBytes(WorkingBytes(prepared.Vertices.Count));
        token.ThrowIfCancellationRequested();
        var positions = new Vector3[prepared.Vertices.Count];
        var normals = new Vector3[prepared.Vertices.Count];
        var targets = new SceneMorphTarget[TargetCount];
        for (var input = 0; input < 3; input++)
        {
            for (var output = 0; output < 3; output++)
            {
                for (var vertex = 0; vertex < normals.Length; vertex++)
                {
                    if ((vertex & 255) == 0)
                    {
                        token.ThrowIfCancellationRequested();
                    }

                    var normal = prepared.Vertices[vertex].Normal;
                    if (!float.IsFinite(normal.X) || !float.IsFinite(normal.Y) || !float.IsFinite(normal.Z))
                    {
                        throw new InvalidDataException(
                            $"Normal correction vertex {vertex} has a nonfinite base normal.");
                    }

                    var value = Vector3.Zero;
                    value[output] = normal[input];
                    normals[vertex] = value;
                }

                token.ThrowIfCancellationRequested();
                targets[input * 3 + output] =
                    new SceneMorphTarget($"normal-correction-{input}-{output}", positions, normals);
            }
        }

        token.ThrowIfCancellationRequested();
        return Array.AsReadOnly(targets);
    }

    /// <summary>Stores row-major C-I weights for C = sourceForward * idealOutputNormal * transpose(destinationLinear).</summary>
    /// <param name="sourcePalette">Explicit source forward-normal map; only its linear three-by-three block is used.</param>
    /// <param name="outputNormalTransform">Explicit ideal output-normal map; use identity when no conversion is required.</param>
    /// <param name="destinationPalette">Actual written destination linear map whose inverse transpose will follow the morph.</param>
    /// <param name="token">Cancels before validation and publication.</param>
    /// <returns>Nine signed finite Float32 weights; no positivity or normalization clamp is applied.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Any matrix component is nonfinite.</exception>
    /// <exception cref="NotSupportedException">A correction weight cannot be represented as finite Float32.</exception>
    /// <exception cref="OperationCanceledException">Cancellation was requested.</exception>
    /// <remarks>
    ///     Composition uses binary64 intermediates and a final Float32 weight store. Its approximation is
    ///     not claimed exact: the caller certifies the resulting written tracks against authoritative source stores.
    ///     Translation and homogeneous components are checked for finiteness but do not enter a normal map.
    /// </remarks>
    internal static float[] Weights(Matrix4x4 sourcePalette, Matrix4x4 outputNormalTransform,
        Matrix4x4 destinationPalette, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        RequireFinite(sourcePalette, nameof(sourcePalette));
        RequireFinite(outputNormalTransform, nameof(outputNormalTransform));
        RequireFinite(destinationPalette, nameof(destinationPalette));
        Span<double> intermediate = stackalloc double[TargetCount];
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                var value = 0d;
                for (var lane = 0; lane < 3; lane++)
                {
                    value += (double)sourcePalette[row, lane] * outputNormalTransform[lane, column];
                }

                intermediate[row * 3 + column] = value;
            }
        }

        var weights = new float[TargetCount];
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                var value = 0d;
                for (var lane = 0; lane < 3; lane++)
                {
                    value += intermediate[row * 3 + lane] * destinationPalette[column, lane];
                }

                var weight = (float)(value - (row == column ? 1 : 0));
                if (!float.IsFinite(weight))
                {
                    throw new NotSupportedException("A normal-correction weight exceeds Float32 range.");
                }

                weights[row * 3 + column] = weight;
            }
        }

        token.ThrowIfCancellationRequested();
        return weights;
    }

    /// <summary>Delegates the actual stored normal accumulation to the shared destination arithmetic certificate.</summary>
    /// <param name="baseNormal">Exact normal actually written in the primitive.</param>
    /// <param name="nineWeights">Complete stored weight boxes.</param>
    /// <param name="token">Cancellation for validation and bounded arithmetic.</param>
    /// <returns>Three unnormalized stored normal boxes.</returns>
    internal static IReadOnlyList<B> EncloseNormal(Vector3 baseNormal, IReadOnlyList<B> nineWeights,
        CancellationToken token)
    {
        return SceneMorphArithmeticCertificate.EncloseNineLaneNormal(baseNormal, nineWeights, token);
    }

    /// <summary>Encloses all nine actual generated linear weight lanes, retaining held endpoints and every crossed segment.</summary>
    /// <param name="track">A generated nine-lane linear track without controller clocks or TBC parameters.</param>
    /// <param name="first">Inclusive finite output-time start.</param>
    /// <param name="last">Inclusive finite output-time end.</param>
    /// <param name="token">Cancels through validation and segment visits and before publication.</param>
    /// <returns>Nine immutable complete destination stored-weight images.</returns>
    /// <exception cref="ArgumentNullException">The track is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The requested window is nonfinite or reversed.</exception>
    /// <exception cref="InvalidDataException">Key, value, target or node domains are invalid.</exception>
    /// <exception cref="NotSupportedException">A track policy or required arithmetic cannot be qualified.</exception>
    /// <exception cref="OperationCanceledException">Cancellation was requested.</exception>
    internal static IReadOnlyList<B> EncloseWeights(SceneMorphTrack track, float first, float last,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(track);
        token.ThrowIfCancellationRequested();
        ValidateWindow(first, last);
        ValidateTrack(track, token);
        return EncloseWeightsCore(track, first, last, token);
    }

    /// <summary>Queries an exact immutable track whose complete key and value domains were already validated by its owner.</summary>
    /// <param name="owner">The validating owner of the exact generated channel.</param>
    /// <param name="first">Inclusive finite output-time start.</param>
    /// <param name="last">Inclusive finite output-time end.</param>
    /// <param name="token">Cancels every query and visited segment, including previously queried windows.</param>
    /// <returns>The same complete stored-weight images as standalone validation followed by enclosure.</returns>
    internal static IReadOnlyList<B> EncloseOwnedWeights(ModelGltfNormalCorrectionTrack owner, float first, float last,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(owner);
        token.ThrowIfCancellationRequested();
        ValidateWindow(first, last);
        return EncloseWeightsCore(owner.Track, first, last, token);
    }

    /// <summary>Rejects a malformed query window before track validation or arithmetic.</summary>
    /// <param name="first">Inclusive output-time start.</param>
    /// <param name="last">Inclusive output-time end.</param>
    /// <exception cref="ArgumentOutOfRangeException">An endpoint is nonfinite or the window is reversed.</exception>
    private static void ValidateWindow(float first, float last)
    {
        if (!float.IsFinite(first) || !float.IsFinite(last) || first > last)
        {
            throw new ArgumentOutOfRangeException(nameof(first));
        }
    }

    /// <summary>Shares unchanged endpoint, adjacency and interpolation arithmetic for validated standalone and owned queries.</summary>
    /// <param name="track">The complete immutable channel whose domain has already been validated.</param>
    /// <param name="first">Inclusive validated output-time start.</param>
    /// <param name="last">Inclusive validated output-time end.</param>
    /// <param name="token">Cancels after binary search, during crossed segments and before publication.</param>
    /// <returns>Nine immutable stored-weight images with identical endpoint bits for either entry path.</returns>
    [SuppressMessage("Sonar", "S1244",
        Justification =
            "Exact stored-key equality and Float32 adjacency select copy-only endpoints; tolerance could omit an actual interior sample.")]
    private static ReadOnlyCollection<B> EncloseWeightsCore(SceneMorphTrack track, float first, float last,
        CancellationToken token)
    {
        var result = new B[TargetCount];
        var initialized = false;
        if (first <= track.Times[0])
        {
            IncludeKey(track, 0, result, ref initialized);
        }

        var firstKey = Math.Max(0, SceneTrsSourceChannels.Upper(track.Times, first) - 1);
        token.ThrowIfCancellationRequested();
        for (var key = firstKey; key + 1 < track.Times.Count && track.Times[key] <= last; key++)
        {
            token.ThrowIfCancellationRequested();
            var start = Math.Max(first, track.Times[key]);
            var stop = Math.Min(last, track.Times[key + 1]);
            if (start > stop)
            {
                continue;
            }

            for (var lane = 0; lane < TargetCount; lane++)
            {
                var a = track.Weights[key * TargetCount + lane];
                var b = track.Weights[(key + 1) * TargetCount + lane];
                B value;
                if (start == stop && start == track.Times[key])
                {
                    value = B.Exact(a);
                }
                else if (start == stop && stop == track.Times[key + 1])
                {
                    value = B.Exact(b);
                }
                else if (MathF.BitIncrement(track.Times[key]) == track.Times[key + 1])
                {
                    value = B.FromBounds(Math.Min(a, b), Math.Max(a, b));
                }
                else
                {
                    value = SceneMorphArithmeticCertificate.EncloseLinearWeight(a, b,
                        track.Times[key], track.Times[key + 1], start, stop, token);
                }

                result[lane] = initialized ? Hull(result[lane], value) : value;
            }

            initialized = true;
        }

        if (last >= track.Times[^1])
        {
            IncludeKey(track, track.Times.Count - 1, result, ref initialized);
        }

        token.ThrowIfCancellationRequested();
        return Array.AsReadOnly(result);
    }

    /// <summary>Checks every generated key/value slot rather than silently omitting malformed distant data.</summary>
    /// <param name="track">The complete retained generated track.</param>
    /// <param name="token">Cancellation during key and value scans.</param>
    /// <exception cref="NotSupportedException">Clock or interpolation semantics are outside this generated profile.</exception>
    /// <exception cref="InvalidDataException">A key, value or identity is invalid.</exception>
    internal static void ValidateTrack(SceneMorphTrack track, CancellationToken token)
    {
        if (track.Interpolation != SceneInterpolation.Linear || track.Clock is not null ||
            track.SourcePolicy is not null ||
            track.TbcParameters is not null || track.TbcEndpoints is not null)
        {
            throw new NotSupportedException(
                "Normal-correction tracks require ordinary linear interpolation without clocks or source policies.");
        }

        if (track.NodeIndex < 0 || track.TargetCount != TargetCount || track.Times.Count == 0 ||
            track.Weights.Count != (long)track.Times.Count * TargetCount)
        {
            throw new InvalidDataException(
                "A normal-correction track has an invalid target, node or key/value domain.");
        }

        for (var key = 0; key < track.Times.Count; key++)
        {
            token.ThrowIfCancellationRequested();
            if (!float.IsFinite(track.Times[key]) || track.Times[key] < 0 ||
                (key > 0 && track.Times[key] <= track.Times[key - 1]))
            {
                throw new InvalidDataException(
                    "Normal-correction keys must be finite, nonnegative and strictly increasing.");
            }

            for (var lane = 0; lane < TargetCount; lane++)
            {
                if (!float.IsFinite(track.Weights[key * TargetCount + lane]))
                {
                    throw new InvalidDataException("A normal-correction weight is nonfinite.");
                }
            }
        }
    }

    /// <summary>Unions one exact held key without treating a stored copy as a fresh arithmetic operation.</summary>
    /// <param name="track">Validated generated track.</param>
    /// <param name="key">Existing key index.</param>
    /// <param name="result">Nine output images.</param>
    /// <param name="initialized">Whether a prior segment/key contributed.</param>
    private static void IncludeKey(SceneMorphTrack track, int key, B[] result, ref bool initialized)
    {
        for (var lane = 0; lane < TargetCount; lane++)
        {
            var value = B.Exact(track.Weights[key * TargetCount + lane]);
            result[lane] = initialized ? Hull(result[lane], value) : value;
        }

        initialized = true;
    }

    /// <summary>Checks a supplied finite map without assuming affine, orthogonal or shared source/destination semantics.</summary>
    /// <param name="matrix">The caller's exact stored matrix.</param>
    /// <param name="name">Invalid-argument identity.</param>
    /// <exception cref="ArgumentOutOfRangeException">Any supplied component is nonfinite.</exception>
    private static void RequireFinite(Matrix4x4 matrix, string name)
    {
        for (var row = 0; row < 4; row++)
        {
            for (var column = 0; column < 4; column++)
            {
                if (!float.IsFinite(matrix[row, column]))
                {
                    throw new ArgumentOutOfRangeException(name);
                }
            }
        }
    }

    /// <summary>Retains all values from two already enclosed time portions.</summary>
    /// <param name="first">One image.</param>
    /// <param name="last">Another image.</param>
    /// <returns>The closed union hull.</returns>
    private static B Hull(B first, B last)
    {
        return B.FromBounds(Math.Min(first.Low, last.Low), Math.Max(first.High, last.High));
    }
}
