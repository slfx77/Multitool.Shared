namespace Slfx77.Multitool.Core.Presentation;

/// <summary>A symmetric perspective or orthographic lens with finite forward-depth clipping.</summary>
/// <remarks>
///     Isometric and trimetric views are orthographic lenses with explicit camera orientations.
///     This type does not choose those orientations or an application's projection presets.
/// </remarks>
public sealed class CameraLens
{
    /// <summary>Retains a validated projection specification.</summary>
    /// <param name="perspective">Whether vertical extent is a field of view in radians.</param>
    /// <param name="verticalExtent">Field of view in radians or full orthographic height in world units.</param>
    /// <param name="near">Positive distance along camera forward to the near clipping plane.</param>
    /// <param name="far">Finite distance along camera forward to the farther clipping plane.</param>
    private CameraLens(bool perspective, float verticalExtent, float near, float far)
    {
        if (!float.IsFinite(verticalExtent) || verticalExtent <= 0 || (perspective && verticalExtent >= Math.PI))
            throw new ArgumentOutOfRangeException(nameof(verticalExtent));
        if (!float.IsFinite(near) || near <= 0) throw new ArgumentOutOfRangeException(nameof(near));
        if (!float.IsFinite(far) || far <= near) throw new ArgumentOutOfRangeException(nameof(far));
        IsPerspective = perspective;
        VerticalExtent = verticalExtent;
        Near = near;
        Far = far;
    }

    /// <summary>Gets whether this lens uses a perspective divide.</summary>
    public bool IsPerspective { get; }

    /// <summary>Gets the vertical field of view in radians or full orthographic height in world units.</summary>
    public float VerticalExtent { get; }

    /// <summary>Gets the positive near-plane distance along camera forward.</summary>
    public float Near { get; }

    /// <summary>Gets the finite far-plane distance along camera forward.</summary>
    public float Far { get; }

    /// <summary>Creates a symmetric perspective lens with a vertical field of view between zero and pi radians.</summary>
    /// <param name="fieldOfViewRadians">Full vertical field of view.</param>
    /// <param name="near">Positive near-plane distance in document units.</param>
    /// <param name="far">Finite farther-plane distance in the same units.</param>
    /// <returns>A validated immutable lens.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The field of view or clipping distances are invalid.</exception>
    public static CameraLens Perspective(float fieldOfViewRadians, float near, float far)
    {
        return new CameraLens(true, fieldOfViewRadians, near, far);
    }

    /// <summary>Creates a symmetric orthographic lens with a caller-selected full vertical extent.</summary>
    /// <param name="height">Positive full vertical extent in document units.</param>
    /// <param name="near">Positive near-plane distance in the same units.</param>
    /// <param name="far">Finite farther-plane distance in the same units.</param>
    /// <returns>A validated immutable lens.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The height or clipping distances are invalid.</exception>
    public static CameraLens Orthographic(float height, float near, float far)
    {
        return new CameraLens(false, height, near, far);
    }
}
