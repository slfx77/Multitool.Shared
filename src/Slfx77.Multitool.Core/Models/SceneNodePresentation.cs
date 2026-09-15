namespace Slfx77.Multitool.Core.Models;

/// <summary>Immutable authored presentation rules for a node and its descendants.</summary>
/// <remarks>Sky adds the camera's full world translation once per sky subtree without normalizing
/// authored geometry onto a sphere. Billboard orientation is replaced about the node origin in the
/// normalized +Y-up/+Z-front convention. These rules preserve AWE presentation; NIF front detection,
/// bounds-center pivots, erection and minimum-arc modes require separate explicit policies. Flipbook
/// members select inherited visibility from the existing absolute scene sample time.</remarks>
public sealed class SceneNodePresentation
{
    /// <summary>Retains supported explicit presentation flags without modifying the source transform.</summary>
    /// <param name="isSky">Whether this node begins a camera-centered sky subtree.</param>
    /// <param name="billboard">The orientation replacement policy, or none.</param>
    /// <param name="flipbook">Optional exact frame membership; null does not add a visibility condition.</param>
    /// <exception cref="ArgumentOutOfRangeException">The billboard value is unknown.</exception>
    public SceneNodePresentation(bool isSky = false, SceneBillboardMode billboard = SceneBillboardMode.None,
        SceneFlipbookFrame? flipbook = null)
    {
        if (billboard is < SceneBillboardMode.None or > SceneBillboardMode.CameraPlane)
            throw new ArgumentOutOfRangeException(nameof(billboard));
        IsSky = isSky;
        Billboard = billboard;
        Flipbook = flipbook;
    }

    /// <summary>Whether this node explicitly begins sky presentation.</summary>
    public bool IsSky { get; }
    /// <summary>The explicit orientation replacement policy of this node only.</summary>
    public SceneBillboardMode Billboard { get; }
    /// <summary>The optional authored group/frame whose visibility is inherited by every descendant.</summary>
    public SceneFlipbookFrame? Flipbook { get; }
}
