// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Accumulates one maintained double-precision incident-area recipe for missing source normal directions.</summary>
/// <remarks>
///     Callers validate finite input and index domains, observe cancellation and own all publication.
///     Coincident positions never merge; only an exact zero source normal receives contributions.
/// </remarks>
internal sealed class SceneMissingNormalAccumulator
{
    private readonly bool _reverseWinding;
    private readonly (double X, double Y, double Z)[] _sums;

    /// <summary>Allocates area sums in the original source vertex domain without copying positions or normals.</summary>
    /// <param name="vertexCount">The validated source vertex count.</param>
    /// <param name="reverseWinding">Whether reconstructed directions use the opposite triangle orientation.</param>
    internal SceneMissingNormalAccumulator(int vertexCount, bool reverseWinding)
    {
        _sums = new (double, double, double)[vertexCount];
        _reverseWinding = reverseWinding;
    }

    /// <summary>Adds one source triangle's unnormalized cross product to its missing-normal corners only.</summary>
    /// <param name="first">First source vertex index.</param>
    /// <param name="a">First source vertex.</param>
    /// <param name="second">Second source vertex index.</param>
    /// <param name="b">Second source vertex.</param>
    /// <param name="third">Third source vertex index.</param>
    /// <param name="c">Third source vertex.</param>
    internal void AddTriangle(int first, SceneVertex a, int second, SceneVertex b, int third, SceneVertex c)
    {
        var ux = (double)b.Position.X - a.Position.X;
        var uy = (double)b.Position.Y - a.Position.Y;
        var uz = (double)b.Position.Z - a.Position.Z;
        var vx = (double)c.Position.X - a.Position.X;
        var vy = (double)c.Position.Y - a.Position.Y;
        var vz = (double)c.Position.Z - a.Position.Z;
        var x = uy * vz - uz * vy;
        var y = uz * vx - ux * vz;
        var z = ux * vy - uy * vx;
        if (x == 0 && y == 0 && z == 0)
        {
            return;
        }

        if (_reverseWinding)
        {
            x = -x;
            y = -y;
            z = -z;
        }

        Add(first, a.Normal, x, y, z);
        Add(second, b.Normal, x, y, z);
        Add(third, c.Normal, x, y, z);
    }

    /// <summary>Normalizes a missing lane's sum, distinguishing unresolved geometry from malformed arithmetic.</summary>
    /// <param name="vertex">An original source index whose normal is zero.</param>
    /// <param name="normal">The reconstructed unit direction, or zero when all incident areas cancel or are absent.</param>
    /// <returns>Whether the source triangles define a nonzero direction.</returns>
    /// <exception cref="InvalidDataException">Accumulation produced a nonfinite direction.</exception>
    internal bool TryGetNormal(int vertex, out Vector3 normal)
    {
        var sum = _sums[vertex];
        normal = Vector3.Zero;
        if (sum.X == 0 && sum.Y == 0 && sum.Z == 0)
        {
            return false;
        }

        normal = Normalize(sum.X, sum.Y, sum.Z);
        return true;
    }

    /// <summary>Shares exact robust normalization between authored directions and reconstructed incident-area sums.</summary>
    /// <param name="x">The accumulated or authored X component.</param>
    /// <param name="y">The accumulated or authored Y component.</param>
    /// <param name="z">The accumulated or authored Z component.</param>
    /// <returns>A finite Float32 unit direction within Shared's validation tolerance.</returns>
    /// <exception cref="InvalidDataException">Arithmetic did not produce a nonzero finite direction.</exception>
    internal static Vector3 Normalize(double x, double y, double z)
    {
        var scale = Math.Max(Math.Abs(x), Math.Max(Math.Abs(y), Math.Abs(z)));
        if (scale == 0 || !double.IsFinite(scale))
        {
            throw new InvalidDataException("Vertex normal preparation did not produce a finite nonzero direction.");
        }

        x /= scale;
        y /= scale;
        z /= scale;
        var length = Math.Sqrt(x * x + y * y + z * z);
        return new Vector3((float)(x / length), (float)(y / length), (float)(z / length));
    }

    /// <summary>Keeps valid authored lanes entirely outside the reconstruction recipe.</summary>
    /// <param name="vertex">The source vertex identity.</param>
    /// <param name="normal">Its exact authored normal.</param>
    /// <param name="x">Triangle area-vector X.</param>
    /// <param name="y">Triangle area-vector Y.</param>
    /// <param name="z">Triangle area-vector Z.</param>
    private void Add(int vertex, Vector3 normal, double x, double y, double z)
    {
        if (normal != Vector3.Zero)
        {
            return;
        }

        ref var sum = ref _sums[vertex];
        sum.X += x;
        sum.Y += y;
        sum.Z += z;
    }
}
