using System.Numerics;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>An inward clip half-space with a conservative Float32 transform error allowance.</summary>
/// <remarks>
///     Coefficients are combined in double precision. Error magnitudes retain the original
///     columns before cancellation, including the nearly equal far-plane coefficients.
/// </remarks>
internal readonly struct SceneClipPlane
{
    private readonly double _x, _y, _z, _w;
    private readonly double _errorX, _errorY, _errorZ, _errorW;

    /// <summary>Forms a half-space from two signed world-to-clip columns.</summary>
    /// <param name="first">First column, or zero for a single-column depth test.</param>
    /// <param name="second">Second column with its clipping inequality sign already applied.</param>
    internal SceneClipPlane(Vector4 first, Vector4 second)
    {
        _x = (double)first.X + second.X;
        _y = (double)first.Y + second.Y;
        _z = (double)first.Z + second.Z;
        _w = (double)first.W + second.W;
        _errorX = Math.Abs((double)first.X) + Math.Abs((double)second.X);
        _errorY = Math.Abs((double)first.Y) + Math.Abs((double)second.Y);
        _errorZ = Math.Abs((double)first.Z) + Math.Abs((double)second.Z);
        _errorW = Math.Abs((double)first.W) + Math.Abs((double)second.W);
    }

    /// <summary>Rejects a box only when every corner lies outside by more than transform roundoff.</summary>
    /// <param name="minimum">Finite inclusive lower endpoint.</param>
    /// <param name="maximum">Finite inclusive upper endpoint.</param>
    /// <returns>True for intersection, boundary contact or numerically uncertain clipping.</returns>
    internal bool MayIntersect(Vector3 minimum, Vector3 maximum)
    {
        var upper = _x * (_x >= 0 ? maximum.X : minimum.X) +
                    _y * (_y >= 0 ? maximum.Y : minimum.Y) +
                    _z * (_z >= 0 ? maximum.Z : minimum.Z) + _w;
        var magnitude = _errorX * Math.Max(Math.Abs((double)minimum.X), Math.Abs((double)maximum.X)) +
                        _errorY * Math.Max(Math.Abs((double)minimum.Y), Math.Abs((double)maximum.Y)) +
                        _errorZ * Math.Max(Math.Abs((double)minimum.Z), Math.Abs((double)maximum.Z)) + _errorW;
        // Covers separate Float32 dot products/subtraction as well as fused implementations.
        // Keep possible overflow and flushed subnormals rather than infer a GPU clipping result.
        const double unitRoundoff = 1.0 / 16777216;
        const double minimumNormal = 1.1754943508222875e-38;
        if (!double.IsFinite(magnitude) || magnitude > float.MaxValue / 8d)
        {
            return true;
        }

        return !(upper < -(32 * unitRoundoff * magnitude + 32 * minimumNormal));
    }
}
