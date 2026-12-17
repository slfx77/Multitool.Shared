using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Copies request, sampling and actual presentation state without exposing expiring CPU buffers.</summary>
/// <param name="State">Current preparation/presentation state.</param>
/// <param name="RequestIdentity">Exact request identity within the owning control, or zero when empty.</param>
/// <param name="Document">Exact immutable document reference, or null before adoption.</param>
/// <param name="SceneIndex">Exact original scene index when adopted.</param>
/// <param name="SampleRevision">Complete CPU sample revision.</param>
/// <param name="PresentedRevision">Current acknowledged sample revision, or zero when presentation proof is stale.</param>
/// <param name="PresentationGeneration">Current acknowledged native viewport generation, or zero without proof.</param>
/// <param name="PresentedCamera">Camera of the acknowledged real frame, or null without current proof.</param>
/// <param name="ClipIndex">Original selected animation index, or null for rest.</param>
/// <param name="Position">Last successful complete sample time.</param>
/// <param name="IsPlaying">Whether explicit playback is advancing.</param>
/// <param name="Failure">Current source, sampling or native failure, if any.</param>
/// <param name="RetainedCleanupFailures">
///     Reported cleanup failures retained by this view; native/source owners stay
///     retained when their release is incomplete.
/// </param>
/// <remarks>
///     This snapshot does not acquire source ownership. Document names and source labels are not
///     request identity; an inspection provider must additionally retain its exact source/snapshot domain.
/// </remarks>
public sealed record NativeSceneViewSnapshot(
    NativeSceneViewState State,
    long RequestIdentity,
    ModelDocument? Document,
    int? SceneIndex,
    long SampleRevision,
    long PresentedRevision,
    long PresentationGeneration,
    CameraFrame? PresentedCamera,
    int? ClipIndex,
    float Position,
    bool IsPlaying,
    Exception? Failure,
    int RetainedCleanupFailures)
{
    /// <summary>Gets the current controller's exact live, ready, visible presentation admission for Play.</summary>
    public bool CanPlay { get; init; }

    /// <summary>Gets whether the active visible source has a current acknowledged native image available for capture.</summary>
    public bool CanCapture { get; init; }

    /// <summary>Gets the actual configured clock interval, or null after an unrestricted paused Seek or rest sample.</summary>
    public float? PlaybackIntervalEndSeconds { get; init; }

    /// <summary>Gets the actual configured loop policy, or null when no playback interval is configured.</summary>
    public bool? PlaybackLoop { get; init; }

    /// <summary>Gets successful absolute presentation time; automatic clip loops retain effect phases.</summary>
    public double PresentationTimeSeconds { get; init; }

    /// <summary>Gets the immutable concurrent-clip selection, or null for single-clip/rest mode.</summary>
    /// <remarks>
    ///     Use PresentationTimeSeconds for this mode; Position and ClipIndex retain their legacy meaning.
    ///     The policy and committed time can reconstruct layers without exposing a reused sample buffer.
    /// </remarks>
    public SceneAnimationTimeline? AnimationTimeline { get; init; }

    /// <summary>Gets whether this exact source request remains current and uncanceled before queued notifications run.</summary>
    public bool IsSourceCurrent { get; init; }

    /// <summary>Gets the current appearance's triangle-edge mode without exposing a mutable renderer.</summary>
    public bool Wireframe { get; init; }

    /// <summary>Gets the prepared display-filtering facts, including native admission once the graph initializes.</summary>
    /// <remarks>Null before preparation; a report does not itself prove a presented frame or native acceptance.</remarks>
    public NativeSceneDisplayFilteringReport? DisplayFiltering { get; init; }

    /// <summary>Gets the original authored camera-placement node, or null for the retained free camera.</summary>
    public int? AuthoredCameraNodeIndex { get; init; }
}
