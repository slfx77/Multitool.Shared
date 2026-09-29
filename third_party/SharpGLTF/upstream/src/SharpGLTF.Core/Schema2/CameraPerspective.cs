using System.Diagnostics;
using System.Numerics;
using SharpGLTF.Transforms;
using SharpGLTF.Validation;

namespace SharpGLTF.Schema2;

[DebuggerDisplay("Perspective {AspectRatio} {VerticalFOV}   {ZNear} < {ZFar}")]
public sealed partial class CameraPerspective : ICamera
{
    #region API

    public static void VerifyParameters(float? aspectRatio, float yfov, float znear,
        float zfar = float.PositiveInfinity)
    {
        Guard.MustBeGreaterThan(aspectRatio.AsValue(1), (float)_aspectRatioExclusiveMinimum, nameof(aspectRatio));
        Guard.MustBeGreaterThan(yfov, (float)_yfovExclusiveMinimum, nameof(yfov));
        // Guard.MustBeLessThan(yfov, (float)Math.PI, nameof(yfov));

        Guard.MustBeGreaterThan(znear, (float)_znearExclusiveMinimum, nameof(znear));
        Guard.MustBeGreaterThan(zfar, (float)_zfarExclusiveMinimum, nameof(zfar));
        Guard.MustBeGreaterThan(zfar, znear, nameof(zfar));
    }

    #endregion

    #region validation

    protected override void OnValidateContent(ValidationContext validate)
    {
        // Optional far plane and aspect ratio retain their source absence without float conversion.
        validate.IsTrue("aspectRatio",
            !_aspectRatio.HasValue || (double.IsFinite(_aspectRatio.Value) && _aspectRatio.Value > 0),
            "must be finite and positive when supplied.");
        validate.IsTrue("yfov", double.IsFinite(_yfov) && _yfov > 0, "must be finite and positive.");
        validate.IsTrue("znear", double.IsFinite(_znear) && _znear > 0, "must be finite and positive.");
        validate.IsTrue("zfar", !_zfar.HasValue || (double.IsFinite(_zfar.Value) && _zfar.Value > _znear),
            "must be finite and greater than znear when supplied.");

        base.OnValidateContent(validate);
    }

    #endregion

    #region lifecycle

    internal CameraPerspective()
    {
    }

    internal CameraPerspective(float? aspectRatio, float yfov, float znear, float zfar)
    {
        VerifyParameters(aspectRatio, yfov, znear, zfar);

        _aspectRatio = aspectRatio ?? null;
        _yfov = yfov;
        _znear = znear;
        _zfar = float.IsPositiveInfinity(zfar) ? null : (double)zfar;
    }

    #endregion

    #region properties

    public bool IsOrthographic => false;

    public bool IsPerspective => true;

    /// <summary>
    ///     Gets the aspect ratio between horizontal window size and vertical window size.
    /// </summary>
    public float? AspectRatio => (float?)(_aspectRatio ?? null);

    /// <summary>
    ///     Gets the vertical field of view, in radians
    /// </summary>
    public float VerticalFOV => (float)_yfov;

    /// <summary>
    ///     Gets the near plane distance in the Z axis.
    /// </summary>
    public float ZNear => (float)_znear;

    /// <summary>
    ///     Gets the far plane distance in the Z axis.
    /// </summary>
    /// <remarks>
    ///     This value can be a finite value, or positive infinity.
    /// </remarks>
    public float ZFar => _zfar.HasValue ? (float)_zfar.Value : float.PositiveInfinity;

    /// <summary>
    ///     Gets the projection matrix for the current settings
    /// </summary>
    public Matrix4x4 Matrix => Projection.CreateOrthographicMatrix(AspectRatio.AsValue(1), VerticalFOV, ZNear, ZFar);

    #endregion
}
