// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Checks PS1 GPU programs against their document.</summary>
/// <remarks>
///     <para>
///         The rules: a document with one program draws every material through one (a mixed document has no PS1 GPU
///         route); every program keeps one <see cref="ScenePs1GpuProgram.DisplayTarget" />; a program with a blend rate
///         is display-encoded, as the PS1 GPU blends frame-buffer values; a program's material has no palette light
///         program and its texture reads coordinate set 0 with no transform at level 0 nearest; every primitive drawn
///         by a program carries both vertex streams with the program's layout.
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
        for (var index = 0; index < programs.Length; index++)
        {
            var material = document.Materials[index];
            if (programs[index] is not { } program)
            {
                problems.Add($"Material {index} ({material.Name}) has no PS1 GPU program in a document drawn by one.");
                continue;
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

            if (material.Texture is { } binding && ((uint)binding.SamplerIndex >= (uint)document.Samplers.Count ||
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

                if (!HasStream(primitive, ScenePs1GpuProgram.PacketColorSemantic, 4) ||
                    !HasStream(primitive, ScenePs1GpuProgram.PrimitiveFlagsSemantic, 3))
                {
                    problems.Add(
                        $"Mesh {meshIndex} primitive {primitiveIndex} lacks the PS1 GPU packet colour or primitive flag stream.");
                }
            }
        }

        CheckOrdering(document, problems);
        return problems;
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
