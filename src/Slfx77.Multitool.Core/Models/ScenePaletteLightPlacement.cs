// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>The palette light inputs of one composed placement: its own lights and per-triangle tuples.</summary>
/// <remarks>
///     <para>
///         A placement is identified by its full occurrence identity, the world instance id AND the placement ordinal,
///         exactly as the world composer names the placement's root node ("{InstanceId:X16}#{Ordinal}",
///         <c>Slfx77.Multitool.Core.Worlds.WorldScenePlacementName</c>). The instance id alone is not unique: a world can
///         place one instance id more than once, and each occurrence keeps its own record.
///     </para>
///     <para>
///         Composition shares a model's meshes and attribute buffers among its placements, so values that differ per
///         placement (a light registration, mesh-frame lights) live here, never on the shared geometry.
///     </para>
/// </remarks>
public sealed class ScenePaletteLightPlacement
{
    /// <summary>The most lights one placement lists.</summary>
    public const int MaximumLights = 4096;

    /// <summary>Retains a placement record.</summary>
    /// <param name="instanceId">The world instance id.</param>
    /// <param name="ordinal">The nonnegative placement ordinal the composer appends.</param>
    /// <param name="lights">The placement's lights in its own mesh frame and engine units, in registration order.</param>
    /// <param name="streams">Per-triangle Int32 tuples by mesh name, primitive index and stream name.</param>
    /// <exception cref="ArgumentException">A collection holds null, too many lights, or a repeated stream key.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The ordinal is negative.</exception>
    public ScenePaletteLightPlacement(ulong instanceId, int ordinal, IEnumerable<ScenePaletteLight>? lights = null,
        IEnumerable<ScenePaletteLightPlacementStream>? streams = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(ordinal);
        var copy = (lights ?? []).Take(MaximumLights + 1).ToArray();
        if (copy.Length > MaximumLights || copy.Any(static light => light is null))
        {
            throw new ArgumentException("A placement lists at most 4,096 non-null lights.", nameof(lights));
        }

        var faces = (streams ?? []).ToArray();
        var keys = new HashSet<(string, int, string)>();
        foreach (var stream in faces)
        {
            if (stream is null)
            {
                throw new ArgumentException("A placement stream cannot be null.", nameof(streams));
            }

            if (!keys.Add((stream.MeshName, stream.PrimitiveIndex, stream.Name)))
            {
                throw new ArgumentException("A placement stream key repeats.", nameof(streams));
            }
        }

        InstanceId = instanceId;
        Ordinal = ordinal;
        Lights = Array.AsReadOnly(copy);
        Streams = Array.AsReadOnly(faces);
    }

    /// <summary>The world instance id.</summary>
    public ulong InstanceId { get; }

    /// <summary>The placement ordinal.</summary>
    public int Ordinal { get; }

    /// <summary>The placement's lights in its mesh frame.</summary>
    public IReadOnlyList<ScenePaletteLight> Lights { get; }

    /// <summary>The per-triangle tuples.</summary>
    public IReadOnlyList<ScenePaletteLightPlacementStream> Streams { get; }

    /// <summary>Finds one stream.</summary>
    /// <param name="meshName">The exact mesh name.</param>
    /// <param name="primitiveIndex">The primitive index within the mesh.</param>
    /// <param name="name">The exact stream name.</param>
    /// <returns>The stream, or null.</returns>
    public ScenePaletteLightPlacementStream? FindStream(string meshName, int primitiveIndex, string name)
    {
        foreach (var stream in Streams)
        {
            if (stream.PrimitiveIndex == primitiveIndex &&
                string.Equals(stream.MeshName, meshName, StringComparison.Ordinal) &&
                string.Equals(stream.Name, name, StringComparison.Ordinal))
            {
                return stream;
            }
        }

        return null;
    }

    /// <summary>Writes the canonical form.</summary>
    /// <param name="writer">The digest writer.</param>
    internal void Write(ScenePaletteLightCanonicalWriter writer)
    {
        writer.Section("placement");
        writer.WriteUInt64(InstanceId);
        writer.WriteInt32(Ordinal);
        writer.WriteInt32(Lights.Count);
        foreach (var light in Lights)
        {
            light.Write(writer);
        }

        writer.WriteInt32(Streams.Count);
        foreach (var stream in Streams)
        {
            stream.Write(writer);
        }
    }
}
