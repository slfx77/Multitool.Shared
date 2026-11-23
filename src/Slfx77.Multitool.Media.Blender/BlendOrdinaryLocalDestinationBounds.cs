// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Retains actual ordinary Blender component inputs independently of source sampling and fidelity.</summary>
/// <remarks>
///     The caller supplies the exact native LINEAR/STEP buffers emitted by the importer and admits their
///     original channel policies. An input cubic converted to chords is not permission to replace an ordinary channel.
///     Authored TRS uses its original components and identity child residual in import_model.py _node_local. This
///     owner describes an ordinary object with default delta transforms, quaternion rotation mode, one full-influence
///     action and no constraints. Parent topology and any inherited residual remain the hierarchy caller's obligation.
/// </remarks>
internal sealed class BlendOrdinaryLocalDestinationBounds
{
    private static readonly SceneAffineMatrixEnvelope Identity =
        SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);

    private readonly SceneTrs _rest;
    private readonly BlendNumericDestinationResult? _rotation;
    private readonly BlendNumericDestinationResult? _scale;
    private readonly BlendNumericDestinationResult? _translation;

    /// <summary>Retains immutable prepared native curves and the exact authored rest owner after complete admission.</summary>
    private BlendOrdinaryLocalDestinationBounds(SceneNode node, SceneTrs rest,
        BlendNumericDestinationResult? translation, BlendNumericDestinationResult? rotation,
        BlendNumericDestinationResult? scale, float duration)
    {
        Node = node;
        _rest = rest;
        _translation = translation;
        _rotation = rotation;
        _scale = scale;
        PlaybackDurationSeconds = duration;
        KeyCount = (translation?.Times.Count ?? 0) + (rotation?.Times.Count ?? 0) + (scale?.Times.Count ?? 0);
        // Each owned numeric key has at most four values, one time and one outgoing policy. Sixty-four
        // bytes per retained key plus fixed metadata conservatively include those arrays and their owners.
        RetainedBytes = 2048 + 64L * KeyCount;
    }

    /// <summary>The exact source node whose authored rest components the importer assigns.</summary>
    internal SceneNode Node { get; }

    /// <summary>The complete admitted playback extent shared by all supplied native curves.</summary>
    internal float PlaybackDurationSeconds { get; }

    /// <summary>Total retained native keys, conservatively counting shared channel owners independently.</summary>
    internal int KeyCount { get; }

    /// <summary>Conservative retained owner and numeric-buffer bytes for aggregate preparation budgets.</summary>
    internal long RetainedBytes { get; }

    /// <summary>The ordinary object's own fixed parent-inverse factor before any inherited parent residual.</summary>
    internal SceneAffineMatrixEnvelope ParentInverse { get; } = Identity;

    /// <summary>Retains exact destination channels without sampling a source curve or changing its accepted policy.</summary>
    /// <param name="node">An ordinary node with explicit authored TRS rest components.</param>
    /// <param name="translation">Prepared three-lane location curves, or null for the authored rest.</param>
    /// <param name="rotation">Prepared four-lane raw XYZW quaternion curves, or null for the authored rest.</param>
    /// <param name="scale">Prepared three-lane scale curves, or null for the authored rest.</param>
    /// <param name="duration">Finite nonnegative complete playback extent, equal to every supplied curve's extent.</param>
    /// <param name="token">Cancels before validation and publication.</param>
    /// <returns>An immutable destination owner whose requested windows still require finite arithmetic admission.</returns>
    /// <exception cref="NotSupportedException">Rest, channel width, duration or supplied chord evidence is unsupported.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is requested before publication.</exception>
    internal static BlendOrdinaryLocalDestinationBounds Prepare(SceneNode node,
        BlendNumericDestinationResult? translation, BlendNumericDestinationResult? rotation,
        BlendNumericDestinationResult? scale, float duration, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(node);
        token.ThrowIfCancellationRequested();
        if (node.LocalTrs is not { } rest || !float.IsFinite(duration) || duration < 0 ||
            duration > BlendAnimationAdmission.MaximumDurationSeconds)
        {
            throw new NotSupportedException(
                "Ordinary Blender destination bounds require authored TRS and a finite playback extent.");
        }

        RequireCurve(translation, 3, duration);
        RequireCurve(rotation, 4, duration);
        RequireCurve(scale, 3, duration);
        RequireFinite(rest.Translation);
        RequireFinite(rest.Scale);
        if (!float.IsFinite(rest.Rotation.X) || !float.IsFinite(rest.Rotation.Y) ||
            !float.IsFinite(rest.Rotation.Z) || !float.IsFinite(rest.Rotation.W))
        {
            throw new NotSupportedException("An ordinary Blender rest quaternion is nonfinite.");
        }

        token.ThrowIfCancellationRequested();
        return new BlendOrdinaryLocalDestinationBounds(node, rest, translation, rotation, scale, duration);
    }

    /// <summary>Encloses Blender's actual component-basis matrix over the complete requested native playback window.</summary>
    /// <param name="first">Inclusive finite nonnegative playback start.</param>
    /// <param name="last">Inclusive finite end within the retained playback extent.</param>
    /// <param name="token">Cancels F-curve traversal and matrix construction before publication.</param>
    /// <returns>Owned row-major affine basis lanes, excluding hierarchy products and parent-inverse multiplication.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The playback window is invalid.</exception>
    /// <exception cref="NotSupportedException">Whole-window finite normalization or matrix construction cannot be proved.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is requested before publication.</exception>
    internal SceneAffineMatrixEnvelope Enclose(float first, float last, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!float.IsFinite(first) || first < 0 || first > PlaybackDurationSeconds)
        {
            throw new ArgumentOutOfRangeException(nameof(first));
        }

        if (!float.IsFinite(last) || last < first || last > PlaybackDurationSeconds)
        {
            throw new ArgumentOutOfRangeException(nameof(last));
        }

        var translation = _translation?.Enclose(first, last, token) ?? Vector(_rest.Translation);
        var scale = _scale?.Enclose(first, last, token) ?? Vector(_rest.Scale);
        var rotation = _rotation?.Enclose(first, last, token) ?? Rotation(_rest.Rotation);
        var result = BlendOrdinaryLocalDestinationArithmetic.Enclose(translation, rotation, scale, token);
        token.ThrowIfCancellationRequested();
        return result;
    }

    /// <summary>Checks only the immutable numeric contract; original source policy remains the caller's responsibility.</summary>
    private static void RequireCurve(BlendNumericDestinationResult? curve, int width, float duration)
    {
#pragma warning disable S1244 // Prepared extent and zero chord loss require exact equality; tolerance would admit different controls.
        if (curve is not null && (curve.Components != width || !curve.PlaybackDurationSeconds.Equals(duration) ||
                                  !curve.ChordAbsoluteError.Equals(0d)))
        {
            throw new NotSupportedException(
                "An ordinary Blender destination channel has incompatible width, extent or chord loss.");
        }
#pragma warning restore S1244
    }

    /// <summary>Requires finite authored component values before retained rest storage can become executable.</summary>
    private static void RequireFinite(Vector3 value)
    {
        if (!float.IsFinite(value.X) || !float.IsFinite(value.Y) || !float.IsFinite(value.Z))
        {
            throw new NotSupportedException("An ordinary Blender rest vector is nonfinite.");
        }
    }

    /// <summary>Retains authored stored vector components without introducing interpolation or normalization.</summary>
    private static SceneClockInterval[] Vector(Vector3 value)
    {
        return
            [SceneClockInterval.Exact(value.X), SceneClockInterval.Exact(value.Y), SceneClockInterval.Exact(value.Z)];
    }

    /// <summary>Keeps XYZW order; the importer assigns WXYZ slots without changing any component's amplitude.</summary>
    private static SceneClockInterval[] Rotation(Quaternion value)
    {
        return
        [
            SceneClockInterval.Exact(value.X), SceneClockInterval.Exact(value.Y),
            SceneClockInterval.Exact(value.Z), SceneClockInterval.Exact(value.W)
        ];
    }
}
