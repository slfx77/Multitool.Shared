using System.Numerics;

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>A finite right-handed camera pose with an explicit orientation independent of world-up policy.</summary>
/// <remarks>Coordinates and units belong to the caller's presentation document. There is no implicit
/// Y-up/Z-up conversion, game scale, orbit target, movement mode or camera collision policy.</remarks>
public sealed class CameraPose
{
    /// <summary>Builds an orthonormal camera basis from a forward direction and a nonparallel up hint.</summary>
    /// <param name="position">Eye position in document coordinates.</param>
    /// <param name="forward">Nonzero viewing direction; its original length is immaterial.</param>
    /// <param name="upHint">Nonzero direction selecting roll, orthogonalized against forward.</param>
    /// <exception cref="ArgumentOutOfRangeException">A vector is non-finite, a direction is zero, or up is parallel to forward.</exception>
    public CameraPose(Vector3 position, Vector3 forward, Vector3 upHint)
        : this(position, forward.X, forward.Y, forward.Z, upHint, nameof(forward))
    {
    }

    /// <summary>Builds both basis directions before rounding an endpoint difference to Float32.</summary>
    /// <param name="position">Finite eye position.</param>
    /// <param name="forwardX">Unrounded first forward component.</param>
    /// <param name="forwardY">Unrounded second forward component.</param>
    /// <param name="forwardZ">Unrounded third forward component.</param>
    /// <param name="upHint">Nonparallel roll reference.</param>
    /// <param name="directionParameter">Original public direction or target parameter name.</param>
    private CameraPose(Vector3 position, double forwardX, double forwardY, double forwardZ,
        Vector3 upHint, string directionParameter)
    {
        CameraMath.RequireFinite(position, nameof(position));
        CameraMath.RequireFinite(upHint, nameof(upHint));
        Position = position;
        Forward = CameraMath.Unit(forwardX, forwardY, forwardZ, directionParameter);
        // Cross the original finite directions in double precision so scaling does not turn a
        // small nonparallel component into zero before the basis is established.
        Right = CameraMath.Unit(forwardY * upHint.Z - forwardZ * upHint.Y,
            forwardZ * upHint.X - forwardX * upHint.Z,
            forwardX * upHint.Y - forwardY * upHint.X, nameof(upHint));
        Up = CameraMath.UnitCross(Right, Forward, nameof(upHint));
    }

    /// <summary>Gets the eye position in document coordinates.</summary>
    public Vector3 Position { get; }
    /// <summary>Gets the normalized direction into the view.</summary>
    public Vector3 Forward { get; }
    /// <summary>Gets the normalized screen-right direction.</summary>
    public Vector3 Right { get; }
    /// <summary>Gets the orthogonalized screen-up direction.</summary>
    public Vector3 Up { get; }

    /// <summary>Constructs a target-facing pose without overflowing the subtraction of finite endpoints.</summary>
    /// <param name="position">Eye position in document coordinates.</param>
    /// <param name="target">Distinct focus point in the same coordinates.</param>
    /// <param name="upHint">Nonparallel roll reference; top-down views must provide an appropriate hint.</param>
    /// <returns>A new pose retaining the exact supplied eye position.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Inputs do not define a finite, nonparallel camera basis.</exception>
    public static CameraPose LookAt(Vector3 position, Vector3 target, Vector3 upHint)
    {
        CameraMath.RequireFinite(position, nameof(position));
        CameraMath.RequireFinite(target, nameof(target));
        return new CameraPose(position, (double)target.X - position.X, (double)target.Y - position.Y,
            (double)target.Z - position.Z, upHint, nameof(target));
    }
}
