using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>A symmetric perspective or orthographic lens retaining free-camera or authored projection values.</summary>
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
        SourceNear = near;
        SourceFar = far;
    }

    /// <summary>Retains validated authored values and finite Float32 compatibility fields.</summary>
    /// <param name="near">Validated exact near-plane distance.</param>
    /// <param name="far">Validated exact far-plane distance, or null for infinite perspective.</param>
    /// <param name="fieldOfView">Exact authored vertical field of view, or null for orthographic projection.</param>
    /// <param name="aspectRatio">Exact authored perspective aspect, or null to use the viewport aspect.</param>
    /// <param name="horizontalHalfExtent">Exact signed orthographic horizontal half-extent, or null for perspective.</param>
    /// <param name="verticalHalfExtent">Exact signed orthographic vertical half-extent, or null for perspective.</param>
    private CameraLens(double near, double? far, double? fieldOfView, double? aspectRatio,
        double? horizontalHalfExtent, double? verticalHalfExtent)
    {
        IsAuthored = true;
        IsPerspective = fieldOfView.HasValue;
        VerticalExtent = fieldOfView.HasValue
            ? Representable(fieldOfView.Value, nameof(fieldOfView))
            : Representable(2 * Math.Abs(verticalHalfExtent!.Value), nameof(verticalHalfExtent));
        Near = Representable(near, nameof(near));
        Far = far.HasValue ? Representable(far.Value, nameof(far)) : float.PositiveInfinity;
        SourceNear = near;
        SourceFar = far;
        AuthoredFieldOfViewRadians = fieldOfView;
        AuthoredAspectRatio = aspectRatio;
        AuthoredHorizontalHalfExtent = horizontalHalfExtent;
        AuthoredVerticalHalfExtent = verticalHalfExtent;
    }

    /// <summary>Gets whether the exact authored fields determine projection and viewport cropping.</summary>
    public bool IsAuthored { get; }

    /// <summary>Gets whether this lens uses a perspective divide.</summary>
    public bool IsPerspective { get; }

    /// <summary>Gets the Float32 field of view or positive full absolute orthographic height.</summary>
    /// <remarks>For authored lenses, projection uses the exact double fields instead of this compatibility value.</remarks>
    public float VerticalExtent { get; }

    /// <summary>Gets the Float32 near distance, which may be zero for authored orthographic lenses.</summary>
    public float Near { get; }

    /// <summary>Gets the Float32 far distance, or positive infinity for an infinite authored perspective lens.</summary>
    [JsonNumberHandling(JsonNumberHandling.AllowNamedFloatingPointLiterals)]
    public float Far { get; }

    /// <summary>Gets the exact supplied near-plane distance in document units.</summary>
    public double SourceNear { get; }

    /// <summary>Gets the exact supplied far-plane distance, or null for infinite authored perspective.</summary>
    public double? SourceFar { get; }

    /// <summary>Gets the exact authored vertical field of view, or null for other lens kinds.</summary>
    public double? AuthoredFieldOfViewRadians { get; }

    /// <summary>Gets the exact authored perspective aspect, or null to use the viewport aspect.</summary>
    public double? AuthoredAspectRatio { get; }

    /// <summary>Gets the exact signed authored orthographic horizontal half-extent, or null for other lens kinds.</summary>
    public double? AuthoredHorizontalHalfExtent { get; }

    /// <summary>Gets the exact signed authored orthographic vertical half-extent, or null for other lens kinds.</summary>
    public double? AuthoredVerticalHalfExtent { get; }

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

    /// <summary>Creates an authored perspective lens without inventing a far plane or an aspect ratio.</summary>
    /// <param name="fieldOfViewRadians">Exact full vertical field of view strictly between zero and pi.</param>
    /// <param name="near">Exact positive near-plane distance in document units.</param>
    /// <param name="far">Exact farther-plane distance, or null for an infinite far plane.</param>
    /// <param name="aspectRatio">Exact positive authored width-to-height ratio, or null to use each viewport's ratio.</param>
    /// <returns>An immutable lens retaining the supplied double values for projection and serialization.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     A supplied value is invalid, non-finite, exceeds finite Float32, or loses its nonzero value on conversion.
    /// </exception>
    /// <remarks>
    ///     A frame uniformly scales and crops a supplied aspect to its viewport without stretching.
    ///     Projection coefficients are checked separately when the frame is allocated.
    /// </remarks>
    public static CameraLens AuthoredPerspective(double fieldOfViewRadians, double near, double? far = null,
        double? aspectRatio = null)
    {
        if (!double.IsFinite(fieldOfViewRadians) || fieldOfViewRadians <= 0 || fieldOfViewRadians >= Math.PI)
            throw new ArgumentOutOfRangeException(nameof(fieldOfViewRadians));
        if (!double.IsFinite(near) || near <= 0) throw new ArgumentOutOfRangeException(nameof(near));
        if (far.HasValue && (!double.IsFinite(far.Value) || far.Value <= near))
            throw new ArgumentOutOfRangeException(nameof(far));
        if (aspectRatio.HasValue)
        {
            if (!double.IsFinite(aspectRatio.Value) || aspectRatio.Value <= 0)
                throw new ArgumentOutOfRangeException(nameof(aspectRatio));
            // Aspect has no Float32 compatibility field. The cropped projection, not this
            // source ratio, determines whether the renderer can represent its coefficients.
        }

        _ = Representable(fieldOfViewRadians, nameof(fieldOfViewRadians));
        return new CameraLens(near, far, fieldOfViewRadians, aspectRatio, null, null);
    }

    /// <summary>Creates an authored orthographic lens preserving independently signed horizontal and vertical extents.</summary>
    /// <param name="horizontalHalfExtent">Exact finite nonzero horizontal half-extent in document units.</param>
    /// <param name="verticalHalfExtent">Exact finite nonzero vertical half-extent in document units.</param>
    /// <param name="near">Exact nonnegative near-plane distance in the same units.</param>
    /// <param name="far">Exact finite farther-plane distance in the same units.</param>
    /// <returns>An immutable lens retaining both source extents, including their orientation signs.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     An extent or clip distance is invalid or loses finite nonzero Float32 representation, or the positive
    ///     full vertical extent exceeds the Float32 compatibility field.
    /// </exception>
    /// <remarks>
    ///     The frame preserves uniform scale by cropping these authored extents to its viewport.
    ///     A negative half-extent reverses that projected axis; it is not replaced with its absolute value.
    /// </remarks>
    [SuppressMessage("ReSharper", "CompareOfFloatsByEqualityOperator")]
    [SuppressMessage("Major Code Smell", "S1244", Justification = "Only an exact zero half-extent is invalid; no tolerance defines the authored camera domain.")]
    public static CameraLens AuthoredOrthographic(double horizontalHalfExtent, double verticalHalfExtent,
        double near, double far)
    {
        if (horizontalHalfExtent == 0) throw new ArgumentOutOfRangeException(nameof(horizontalHalfExtent));
        if (verticalHalfExtent == 0) throw new ArgumentOutOfRangeException(nameof(verticalHalfExtent));
        _ = Representable(horizontalHalfExtent, nameof(horizontalHalfExtent));
        _ = Representable(verticalHalfExtent, nameof(verticalHalfExtent));
        if (!double.IsFinite(near) || near < 0) throw new ArgumentOutOfRangeException(nameof(near));
        if (!double.IsFinite(far) || far <= near) throw new ArgumentOutOfRangeException(nameof(far));
        return new CameraLens(near, far, null, null, horizontalHalfExtent, verticalHalfExtent);
    }

    /// <summary>Converts a source or compatibility value without silently introducing infinity or erasing a nonzero value.</summary>
    /// <param name="value">Double-precision source value.</param>
    /// <param name="parameterName">Name reported for an unsupported source value.</param>
    /// <returns>The finite Float32 compatibility value, preserving zero versus nonzero.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The value cannot retain finite nonzero Float32 representation.</exception>
    [SuppressMessage("ReSharper", "CompareOfFloatsByEqualityOperator")]
    [SuppressMessage("Major Code Smell", "S1244", Justification = "Exact zero comparisons detect Float32 underflow without rejecting small representable camera values.")]
    private static float Representable(double value, string parameterName)
    {
        var result = (float)value;
        if (!float.IsFinite(result) || (value != 0 && result == 0))
            throw new ArgumentOutOfRangeException(parameterName, "The authored camera value exceeds the finite Float32 profile.");
        return result;
    }
}
