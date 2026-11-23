// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>The moment a palette light bake evaluates at: no camera, or one stated uncorrected camera.</summary>
public sealed class ScenePaletteLightBakeMoment
{
    /// <summary>Retains a moment.</summary>
    /// <param name="eye">The uncorrected eye in world space, or null for Static.</param>
    /// <param name="forward">The unit forward axis in world space.</param>
    private ScenePaletteLightBakeMoment(Vector3? eye, Vector3 forward)
    {
        Eye = eye;
        Forward = forward;
    }

    /// <summary>No camera: eye-attached lights, eye ranges, view-depth terms, grid bonuses and posts are dropped.</summary>
    public static ScenePaletteLightBakeMoment Static { get; } = new(null, Vector3.Zero);

    /// <summary>The uncorrected eye, or null for Static.</summary>
    public Vector3? Eye { get; }

    /// <summary>The unit forward axis.</summary>
    public Vector3 Forward { get; }

    /// <summary>Whether the moment has no camera.</summary>
    public bool IsStatic => Eye is null;

    /// <summary>A moment seen from one uncorrected camera.</summary>
    /// <param name="eye">The eye in world space.</param>
    /// <param name="forward">The forward axis in world space; it is normalized.</param>
    /// <returns>The moment.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A value is nonfinite or the forward axis is zero.</exception>
    public static ScenePaletteLightBakeMoment AtEye(Vector3 eye, Vector3 forward)
    {
        if (!float.IsFinite(eye.X) || !float.IsFinite(eye.Y) || !float.IsFinite(eye.Z))
        {
            throw new ArgumentOutOfRangeException(nameof(eye));
        }

        var length = forward.Length();
        if (!float.IsFinite(length) || length == 0)
        {
            throw new ArgumentOutOfRangeException(nameof(forward));
        }

        return new ScenePaletteLightBakeMoment(eye, forward / length);
    }
}
