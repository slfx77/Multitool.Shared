using System;
using System.Diagnostics;
using System.Numerics;
using SharpGLTF.Validation;

namespace SharpGLTF.Schema2;

[DebuggerDisplay("Camera[{LogicalIndex}] {Name} {_type}")]
public sealed partial class Camera
{
    #region lifecycle

    internal Camera()
    {
    }

    #endregion

    #region validation

    protected override void OnValidateReferences(ValidationContext validate)
    {
        if (_type == CameraType.perspective)
        {
            validate.IsDefined("perspective", _perspective);
            validate.IsUndefined("orthographic", _orthographic);
        }

        if (_type == CameraType.orthographic)
        {
            validate.IsUndefined("perspective", _perspective);
            validate.IsDefined("orthographic", _orthographic);
        }

        base.OnValidateReferences(validate);
    }

    #endregion

    #region properties

    public ICamera Settings => GetCamera();

    /// <summary>
    ///     Gets the projection matrix for the current <see cref="Settings" />
    /// </summary>
    public Matrix4x4 Matrix => GetCamera().Matrix;

    #endregion

    #region API

    internal ICamera GetCamera()
    {
        if (_orthographic != null && _perspective != null)
        {
            switch (_type)
            {
                case CameraType.orthographic: return _orthographic;
                case CameraType.perspective: return _perspective;
                default: throw new NotImplementedException();
            }
        }

        if (_orthographic != null) return _orthographic;
        if (_perspective != null) return _perspective;

        return null;
    }

    /// <summary>
    ///     Configures this <see cref="Camera" /> to use Orthographic projection.
    /// </summary>
    /// <param name="xmag">Magnification in the X axis.</param>
    /// <param name="ymag">Magnification in the Y axis.</param>
    /// <param name="znear">Distance to the near pane in the Z axis.</param>
    /// <param name="zfar">Distance to the far plane in the Z axis.</param>
    public void SetOrthographicMode(float xmag, float ymag, float znear, float zfar)
    {
        CameraOrthographic.VerifyParameters(xmag, ymag, znear, zfar);

        _perspective = null;
        _orthographic = new CameraOrthographic(xmag, ymag, znear, zfar);

        _type = CameraType.orthographic;
    }

    /// <summary>
    ///     Configures this <see cref="Camera" /> to use perspective projection.
    /// </summary>
    /// <param name="aspectRatio">The aspect ratio between horizontal and vertical. (optional)</param>
    /// <param name="yfov">The vertical field of view, in radians.</param>
    /// <param name="znear">Distance to the near pane in the Z axis.</param>
    /// <param name="zfar">Distance to the far plane in the Z axis.</param>
    public void SetPerspectiveMode(float? aspectRatio, float yfov, float znear, float zfar)
    {
        CameraPerspective.VerifyParameters(aspectRatio, yfov, znear, zfar);

        _orthographic = null;
        _perspective = new CameraPerspective(aspectRatio, yfov, znear, zfar);

        _type = CameraType.perspective;
    }

    #endregion
}
