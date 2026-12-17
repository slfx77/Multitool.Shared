using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Immutable authored presentation rules for a node and its descendants.</summary>
/// <remarks>
///     Sky adds the camera's full world translation once per sky subtree without normalizing
///     authored geometry onto a sphere. Billboard orientation is replaced about the node origin in the
///     normalized +Y-up/+Z-front convention. These rules preserve AWE presentation; NIF front detection,
///     bounds-center pivots, erection and minimum-arc modes require separate explicit policies. Flipbook
///     members select inherited visibility from the existing absolute scene sample time.
/// </remarks>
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
        {
            throw new ArgumentOutOfRangeException(nameof(billboard));
        }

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

    /// <summary>Derives a legacy billboard only when every relevant source rule already equals its normalized convention.</summary>
    /// <param name="source">The exact source billboard, retained without mutation.</param>
    /// <param name="sourceBasis">An explicitly declared right-handed +Y-up/+Z-front basis.</param>
    /// <param name="isSky">An independent sky rule to carry into the new presentation.</param>
    /// <param name="flipbook">An independent immutable visibility rule to retain.</param>
    /// <returns>A new presentation with the exactly expressible billboard and supplied independent rules.</returns>
    /// <remarks>
    ///     This performs no basis conversion, pivot bake, normalization or minimum-arc approximation.
    ///     Existing renderer restrictions on ancestry, skinning and world matrices remain separate.
    /// </remarks>
    /// <exception cref="ArgumentNullException">The source billboard or basis is null.</exception>
    /// <exception cref="NotSupportedException">
    ///     Unknown state, offsets, directions, roll, or facing semantics need explicit
    ///     lowering.
    /// </exception>
    public static SceneNodePresentation FromSourceBillboard(SceneBillboard source, SceneSourceBasis sourceBasis,
        bool isSky = false, SceneFlipbookFrame? flipbook = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(sourceBasis);
        if (!TryDeriveBillboard(source, sourceBasis, out var mode))
        {
            throw new NotSupportedException(
                "The source billboard has no exact legacy presentation in its declared basis.");
        }

        return new SceneNodePresentation(isSky, mode, flipbook);
    }

    /// <summary>Matches explicit source state to one existing billboard policy without approximating unsupported values.</summary>
    /// <param name="source">Immutable source facing state.</param>
    /// <param name="sourceBasis">The document's actual coordinate declaration; absence supplies no normalization assumption.</param>
    /// <param name="mode">The exact existing policy on success, or none on failure.</param>
    /// <returns>Whether source and legacy semantics agree without any conversion.</returns>
    internal static bool TryDeriveBillboard(SceneBillboard source, SceneSourceBasis? sourceBasis,
        out SceneBillboardMode mode)
    {
        mode = SceneBillboardMode.None;
        if (sourceBasis is not { Handedness: SceneHandedness.RightHanded } ||
            sourceBasis.Up != Vector3.UnitY || sourceBasis.Forward != Vector3.UnitZ ||
            (sourceBasis.Right is { } right && right != Vector3.UnitX) ||
            source.Rigid != true || source.Pivot != Vector3.Zero || source.Anchor != Vector3.Zero ||
            source.Front != Vector3.UnitZ || source.Up != Vector3.UnitY ||
            source.LockedAxisFrame is not (null or SceneBillboardAxisFrame.Document) || source.Reflection is not null ||
            source.PlaneFallbackCosine is not null || source.UnfacedDistanceSquared is not null ||
            source.PlaneFallbackEdge is not null)
        {
            return false;
        }

        if (source is { Aim: SceneBillboardAim.CameraPlane, LockedAxis: null, Roll: SceneBillboardRoll.Camera })
        {
            mode = SceneBillboardMode.CameraPlane;
        }
        else if (source is { Aim: SceneBillboardAim.CameraPosition, Roll: SceneBillboardRoll.FixedUp } &&
                 source.LockedAxis == Vector3.UnitY)
        {
            mode = SceneBillboardMode.AxialY;
        }

        return mode != SceneBillboardMode.None;
    }
}
