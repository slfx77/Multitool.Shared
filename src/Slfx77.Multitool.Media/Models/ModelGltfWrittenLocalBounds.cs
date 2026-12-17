// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Encloses an actual written ordinary node's local runtime without asserting source-conversion correspondence.</summary>
/// <remarks>
///     Reuses the pinned SharpGLTF/.NET 10 Float32 TRS profile and retained static-matrix representation.
///     The supplied tracks are the actual emitted LINEAR or STEP payloads, not source curves awaiting conversion.
///     Only destination factor ranges are returned; source reference matrices and comparison errors are discarded.
///     Input collections must remain stable for the call, and the caller owns their association with the written node.
/// </remarks>
internal sealed class ModelGltfWrittenLocalBounds
{
    private const int MaximumTrackKeys = 65_536;
    private const int MaximumTotalKeys = 1_048_576;
    private readonly SceneNode _node;
    private readonly SceneAffineMatrixEnvelope? _rest;
    private readonly SceneTransformTrack[] _tracks;

    /// <summary>Retains privately grouped immutable channels and an optional completed time-independent local.</summary>
    private ModelGltfWrittenLocalBounds(SceneNode node, SceneTransformTrack[] tracks, SceneAffineMatrixEnvelope? rest)
    {
        _node = node;
        _tracks = tracks;
        _rest = rest;
    }

    /// <summary>Encloses the written local matrix over an inclusive finite stored-Float32 playback window.</summary>
    /// <param name="node">The actual ordinary written node, with its retained matrix or authored TRS rest.</param>
    /// <param name="tracks">
    ///     Zero through three actual emitted keyed channels, with one shared node index and unique T/R/S
    ///     properties.
    /// </param>
    /// <param name="first">Finite nonnegative inclusive playback start.</param>
    /// <param name="last">Finite inclusive playback end, at least the start.</param>
    /// <param name="token">Cancels admission, key traversal, existing enclosure work and final publication.</param>
    /// <returns>The sole actual destination factor envelope from the existing local runtime proof.</returns>
    /// <exception cref="ArgumentNullException">The node or track list is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The playback window is nonfinite, negative or reversed.</exception>
    /// <exception cref="ArgumentException">
    ///     A track is null or channel identities, keys, values or rest components are
    ///     malformed.
    /// </exception>
    /// <exception cref="NotSupportedException">
    ///     The node, channel policy, key budget, factor layout or finite arithmetic
    ///     profile is unsupported.
    /// </exception>
    /// <exception cref="OperationCanceledException">No envelope is published after cancellation.</exception>
    /// <remarks>
    ///     At most 65,536 keys per track and 1,048,576 total keys are admitted before proportional work.
    ///     For K admitted keys, validation is O(K), and the reused bounded partition/enclosure costs O(K log K)
    ///     time and O(K) working storage with fixed per-branch arithmetic. Existing endpoint holds and quaternion
    ///     sanitation remain unchanged. This provides no bound against an original source, hierarchy or deformation.
    /// </remarks>
    internal static SceneAffineMatrixEnvelope Enclose(SceneNode node, IReadOnlyList<SceneTransformTrack> tracks,
        float first, float last, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(tracks);
        if (!float.IsFinite(first) || first < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(first));
        }

        if (!float.IsFinite(last) || last < first)
        {
            throw new ArgumentOutOfRangeException(nameof(last));
        }

        return Prepare(node, tracks, token).Enclose(first, last, token);
    }

    /// <summary>Evaluates a new time window using admitted original channel owners without rescanning unchanged keys.</summary>
    /// <param name="first">Finite nonnegative inclusive stored output time.</param>
    /// <param name="last">Inclusive output end.</param>
    /// <param name="token">Cancels each query and all time-dependent arithmetic.</param>
    /// <returns>The same actual destination envelope as fresh preparation over this window.</returns>
    internal SceneAffineMatrixEnvelope Enclose(float first, float last, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!float.IsFinite(first) || first < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(first));
        }

        if (!float.IsFinite(last) || last < first)
        {
            throw new ArgumentOutOfRangeException(nameof(last));
        }

        var result = _rest ?? ModelGltfHierarchyTrsLocals.EncloseDestination(_node, _tracks, first, last, token);
        token.ThrowIfCancellationRequested();
        return result;
    }

    /// <summary>Retains optional same-time derivatives after this local's complete ordinary proof has succeeded.</summary>
    /// <param name="first">Inclusive stored output start.</param>
    /// <param name="last">Inclusive stored output end.</param>
    /// <param name="token">Cancels the bounded stable-branch evaluation.</param>
    /// <returns>Motion for the exact admitted node and channels, or null across unsupported branches.</returns>
    internal SceneTrsLocalMotion? EncloseMotion(float first, float last, CancellationToken token)
    {
        return _rest is null
            ? SceneTrsLocalMotion.TryCreate(_node, _tracks, first, last, token)
            : SceneTrsLocalMotion.CreateConstant(_rest, first, last, token);
    }

    /// <summary>Validates immutable written key payloads once and retains only owned grouping metadata.</summary>
    /// <param name="node">Exact final ordinary node.</param>
    /// <param name="tracks">Actual emitted immutable channels.</param>
    /// <param name="token">Cancels complete admission and any static local evaluation.</param>
    /// <returns>A reusable local owner; caller mutations of the grouping list cannot replace its channels.</returns>
    internal static ModelGltfWrittenLocalBounds Prepare(SceneNode node, IReadOnlyList<SceneTransformTrack> tracks,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(tracks);
        RequireOrdinaryNode(node);
        Preflight(tracks, token);
        if (tracks.Count != 0 && node.LocalTrs is null)
        {
            throw new NotSupportedException("An animated written node requires its authored TRS rest.");
        }

        foreach (var track in tracks)
        {
            ValidateKeys(track, token);
        }

        SceneAffineMatrixEnvelope? rest = null;
        if (tracks.Count == 0)
        {
            var factors = ModelGltfHierarchyLocals.Rest(node, null, null, token).DestinationFactors;
            if (factors.Count != 1)
            {
                throw new NotSupportedException("A written ordinary local requires one actual destination factor.");
            }

            rest = factors[0];
        }

        token.ThrowIfCancellationRequested();
        return new ModelGltfWrittenLocalBounds(node, tracks.ToArray(), rest);
    }

    /// <summary>Rejects nonordinary execution and validates authored rest components without decomposing a matrix node.</summary>
    /// <param name="node">The actual written node whose local representation is retained.</param>
    private static void RequireOrdinaryNode(SceneNode node)
    {
        if (node.WorldComposition != SceneWorldComposition.Standard ||
            node.Granny2Transform is not null || node.RigidSkinBinding is not null ||
            node.Billboard is not null || node.Presentation is not null)
        {
            throw new NotSupportedException(
                "Written local bounds require standard composition without native frames, rigid bindings or presentation transforms.");
        }

        if (node.LocalTrs is not { } rest)
        {
            return;
        }

        if (!float.IsFinite(rest.Translation.X) || !float.IsFinite(rest.Translation.Y) ||
            !float.IsFinite(rest.Translation.Z) ||
            !float.IsFinite(rest.Scale.X) || !float.IsFinite(rest.Scale.Y) || !float.IsFinite(rest.Scale.Z))
        {
            throw new ArgumentException("Written rest translation and scale must be finite.", nameof(node));
        }

        RequireRotation(rest.Rotation);
    }

    /// <summary>Admits fixed channel metadata and complete key budgets before traversing any numeric payload.</summary>
    /// <param name="tracks">Borrowed immutable written channels for one node.</param>
    /// <param name="token">Cancels each of the at most three channel admissions.</param>
    private static void Preflight(IReadOnlyList<SceneTransformTrack> tracks, CancellationToken token)
    {
        if (tracks.Count > 3)
        {
            throw new NotSupportedException("A written node permits only one translation, rotation and scale channel.");
        }

        var properties = 0;
        var nodeIndex = -1;
        long totalKeys = 0;
        foreach (var track in tracks)
        {
            token.ThrowIfCancellationRequested();
            if (track is null)
            {
                throw new ArgumentException("A written transform track is null.", nameof(tracks));
            }

            var property = track.Property switch
            {
                SceneTransformProperty.Translation => 1,
                SceneTransformProperty.Rotation => 2,
                SceneTransformProperty.Scale => 4,
                _ => throw new ArgumentException("A written transform property is unknown.", nameof(tracks))
            };
            if ((properties & property) != 0)
            {
                throw new ArgumentException("A written node repeats a transform property.", nameof(tracks));
            }

            properties |= property;
            if (track.NodeIndex < 0 || (nodeIndex >= 0 && track.NodeIndex != nodeIndex))
            {
                throw new ArgumentException("Written local channels must name one nonnegative node index.",
                    nameof(tracks));
            }

            nodeIndex = track.NodeIndex;
            if (track.State != SceneAnimationChannelState.Keyed ||
                track.Interpolation is not (SceneInterpolation.Linear or SceneInterpolation.Step) ||
                track.Clock is not null || track.Spline is not null || track.GrannyCurve is not null ||
                track.TbcParameters is not null || track.TbcEndpoints is not null ||
                track.GamebryoSquadPolicy is not null)
            {
                throw new NotSupportedException(
                    "Written local bounds require emitted keyed LINEAR or STEP channels without source clocks or curve policies.");
            }

            totalKeys += track.Times.Count;
            if (track.Times.Count > MaximumTrackKeys || totalKeys > MaximumTotalKeys)
            {
                throw new NotSupportedException("Written local keys exceed the bounded hierarchy proof budget.");
            }

            var width = track.Property == SceneTransformProperty.Rotation ? 4 : 3;
            if (track.Times.Count == 0 || track.Values.Count != (long)track.Times.Count * width)
            {
                throw new ArgumentException("Written transform values require one complete vector per key.",
                    nameof(tracks));
            }
        }
    }

    /// <summary>Checks complete ordinary key payloads without normalizing, copying or resampling written values.</summary>
    /// <param name="track">A metadata- and budget-admitted keyed LINEAR or STEP channel.</param>
    /// <param name="token">Cancels every bounded key check.</param>
    private static void ValidateKeys(SceneTransformTrack track, CancellationToken token)
    {
        var width = track.Property == SceneTransformProperty.Rotation ? 4 : 3;
        for (var key = 0; key < track.Times.Count; key++)
        {
            token.ThrowIfCancellationRequested();
            var time = track.Times[key];
            if (!float.IsFinite(time) || time < 0 || (key > 0 && time <= track.Times[key - 1]))
            {
                throw new ArgumentException("Written key times must be finite, nonnegative and strictly increasing.",
                    nameof(track));
            }

            var offset = key * width;
            for (var lane = 0; lane < width; lane++)
            {
                if (!float.IsFinite(track.Values[offset + lane]))
                {
                    throw new ArgumentException("Written transform key components must be finite.", nameof(track));
                }
            }

            if (width == 4)
            {
                RequireRotation(new Quaternion(track.Values[offset], track.Values[offset + 1],
                    track.Values[offset + 2], track.Values[offset + 3]));
            }
        }
    }

    /// <summary>Retains the existing ordinary scene quaternion admission without changing written component bits.</summary>
    /// <param name="rotation">An authored rest or stored quaternion key under the ordinary unit-rotation contract.</param>
    /// <remarks>
    ///     Matches SceneAnimationValidation's finite components and 0.0001 squared-length tolerance;
    ///     that internal Core validator is not exposed to the Media assembly. Runtime sanitation remains in the reused proof.
    /// </remarks>
    private static void RequireRotation(Quaternion rotation)
    {
        if (!float.IsFinite(rotation.X) || !float.IsFinite(rotation.Y) ||
            !float.IsFinite(rotation.Z) || !float.IsFinite(rotation.W) ||
            !(MathF.Abs(rotation.LengthSquared() - 1) <= .0001f))
        {
            throw new ArgumentException(
                "Written rotations require finite unit quaternions within 0.0001 squared-length tolerance.",
                nameof(rotation));
        }
    }
}
