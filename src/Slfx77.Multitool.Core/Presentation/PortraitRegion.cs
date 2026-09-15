using System.Numerics;

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>An adapter-resolved face anchor and head-and-shoulders region in the composed actor's coordinates.</summary>
/// <remarks>The region does not resolve skeleton names, equipment, idle poses or source ownership.</remarks>
public sealed class PortraitRegion
{
    /// <summary>Retains a finite face anchor and immutable bounds without substituting their geometric center.</summary>
    /// <param name="faceAnchor">The adapter's resolved point to center in the portrait.</param>
    /// <param name="headAndShouldersBounds">The complete posed region to contain around the face.</param>
    /// <exception cref="ArgumentNullException">The region bounds are null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The face anchor is not finite.</exception>
    public PortraitRegion(Vector3 faceAnchor, Bounds3 headAndShouldersBounds)
    {
        CameraMath.RequireFinite(faceAnchor, nameof(faceAnchor));
        ArgumentNullException.ThrowIfNull(headAndShouldersBounds);
        FaceAnchor = faceAnchor;
        HeadAndShouldersBounds = headAndShouldersBounds;
    }

    /// <summary>Gets the explicit face point to place at the center of the image.</summary>
    public Vector3 FaceAnchor { get; }

    /// <summary>Gets the posed head-and-shoulders bounds supplied by the application adapter.</summary>
    public Bounds3 HeadAndShouldersBounds { get; }
}
