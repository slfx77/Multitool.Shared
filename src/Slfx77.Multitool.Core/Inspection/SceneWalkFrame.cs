using System.Numerics;

namespace Slfx77.Multitool.Core.Inspection;

/// <summary>An eye-relative orthonormal scratch frame whose third axis is the caller's world-up direction.</summary>
internal readonly struct SceneWalkFrame
{
    private readonly SceneWalkVector _right;
    private readonly SceneWalkVector _forward;

    /// <summary>Normalizes explicit world up and chooses a stable perpendicular pair without assuming a game axis.</summary>
    internal SceneWalkFrame(Vector3 eye, Vector3 worldUp)
    {
        Eye = SceneWalkVector.From(eye);
        Up = SceneWalkVector.From(worldUp).Normalized();
        SceneWalkVector helper;
        if (Math.Abs(Up.X) <= Math.Abs(Up.Y) && Math.Abs(Up.X) <= Math.Abs(Up.Z))
        {
            helper = new SceneWalkVector(1, 0, 0);
        }
        else if (Math.Abs(Up.Y) <= Math.Abs(Up.Z))
        {
            helper = new SceneWalkVector(0, 1, 0);
        }
        else
        {
            helper = new SceneWalkVector(0, 0, 1);
        }

        _right = SceneWalkVector.Cross(helper, Up).Normalized();
        _forward = SceneWalkVector.Cross(Up, _right).Normalized();
    }

    /// <summary>The exact Float32 eye promoted before source-point subtraction.</summary>
    internal SceneWalkVector Eye { get; }

    /// <summary>The normalized caller-defined vertical direction.</summary>
    internal SceneWalkVector Up { get; }

    /// <summary>Projects one borrowed world point to scratch horizontal coordinates and signed height relative to the eye.</summary>
    internal SceneWalkVector Project(Vector3 point)
    {
        return ProjectDirection(SceneWalkVector.From(point) - Eye);
    }

    /// <summary>Projects an offset without adding or subtracting the world origin.</summary>
    internal SceneWalkVector ProjectDirection(SceneWalkVector direction)
    {
        return new SceneWalkVector(SceneWalkVector.Dot(direction, _right), SceneWalkVector.Dot(direction, _forward),
            SceneWalkVector.Dot(direction, Up));
    }

    /// <summary>Reconstructs a horizontal world displacement; scratch height is deliberately excluded.</summary>
    internal SceneWalkVector ToWorld(SceneWalkVector horizontal)
    {
        return _right * horizontal.X + _forward * horizontal.Y;
    }
}
