using SharpGLTF.Transforms;

namespace SharpGLTF.Diagnostics;

internal sealed class _Matrix4x4DoubleProxy
{
    private readonly Matrix4x4Double _Value;

    public _Matrix4x4DoubleProxy(Matrix4x4Double value)
    {
        _Value = value;
    }

    public (double X, double Y, double Z, double W) Row1 => (_Value.M11, _Value.M12, _Value.M13, _Value.M14);
    public (double X, double Y, double Z, double W) Row2 => (_Value.M21, _Value.M22, _Value.M23, _Value.M24);
    public (double X, double Y, double Z, double W) Row3 => (_Value.M31, _Value.M32, _Value.M33, _Value.M34);
    public (double X, double Y, double Z, double W) Row4 => (_Value.M41, _Value.M42, _Value.M43, _Value.M44);
}
