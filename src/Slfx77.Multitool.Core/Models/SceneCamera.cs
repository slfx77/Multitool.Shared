// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>An indexed authored camera definition, placed by nodes and independent of interactive viewer state.</summary>
/// <remarks>
///     The camera looks along local negative Z with local positive Y up. A node attachment supplies
///     its exact transform and identity. Structural validation requires exactly one lens.
/// </remarks>
public sealed class SceneCamera
{
    /// <summary>Retains the authored label, lens and metadata without deriving viewer settings or a default placement.</summary>
    /// <param name="name">The source label; repeated or empty names do not identify cameras.</param>
    /// <param name="perspective">The perspective lens, or null for an orthographic camera.</param>
    /// <param name="orthographic">The orthographic lens, or null for a perspective camera.</param>
    /// <param name="extrasJson">Optional object-shaped camera metadata, independent of lens metadata.</param>
    /// <exception cref="ArgumentNullException">The name is null.</exception>
    /// <exception cref="ArgumentException">Metadata is not a JSON object.</exception>
    /// <exception cref="System.Text.Json.JsonException">Metadata is malformed.</exception>
    public SceneCamera(string name, ScenePerspectiveCamera? perspective = null,
        SceneOrthographicCamera? orthographic = null, string? extrasJson = null)
    {
        ArgumentNullException.ThrowIfNull(name);
        Name = name;
        Perspective = perspective;
        Orthographic = orthographic;
        ExtrasJson = SceneCollections.Extras(extrasJson);
    }

    /// <summary>The authored label; exact table indices supply identity.</summary>
    public string Name { get; }

    /// <summary>The perspective lens, or null for an orthographic camera.</summary>
    public ScenePerspectiveCamera? Perspective { get; }

    /// <summary>The orthographic lens, or null for a perspective camera.</summary>
    public SceneOrthographicCamera? Orthographic { get; }

    /// <summary>Exact object-shaped camera metadata.</summary>
    public string? ExtrasJson { get; }
}
