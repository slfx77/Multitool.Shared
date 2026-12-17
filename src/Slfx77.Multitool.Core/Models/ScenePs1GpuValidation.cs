// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Checks PS1 GPU programs against their document.</summary>
/// <remarks>
///     <para>
///         The rules: a document with one program draws every material through one (a mixed document has no PS1 GPU
///         route); every program keeps one <see cref="ScenePs1GpuProgram.Kind" /> and one
///         <see cref="ScenePs1GpuProgram.DisplayTarget" />; a program with a blend rate is display-encoded, as the PS1
///         GPU blends frame-buffer values; a program's material has no palette light program and its texture reads
///         coordinate set 0 with no transform, at level 0 nearest for a packet program; every primitive drawn by a
///         packet program carries both vertex streams with the program's layout.
///     </para>
///     <para>
///         A <see cref="ScenePs1GpuSurfaceKind.Display" /> program reads COLOR_0, so its primitives need neither stream,
///         and its texture goes through the material's own sampler, as NeversoftMultitool's v6 route binds it. Its
///         material is Opaque, or Mask over a texture (the cutoff reads the texel), with a BaseColor factor of one, which
///         the program does not read; its primitives' COLOR_0 lies in [0, 1] with W 1, as the original's 8-bit colours
///         do; and its primitives carry no ordering and are neither skinned nor morphed, as that route draws rigid
///         surfaces by depth alone. These are the constraints NeversoftMultitool's v6 adapter admits.
///     </para>
///     <para>
///         Ordering (<see cref="ScenePrimitive.Ps1Ordering" />) is all or nothing: when one primitive carries a record,
///         every primitive with triangles does, each covers its triangles, all share one rule, and none is skinned or
///         morphed (its corners would not follow the pose). A record needs PS1 GPU programs, as only their route reads
///         it.
///     </para>
///     <para>
///         The texel classes of a semi-transparent surface's image need its decoded pixels and are checked by the
///         route's plan, which decodes them anyway. <see cref="SceneValidation" /> is unchanged: a document without
///         programs validates as before, and this check runs only where a PS1 GPU route is chosen. Time is linear in
///         materials and primitives; no stream content is read.
///     </para>
/// </remarks>
public static class ScenePs1GpuValidation
{
    /// <summary>Runs every rule and throws on the first problems.</summary>
    /// <param name="document">The document.</param>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    /// <exception cref="InvalidDataException">A rule fails; the message lists every problem found.</exception>
    public static void Validate(ModelDocument document)
    {
        var problems = Check(document);
        if (problems.Count != 0)
        {
            throw new InvalidDataException(string.Join(" ", problems));
        }
    }

    /// <summary>Runs every rule.</summary>
    /// <param name="document">The document.</param>
    /// <returns>The problems, each naming the material or primitive; empty for a document without programs.</returns>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    public static IReadOnlyList<string> Check(ModelDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var problems = new List<string>();
        var programs = document.Materials.Select(static material => material.Source?.Ps1Gpu).ToArray();
        if (programs.All(static program => program is null))
        {
            if (document.Meshes.Any(static mesh => mesh.Primitives.Any(static primitive => primitive.Ps1Ordering is not null)))
            {
                problems.Add("A primitive carries PS1 ordering in a document without PS1 GPU programs.");
            }

            return problems;
        }

        bool? displayTarget = null;
        ScenePs1GpuSurfaceKind? kind = null;
        for (var index = 0; index < programs.Length; index++)
        {
            var material = document.Materials[index];
            if (programs[index] is not { } program)
            {
                problems.Add($"Material {index} ({material.Name}) has no PS1 GPU program in a document drawn by one.");
                continue;
            }

            kind ??= program.Kind;
            if (program.Kind != kind)
            {
                problems.Add($"Material {index} ({material.Name}) mixes PS1 GPU surface kinds ({program.Kind} after {kind}).");
            }

            if (program.Kind == ScenePs1GpuSurfaceKind.Display)
            {
                CheckDisplayMaterial(material, index, problems);
            }

            displayTarget ??= program.DisplayTarget;
            if (program.DisplayTarget != displayTarget)
            {
                problems.Add($"Material {index} ({material.Name}) mixes display-encoded and linear PS1 GPU targets.");
            }

            if (program.BlendRate is not null && !program.DisplayTarget)
            {
                problems.Add(
                    $"Material {index} ({material.Name}) blends by a PS1 rate on linear values; the PS1 GPU blends frame-buffer values.");
            }

            if (material.Source!.PaletteLight is not null)
            {
                problems.Add($"Material {index} ({material.Name}) carries both a PS1 GPU and a palette light program.");
            }

            if (program.Kind == ScenePs1GpuSurfaceKind.Packet && material.Texture is { } binding &&
                ((uint)binding.SamplerIndex >= (uint)document.Samplers.Count ||
                    document.Samplers[binding.SamplerIndex] is not
                    {
                        MinFilter: SceneTextureFilter.Nearest, MagFilter: SceneTextureFilter.Nearest, UsesMipmaps: false
                    }))
            {
                problems.Add($"Material {index} ({material.Name}) does not sample level 0 nearest, as the PS1 GPU does.");
            }

            if (material.Texture is { } addressed &&
                (addressed.TextureCoordinateSet != 0 || addressed.Transform is not null))
            {
                problems.Add(
                    $"Material {index} ({material.Name}) reads texel addresses other than coordinate set 0 untransformed.");
            }
        }

        for (var meshIndex = 0; meshIndex < document.Meshes.Count; meshIndex++)
        {
            var mesh = document.Meshes[meshIndex];
            for (var primitiveIndex = 0; primitiveIndex < mesh.Primitives.Count; primitiveIndex++)
            {
                var primitive = mesh.Primitives[primitiveIndex];
                if (primitive.MaterialIndex is not { } material || (uint)material >= (uint)programs.Length)
                {
                    problems.Add($"Mesh {meshIndex} primitive {primitiveIndex} has no material in a PS1 GPU document.");
                    continue;
                }

                if (programs[material] is { Kind: ScenePs1GpuSurfaceKind.Display })
                {
                    CheckDisplayPrimitive(primitive, meshIndex, primitiveIndex, problems);
                    continue;
                }

                if (!HasStream(primitive, ScenePs1GpuProgram.PacketColorSemantic, 4) ||
                    !HasStream(primitive, ScenePs1GpuProgram.PrimitiveFlagsSemantic, 3))
                {
                    problems.Add(
                        $"Mesh {meshIndex} primitive {primitiveIndex} lacks the PS1 GPU packet colour or primitive flag stream.");
                }
            }
        }

        // A Display document's primitives were each checked for ordering above.
        if (kind != ScenePs1GpuSurfaceKind.Display)
        {
            CheckOrdering(document, problems);
        }

        return problems;
    }

    /// <summary>
    ///     Checks a material a Display program draws: Opaque or Mask, a Mask surface textured, and a BaseColor factor of
    ///     one, as NeversoftMultitool's v6 adapter admits it.
    /// </summary>
    /// <param name="material">The material.</param>
    /// <param name="index">Its index.</param>
    /// <param name="problems">Receives each problem.</param>
    private static void CheckDisplayMaterial(SceneMaterial material, int index, List<string> problems)
    {
        if (material.AlphaMode is not (SceneAlphaMode.Opaque or SceneAlphaMode.Mask))
        {
            problems.Add(
                $"Material {index} ({material.Name}) has the alpha mode {material.AlphaMode}; a Display surface is Opaque or Mask.");
        }

        if (material.AlphaMode == SceneAlphaMode.Mask && material.Texture is null)
        {
            problems.Add(
                $"Material {index} ({material.Name}) is an untextured Mask surface; a Display surface's cutoff reads its texel, so an untextured one is Opaque.");
        }

        if (material.BaseColor != Vector4.One)
        {
            problems.Add(
                $"Material {index} ({material.Name}) has a BaseColor factor other than one; a Display surface draws its COLOR_0 and texel alone.");
        }
    }

    /// <summary>
    ///     Checks a primitive a Display program draws: no ordering, no skin and no morph targets, and every COLOR_0 in
    ///     [0, 1] with W 1 (the first vertex outside is named).
    /// </summary>
    /// <param name="primitive">The primitive.</param>
    /// <param name="meshIndex">Its mesh.</param>
    /// <param name="primitiveIndex">Its index in the mesh.</param>
    /// <param name="problems">Receives each problem.</param>
    private static void CheckDisplayPrimitive(ScenePrimitive primitive, int meshIndex, int primitiveIndex,
        List<string> problems)
    {
        if (primitive.Ps1Ordering is not null)
        {
            problems.Add(
                $"Mesh {meshIndex} primitive {primitiveIndex} carries PS1 ordering on a Display surface, which draws by depth.");
        }

        if (primitive.SkinInfluences is not null || primitive.MorphTargets.Count != 0)
        {
            problems.Add(
                $"Mesh {meshIndex} primitive {primitiveIndex} is skinned or morphed on a Display surface, which draws rigid corners.");
        }

        for (var vertex = 0; vertex < primitive.Vertices.Count; vertex++)
        {
            var color = primitive.Vertices[vertex].Color;
            if (color.W != 1f || !IsUnit(color.X) || !IsUnit(color.Y) || !IsUnit(color.Z))
            {
                problems.Add(
                    $"Mesh {meshIndex} primitive {primitiveIndex} vertex {vertex} has a COLOR_0 outside [0, 1] or a W other than 1; a Display surface's colours are the original's 8-bit colours.");
                break;
            }
        }
    }

    /// <summary>Whether a colour component lies in [0, 1]; NaN does not.</summary>
    /// <param name="value">The component.</param>
    /// <returns>True when it lies in the unit range.</returns>
    private static bool IsUnit(float value)
    {
        return value is >= 0 and <= 1;
    }

    /// <summary>Checks the ordering records of a document drawn by programs.</summary>
    /// <param name="document">The document.</param>
    /// <param name="problems">Receives each problem.</param>
    private static void CheckOrdering(ModelDocument document, List<string> problems)
    {
        var ordered = document.Meshes.Any(static mesh =>
            mesh.Primitives.Any(static primitive => primitive.Ps1Ordering is not null));
        if (!ordered)
        {
            return;
        }

        ScenePs1OrderingRule? rule = null;
        for (var meshIndex = 0; meshIndex < document.Meshes.Count; meshIndex++)
        {
            var mesh = document.Meshes[meshIndex];
            for (var primitiveIndex = 0; primitiveIndex < mesh.Primitives.Count; primitiveIndex++)
            {
                var primitive = mesh.Primitives[primitiveIndex];
                var triangles = primitive.Indices.Count / 3;
                if (primitive.Ps1Ordering is not { } ordering)
                {
                    if (triangles != 0)
                    {
                        problems.Add(
                            $"Mesh {meshIndex} primitive {primitiveIndex} has no PS1 ordering in a document ordered by one.");
                    }

                    continue;
                }

                if (ordering.TriangleCount != triangles)
                {
                    problems.Add(
                        $"Mesh {meshIndex} primitive {primitiveIndex} has {ordering.TriangleCount} PS1 ordering records for {triangles} triangles.");
                }

                rule ??= ordering.Rule;
                if (!rule.Equals(ordering.Rule))
                {
                    problems.Add(
                        $"Mesh {meshIndex} primitive {primitiveIndex} orders by another PS1 ordering-table rule than the document's.");
                }

                if (primitive.SkinInfluences is not null || primitive.MorphTargets.Count != 0)
                {
                    problems.Add(
                        $"Mesh {meshIndex} primitive {primitiveIndex} is skinned or morphed; its PS1 ordering corners would not follow the pose.");
                }
            }
        }
    }

    /// <summary>Whether a primitive carries exactly one per-vertex Float32 stream of the semantic and width.</summary>
    /// <param name="primitive">The primitive.</param>
    /// <param name="semantic">The stream's semantic.</param>
    /// <param name="components">Its component count.</param>
    /// <returns>True for one matching stream covering every vertex.</returns>
    private static bool HasStream(ScenePrimitive primitive, string semantic, int components)
    {
        var streams = primitive.Attributes.Where(stream => stream.Semantic == semantic).ToArray();
        return streams is [{ Domain: SceneAttributeDomain.Vertex, ComponentType: SceneAttributeComponentType.Float32 } stream] &&
               stream.Components == components && stream.Count == primitive.Vertices.Count;
    }
}
