// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Core.Worlds;

/// <summary>Restores, after <see cref="WorldSceneSourceLowering" />, the attribute streams palette light programs select.</summary>
/// <remarks>
///     <para>
///         The source lowering drops every attribute stream of a world model, because no stock draw reads one. A palette
///         light program reads named Vertex and Face streams through its route, so this restores exactly the streams each
///         programmed primitive's material selects, and, when a Face stream returns, the primitive's face list (the
///         triangle list a Face stream is indexed by). Every other stream stays dropped, and primitives without a program
///         are the lowering's output unchanged.
///     </para>
///     <para>
///         The restore requires the lowered primitive to keep the source's vertex count and triangle indices exactly, so
///         a restored tuple still belongs to its vertex or triangle; a mismatch, a missing stream, or a name that matches
///         more than one stream of the domain is a named error. A composed document carrying restored streams needs a
///         draw route factory, which enables Shared's structurally validated source-geometry retention; without one,
///         pose admission refuses it, so a consumer that emits programs and forgets the route fails loudly.
///     </para>
/// </remarks>
public static class WorldScenePaletteLightStreams
{
    /// <summary>Restores the selected streams onto a lowered model.</summary>
    /// <param name="lowering">The lowering, whose source is the model as loaded.</param>
    /// <param name="cancellationToken">Checked between primitives.</param>
    /// <returns>The lowered document, or a copy with the selected streams restored.</returns>
    /// <exception cref="ArgumentNullException">The lowering is null.</exception>
    /// <exception cref="InvalidDataException">A selected stream is missing, ambiguous or no longer fits its primitive.</exception>
    /// <exception cref="OperationCanceledException">The restore is canceled.</exception>
    public static ModelDocument Restore(WorldSceneSourceLowering lowering,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(lowering);
        var source = lowering.Source;
        var lowered = lowering.Document;
        if (!lowering.IsLowered)
        {
            return lowered;
        }

        var label = lowering.ModelKey ?? source.Name;
        SceneMesh[]? meshes = null;
        for (var meshIndex = 0; meshIndex < lowered.Meshes.Count; meshIndex++)
        {
            var mesh = lowered.Meshes[meshIndex];
            ScenePrimitive[]? primitives = null;
            for (var primitiveIndex = 0; primitiveIndex < mesh.Primitives.Count; primitiveIndex++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var primitive = mesh.Primitives[primitiveIndex];
                if (primitive.MaterialIndex is not { } materialIndex ||
                    lowered.Materials[materialIndex].Source?.PaletteLight is not { } program)
                {
                    continue;
                }

                var original = source.Meshes[meshIndex].Primitives[primitiveIndex];
                var restored = RestorePrimitive(original, primitive, program,
                    $"{label}, mesh {meshIndex} primitive {primitiveIndex}");
                if (ReferenceEquals(restored, primitive))
                {
                    continue;
                }

                primitives ??= [.. mesh.Primitives];
                primitives[primitiveIndex] = restored;
            }

            if (primitives is null)
            {
                continue;
            }

            meshes ??= [.. lowered.Meshes];
            meshes[meshIndex] = new SceneMesh(mesh.Name, primitives, mesh.ExtrasJson, mesh.MorphWeights);
        }

        if (meshes is null)
        {
            return lowered;
        }

        return new ModelDocument(lowered.SourceFormat, lowered.Name, lowered.Scenes, lowered.Nodes, meshes,
                lowered.Materials, lowered.Images, lowered.Samplers, lowered.Animations, lowered.DefaultSceneIndex,
                lowered.SourceIdentity, lowered.ExtrasJson, lowered.Skins, lowered.Diagnostics, lowered.Units,
                lowered.SourceBasis, lowered.NativeStates, lowered.LayerSets, lowered.Palettes, lowered.Cameras)
            { SourceProvenance = lowered.SourceProvenance, ReflectedFaces = lowered.ReflectedFaces };
    }

    /// <summary>Restores one primitive's selected streams.</summary>
    /// <param name="original">The source primitive.</param>
    /// <param name="lowered">The lowered primitive.</param>
    /// <param name="program">The material's program.</param>
    /// <param name="label">Where the primitive is, for errors.</param>
    /// <returns>The restored primitive, or the lowered one when the program selects no stream.</returns>
    /// <exception cref="InvalidDataException">A selected stream cannot be restored exactly.</exception>
    private static ScenePrimitive RestorePrimitive(ScenePrimitive original, ScenePrimitive lowered,
        ScenePaletteLightProgram program, string label)
    {
        var wanted = new List<(string Name, SceneAttributeDomain Domain)>();
        foreach (var input in program.Inputs())
        {
            if (input.Domain == ScenePaletteLightInputDomain.PlacementFace)
            {
                continue;
            }

            var domain = input.Domain == ScenePaletteLightInputDomain.Vertex
                ? SceneAttributeDomain.Vertex
                : SceneAttributeDomain.Face;
            if (!wanted.Contains((input.Name, domain)))
            {
                wanted.Add((input.Name, domain));
            }
        }

        if (wanted.Count == 0)
        {
            return lowered;
        }

        if (original.Vertices.Count != lowered.Vertices.Count || !original.Indices.SequenceEqual(lowered.Indices))
        {
            throw new InvalidDataException(
                $"{label}: the source lowering changed the vertex or triangle order, so its palette light streams cannot be restored.");
        }

        var streams = new List<SceneAttributeStream>();
        var faces = false;
        foreach (var (name, domain) in wanted)
        {
            var matches = original.Attributes.Where(stream =>
                stream.Domain == domain && string.Equals(stream.Name, name, StringComparison.Ordinal)).ToArray();
            if (matches.Length != 1)
            {
                throw new InvalidDataException(
                    $"{label}: the palette light {domain} stream {name} matches {matches.Length} source streams, not one.");
            }

            streams.Add(matches[0]);
            faces |= domain == SceneAttributeDomain.Face;
        }

        if (faces && original.Faces is null)
        {
            throw new InvalidDataException($"{label}: a palette light Face stream needs the source's face list.");
        }

        return new ScenePrimitive(lowered.Name, lowered.Vertices, lowered.Indices, lowered.MaterialIndex,
            lowered.ColorEncoding, lowered.MorphTargets, lowered.ExtrasJson, lowered.SkinInfluences, lowered.Tangents,
            lowered.AdditionalTextureCoordinates, lowered.NormalMode)
        {
            Purpose = lowered.Purpose,
            Attributes = streams,
            Faces = faces ? original.Faces : null
        };
    }
}
