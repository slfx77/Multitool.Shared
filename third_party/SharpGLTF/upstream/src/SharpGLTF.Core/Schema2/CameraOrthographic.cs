using System.Diagnostics;
using System.Numerics;
using SharpGLTF.Transforms;
using SharpGLTF.Validation;

namespace SharpGLTF.Schema2;

[DebuggerDisplay("Orthographic ({XMag},{YMag})  {ZNear} < {ZFar}")]
public sealed partial class CameraOrthographic : ICamera
{
    #region API

    public static void VerifyParameters(float xmag, float ymag, float znear, float zfar)
    {
        Guard.MustBeGreaterThanOrEqualTo(znear, (float)_znearMinimum, nameof(znear));
        Guard.MustBeGreaterThan(zfar, (float)_zfarExclusiveMinimum, nameof(zfar));
        Guard.MustBeGreaterThan(zfar, znear, nameof(zfar));
        Guard.MustBeLessThan(zfar, float.PositiveInfinity, nameof(zfar));
        Guard.MustBeGreaterThan(xmag, 0, nameof(xmag));
        Guard.MustBeGreaterThan(ymag, 0, nameof(ymag));
    }

    #endregion

    #region validation

    protected override void OnValidateContent(ValidationContext validate)
    {
        // Validate serialized doubles; public float projection helpers cannot represent every legal source lens.
        validate.IsTrue("xmag", double.IsFinite(_xmag) && _xmag != 0, "must be finite and nonzero.");
        validate.IsTrue("ymag", double.IsFinite(_ymag) && _ymag != 0, "must be finite and nonzero.");
        validate.IsTrue("znear", double.IsFinite(_znear) && _znear >= 0, "must be finite and nonnegative.");
        validate.IsTrue("zfar", double.IsFinite(_zfar) && _zfar > _znear, "must be finite and greater than znear.");

        base.OnValidateContent(validate);
    }

    #endregion

    #region lifecycle

    internal CameraOrthographic()
    {
    }

    internal CameraOrthographic(float xmag, float ymag, float znear, float zfar)
    {
        _xmag = xmag;
        _ymag = ymag;
        _znear = znear;
        _zfar = zfar;
    }

    #endregion

    #region properties

    public bool IsPerspective => false;

    public bool IsOrthographic => true;

    /// <summary>
    ///     Gets the magnification factor in the X axis
    /// </summary>
    public float XMag => (float)_xmag;

    /// <summary>
    ///     Gets the magnification factor in the Y axis
    /// </summary>
    public float YMag => (float)_ymag;

    /// <summary>
    ///     Gets the near plane distance in the Z axis.
    /// </summary>
    public float ZNear => (float)_znear;

    /// <summary>
    ///     Gets the far plane distance in the Z axis.
    /// </summary>
    public float ZFar => (float)_zfar;

    /// <summary>
    ///     Gets the projection matrix for the current settings
    /// </summary>
    public Matrix4x4 Matrix => Projection.CreateOrthographicMatrix(XMag, YMag, ZNear, ZFar);

    #endregion
}
