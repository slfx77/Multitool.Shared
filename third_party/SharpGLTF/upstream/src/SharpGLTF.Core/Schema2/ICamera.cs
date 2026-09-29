using System.Numerics;

namespace SharpGLTF.Schema2;

/// <summary>
///     Common interface for <see cref="CameraOrthographic" /> and <see cref="CameraPerspective" />.
/// </summary>
public interface ICamera
{
    bool IsOrthographic { get; }
    bool IsPerspective { get; }

    Matrix4x4 Matrix { get; }
}
