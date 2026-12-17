// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Names consecutive raw components of an attribute stream or placement stream a palette light program reads.</summary>
/// <remarks>
///     Values are read raw: a non-normalized stream, scale one, no color-space decode. Int32 components stay integers;
///     a Float32 component read as a value is floored. A Vertex input selects one to four components of a Vertex-domain
///     stream of at most four components (the stream is bound whole); Face and PlacementFace inputs select one to
///     sixteen components of one per-triangle tuple. The name is the stream's exact name, compared ordinally.
/// </remarks>
public sealed class ScenePaletteLightInput
{
    /// <summary>The most components a Vertex input's stream may have: one native vertex element.</summary>
    public const int MaximumVertexComponents = 4;

    /// <summary>Retains a raw stream selection.</summary>
    /// <param name="name">The exact, nonblank stream name.</param>
    /// <param name="domain">Where the stream lives.</param>
    /// <param name="componentType">Int32 or Float32; PlacementFace streams are Int32.</param>
    /// <param name="firstComponent">The first selected component, zero or more.</param>
    /// <param name="componentCount">The selected component count: 1 to 4 for Vertex, 1 to 16 otherwise.</param>
    /// <exception cref="ArgumentException">The name is blank.</exception>
    /// <exception cref="ArgumentOutOfRangeException">An enumeration, type or component range is invalid.</exception>
    public ScenePaletteLightInput(string name, ScenePaletteLightInputDomain domain,
        SceneAttributeComponentType componentType, int firstComponent = 0, int componentCount = 1)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (!Enum.IsDefined(domain))
        {
            throw new ArgumentOutOfRangeException(nameof(domain));
        }

        if (componentType is not (SceneAttributeComponentType.Int32 or SceneAttributeComponentType.Float32))
        {
            throw new ArgumentOutOfRangeException(nameof(componentType),
                "A palette light input reads Int32 or Float32 components.");
        }

        if (domain == ScenePaletteLightInputDomain.PlacementFace && componentType != SceneAttributeComponentType.Int32)
        {
            throw new ArgumentOutOfRangeException(nameof(componentType),
                "A placement-face input reads Int32 components.");
        }

        ArgumentOutOfRangeException.ThrowIfNegative(firstComponent);
        var limit = domain == ScenePaletteLightInputDomain.Vertex
            ? MaximumVertexComponents
            : SceneAttributeStream.MaximumComponents;
        if (componentCount < 1 || firstComponent + componentCount > limit)
        {
            throw new ArgumentOutOfRangeException(nameof(componentCount),
                "The selected components exceed the input domain's component limit.");
        }

        Name = name;
        Domain = domain;
        ComponentType = componentType;
        FirstComponent = firstComponent;
        ComponentCount = componentCount;
    }

    /// <summary>The exact stream name.</summary>
    public string Name { get; }

    /// <summary>Where the stream lives.</summary>
    public ScenePaletteLightInputDomain Domain { get; }

    /// <summary>Int32 or Float32.</summary>
    public SceneAttributeComponentType ComponentType { get; }

    /// <summary>The first selected component.</summary>
    public int FirstComponent { get; }

    /// <summary>The number of selected components.</summary>
    public int ComponentCount { get; }

    /// <summary>Selects one component of this input as a scalar input.</summary>
    /// <param name="offset">The component offset within this selection.</param>
    /// <returns>A one-component input on the same stream.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The offset is outside this selection.</exception>
    public ScenePaletteLightInput Component(int offset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(offset, ComponentCount);
        return new ScenePaletteLightInput(Name, Domain, ComponentType, FirstComponent + offset);
    }

    /// <summary>Writes the canonical form.</summary>
    /// <param name="writer">The digest writer.</param>
    internal void Write(ScenePaletteLightCanonicalWriter writer)
    {
        writer.Section("input");
        writer.WriteString(Name);
        writer.WriteInt32((int)Domain);
        writer.WriteInt32((int)ComponentType);
        writer.WriteInt32(FirstComponent);
        writer.WriteInt32(ComponentCount);
    }
}
