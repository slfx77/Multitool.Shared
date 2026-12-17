// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Retains an authored orthographic projection, including legal signed source magnitudes.</summary>
public sealed record SceneOrthographicCamera
{
    /// <summary>Retains exact source lens values; structural validation checks their numeric domains.</summary>
    /// <param name="xMagnitude">The nonzero horizontal half extent in source units.</param>
    /// <param name="yMagnitude">The nonzero vertical half extent in source units.</param>
    /// <param name="nearPlane">The nonnegative near clipping distance in source units.</param>
    /// <param name="farPlane">The clipping distance strictly beyond the near plane.</param>
    /// <param name="extrasJson">Optional object-shaped lens metadata, independent of camera metadata.</param>
    /// <exception cref="ArgumentException">Metadata is not a JSON object.</exception>
    /// <exception cref="System.Text.Json.JsonException">Metadata is malformed.</exception>
    public SceneOrthographicCamera(double xMagnitude, double yMagnitude, double nearPlane,
        double farPlane, string? extrasJson = null)
    {
        XMagnitude = xMagnitude;
        YMagnitude = yMagnitude;
        NearPlane = nearPlane;
        FarPlane = farPlane;
        ExtrasJson = SceneCollections.Extras(extrasJson);
    }

    /// <summary>The nonzero horizontal half extent in source units.</summary>
    public double XMagnitude { get; }

    /// <summary>The nonzero vertical half extent in source units.</summary>
    public double YMagnitude { get; }

    /// <summary>The nonnegative near clipping distance in source units.</summary>
    public double NearPlane { get; }

    /// <summary>The clipping distance strictly beyond the near plane.</summary>
    public double FarPlane { get; }

    /// <summary>Exact object-shaped lens metadata, independent of the camera's metadata.</summary>
    public string? ExtrasJson { get; }
}
