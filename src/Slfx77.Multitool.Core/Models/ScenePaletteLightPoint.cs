// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>One evaluation point of a palette light program: a vertex, a pixel or an instance, with its inputs.</summary>
/// <remarks>
///     Positions are float32 engine-frame coordinates, the values the shader holds; the view depth is in engine units
///     along the uncorrected camera's forward axis. <see cref="Inputs" /> receives an input and the absolute component
///     index within its stream (the input's first component plus the offset) and returns that raw component for this
///     point (a vertex's tuple, the triangle's tuple, or the placement's tuple), as float64: Int32 values exactly, Float32
///     values unchanged.
/// </remarks>
public readonly struct ScenePaletteLightPoint
{
    /// <summary>The bound applied to every floored coordinate and depth before integer arithmetic.</summary>
    public const long IntegerBound = (1L << 24) - 1;

    /// <summary>Retains a point.</summary>
    /// <param name="position">The engine-frame position.</param>
    /// <param name="viewDepth">The engine view depth.</param>
    /// <param name="eye">The uncorrected eye in the engine frame.</param>
    /// <param name="inputs">Reads one component of an input, or null for a point without inputs.</param>
    /// <param name="placement">The drawn instance's placement record, or null.</param>
    public ScenePaletteLightPoint(Vector3 position, float viewDepth, Vector3 eye,
        Func<ScenePaletteLightInput, int, double>? inputs = null, ScenePaletteLightPlacement? placement = null)
    {
        Position = position;
        ViewDepth = viewDepth;
        Eye = eye;
        Inputs = inputs;
        Placement = placement;
    }

    /// <summary>The engine-frame position.</summary>
    public Vector3 Position { get; }

    /// <summary>The engine view depth.</summary>
    public float ViewDepth { get; }

    /// <summary>The uncorrected eye in the engine frame.</summary>
    public Vector3 Eye { get; }

    /// <summary>Reads one raw input component, or null.</summary>
    public Func<ScenePaletteLightInput, int, double>? Inputs { get; }

    /// <summary>The placement record, or null.</summary>
    public ScenePaletteLightPlacement? Placement { get; }

    /// <summary>The instance point of a node: its uncorrected world origin plus a local offset, seen from a camera.</summary>
    /// <param name="environment">The environment, for the engine mapping and scale.</param>
    /// <param name="nodeWorld">The node's uncorrected world matrix (row vectors).</param>
    /// <param name="localOffset">The row's node-local offset.</param>
    /// <param name="eyeWorld">The uncorrected eye.</param>
    /// <param name="forwardWorld">The uncorrected unit forward axis.</param>
    /// <param name="placement">The placement record, or null.</param>
    /// <returns>The point; view depth = dot(P - eye, forward) times the engine scale, in float32.</returns>
    public static ScenePaletteLightPoint ForInstance(ScenePaletteLightEnvironment environment, Matrix4x4 nodeWorld,
        Vector3 localOffset, Vector3 eyeWorld, Vector3 forwardWorld, ScenePaletteLightPlacement? placement = null)
    {
        ArgumentNullException.ThrowIfNull(environment);
        var world = Vector3.Transform(localOffset, nodeWorld);
        var depth = Vector3.Dot(world - eyeWorld, forwardWorld) * (float)environment.EngineScale;
        return new ScenePaletteLightPoint(environment.ToEngine(world), depth, environment.ToEngine(eyeWorld), null,
            placement);
    }

    /// <summary>Floors a coordinate to the integer domain, clamped to the integer bound.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The floored, bounded integer.</returns>
    public static long FloorBounded(double value)
    {
        if (double.IsNaN(value))
        {
            return 0;
        }

        return (long)Math.Clamp(Math.Floor(value), -IntegerBound, IntegerBound);
    }
}
