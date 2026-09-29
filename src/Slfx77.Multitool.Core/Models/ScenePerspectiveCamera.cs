// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Retains an authored perspective projection without imposing interactive viewer limits.</summary>
public sealed record ScenePerspectiveCamera
{
    /// <summary>Retains exact source lens values; structural validation checks their numeric domains.</summary>
    /// <param name="verticalFieldOfViewRadians">The full vertical field of view in radians.</param>
    /// <param name="nearPlane">The positive near clipping distance in source units.</param>
    /// <param name="farPlane">The farther clipping distance, or null for an infinite projection.</param>
    /// <param name="aspectRatio">The positive width-to-height ratio, or null for the viewport's ratio.</param>
    /// <param name="extrasJson">Optional object-shaped lens metadata, independent of camera metadata.</param>
    /// <exception cref="ArgumentException">Metadata is not a JSON object.</exception>
    /// <exception cref="System.Text.Json.JsonException">Metadata is malformed.</exception>
    public ScenePerspectiveCamera(double verticalFieldOfViewRadians, double nearPlane,
        double? farPlane = null, double? aspectRatio = null, string? extrasJson = null)
    {
        VerticalFieldOfViewRadians = verticalFieldOfViewRadians;
        NearPlane = nearPlane;
        FarPlane = farPlane;
        AspectRatio = aspectRatio;
        ExtrasJson = SceneCollections.Extras(extrasJson);
    }

    /// <summary>The full vertical field of view in radians; unusual positive authored angles remain exact.</summary>
    public double VerticalFieldOfViewRadians { get; }

    /// <summary>The positive near clipping distance in source units.</summary>
    public double NearPlane { get; }

    /// <summary>The farther clipping distance, or null for an infinite projection.</summary>
    public double? FarPlane { get; }

    /// <summary>The positive width-to-height ratio, or null for a viewport-dependent ratio.</summary>
    public double? AspectRatio { get; }

    /// <summary>Exact object-shaped lens metadata, independent of the camera's metadata.</summary>
    public string? ExtrasJson { get; }
}
