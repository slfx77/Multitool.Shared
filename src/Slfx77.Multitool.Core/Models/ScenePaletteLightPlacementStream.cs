// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;

namespace Slfx77.Multitool.Core.Models;

/// <summary>One named per-triangle Int32 stream of a placement record, for PlacementFace inputs.</summary>
[SuppressMessage("Naming", "CA1711:Identifiers should not have incorrect suffix",
    Justification = "A placement stream is a typed sequence of per-triangle tuples, not a System.IO.Stream.")]
public sealed class ScenePaletteLightPlacementStream
{
    /// <summary>Retains a stream.</summary>
    /// <param name="meshName">The exact name of the mesh, as composed.</param>
    /// <param name="primitiveIndex">The nonnegative primitive index within that mesh.</param>
    /// <param name="name">The nonblank stream name a PlacementFace input selects.</param>
    /// <param name="components">Components per triangle, 1 to 16.</param>
    /// <param name="values">components x triangles values, triangle-major.</param>
    /// <exception cref="ArgumentException">A name is blank or the values do not tile.</exception>
    /// <exception cref="ArgumentOutOfRangeException">An index or count is outside its range.</exception>
    public ScenePaletteLightPlacementStream(string meshName, int primitiveIndex, string name, int components,
        IEnumerable<int> values)
    {
        ArgumentNullException.ThrowIfNull(meshName);
        ArgumentOutOfRangeException.ThrowIfNegative(primitiveIndex);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (components is < 1 or > SceneAttributeStream.MaximumComponents)
        {
            throw new ArgumentOutOfRangeException(nameof(components));
        }

        ArgumentNullException.ThrowIfNull(values);
        var copy = values.ToArray();
        if (copy.Length % components != 0)
        {
            throw new ArgumentException("The values must be whole tuples.", nameof(values));
        }

        MeshName = meshName;
        PrimitiveIndex = primitiveIndex;
        Name = name;
        Components = components;
        Values = Array.AsReadOnly(copy);
    }

    /// <summary>The mesh name.</summary>
    public string MeshName { get; }

    /// <summary>The primitive index.</summary>
    public int PrimitiveIndex { get; }

    /// <summary>The stream name.</summary>
    public string Name { get; }

    /// <summary>Components per triangle.</summary>
    public int Components { get; }

    /// <summary>The values, triangle-major.</summary>
    public IReadOnlyList<int> Values { get; }

    /// <summary>The number of triangles.</summary>
    public int TriangleCount => Values.Count / Components;

    /// <summary>Writes the canonical form.</summary>
    /// <param name="writer">The digest writer.</param>
    internal void Write(ScenePaletteLightCanonicalWriter writer)
    {
        writer.Section("placement-stream");
        writer.WriteString(MeshName);
        writer.WriteInt32(PrimitiveIndex);
        writer.WriteString(Name);
        writer.WriteInt32(Components);
        writer.WriteInt32(Values.Count);
        foreach (var value in Values)
        {
            writer.WriteInt32(value);
        }
    }
}
