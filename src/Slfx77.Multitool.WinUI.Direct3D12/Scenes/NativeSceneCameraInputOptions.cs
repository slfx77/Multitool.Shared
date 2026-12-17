using System.Numerics;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Explicit fixed-up mouse policy and named-view document axes without movement-unit inference.</summary>
/// <remarks>
///     Left orbits and middle/right pan. Ctrl/Shift optionally swap those actions at press time.
///     Movement units and collision capabilities are supplied separately when binding camera input.
/// </remarks>
public sealed class NativeSceneCameraInputOptions
{
    /// <summary>Validates the complete mouse policy before native event subscriptions exist.</summary>
    /// <param name="worldUp">Finite nonzero fixed roll reference in document coordinates.</param>
    /// <param name="minimumPolarAngle">Positive lower angle from world up, in radians.</param>
    /// <param name="maximumPolarAngle">Upper angle, below pi and greater than the minimum.</param>
    /// <param name="orbitRadiansPerHeight">Positive radians for a drag of one viewport height.</param>
    /// <param name="wheelFactorPerDetent">Distance/height multiplier between zero and one for a positive 120-unit detent.</param>
    /// <param name="dragThresholdDip">Positive distance in layout units separating a left click from a drag.</param>
    /// <param name="swapPanWithControlOrShift">Whether either modifier swaps orbit and pan at press time.</param>
    /// <param name="namedViewFront">
    ///     Optional document front for named views, projected perpendicular to world up.
    ///     Without an adapter axis, use +Z unless nearly parallel to up, then +Y.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">An axis or policy interval is invalid.</exception>
    public NativeSceneCameraInputOptions(Vector3 worldUp, double minimumPolarAngle,
        double maximumPolarAngle, double orbitRadiansPerHeight, double wheelFactorPerDetent,
        double dragThresholdDip, bool swapPanWithControlOrShift, Vector3? namedViewFront = null)
    {
        WorldUp = Normalize(worldUp);
        var front = namedViewFront ?? (Math.Abs(WorldUp.Z) < 0.9f ? Vector3.UnitZ : Vector3.UnitY);
        NamedViewFront = new CameraPose(Vector3.Zero, WorldUp, front).Up;
        if (!double.IsFinite(minimumPolarAngle) || minimumPolarAngle <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(minimumPolarAngle));
        }

        if (!double.IsFinite(maximumPolarAngle) || maximumPolarAngle >= Math.PI ||
            maximumPolarAngle <= minimumPolarAngle)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumPolarAngle));
        }

        if (!double.IsFinite(orbitRadiansPerHeight) || orbitRadiansPerHeight <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(orbitRadiansPerHeight));
        }

        if (!double.IsFinite(wheelFactorPerDetent) || wheelFactorPerDetent <= 0 || wheelFactorPerDetent >= 1)
        {
            throw new ArgumentOutOfRangeException(nameof(wheelFactorPerDetent));
        }

        if (!double.IsFinite(dragThresholdDip) || dragThresholdDip <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(dragThresholdDip));
        }

        MinimumPolarAngle = minimumPolarAngle;
        MaximumPolarAngle = maximumPolarAngle;
        OrbitRadiansPerHeight = orbitRadiansPerHeight;
        WheelFactorPerDetent = wheelFactorPerDetent;
        DragThresholdDip = dragThresholdDip;
        SwapPanWithControlOrShift = swapPanWithControlOrShift;
    }

    /// <summary>Gets the normalized fixed world-up hint.</summary>
    public Vector3 WorldUp { get; }

    /// <summary>Gets the normalized front axis perpendicular to world up, independent of the initial orbit eye.</summary>
    public Vector3 NamedViewFront { get; }

    /// <summary>Gets the inclusive lower polar bound in radians.</summary>
    public double MinimumPolarAngle { get; }

    /// <summary>Gets the inclusive upper polar bound in radians.</summary>
    public double MaximumPolarAngle { get; }

    /// <summary>Gets the angular gain per viewport height.</summary>
    public double OrbitRadiansPerHeight { get; }

    /// <summary>Gets the positive wheel detent multiplier.</summary>
    public double WheelFactorPerDetent { get; }

    /// <summary>Gets the left-drag threshold in DIPs.</summary>
    public double DragThresholdDip { get; }

    /// <summary>Gets whether Ctrl/Shift swaps the initiating mouse action.</summary>
    public bool SwapPanWithControlOrShift { get; }

    /// <summary>Normalizes an arbitrary finite scale without Float32 length overflow.</summary>
    /// <param name="value">The explicit caller-supplied axis.</param>
    /// <returns>A finite Float32 unit direction.</returns>
    private static Vector3 Normalize(Vector3 value)
    {
        if (!float.IsFinite(value.X) || !float.IsFinite(value.Y) || !float.IsFinite(value.Z))
        {
            throw new ArgumentOutOfRangeException(nameof(value));
        }

        var scale = Math.Max(Math.Abs((double)value.X), Math.Max(Math.Abs((double)value.Y), Math.Abs((double)value.Z)));
        if (scale == 0)
        {
            throw new ArgumentOutOfRangeException(nameof(value));
        }

        var x = value.X / scale;
        var y = value.Y / scale;
        var z = value.Z / scale;
        var length = Math.Sqrt(x * x + y * y + z * z);
        return new Vector3((float)(x / length), (float)(y / length), (float)(z / length));
    }
}
