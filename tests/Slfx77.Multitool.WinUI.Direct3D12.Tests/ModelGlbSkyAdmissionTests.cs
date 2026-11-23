// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.Media.Models.Import;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Checks actual model-writer sky output against its declared static presentation and native material admission.</summary>
public sealed class ModelGlbSkyAdmissionTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("mt-glb-sky-admission-").FullName;

    /// <summary>Removes only the temporary output directory owned by this test instance.</summary>
    public void Dispose()
    {
        var resolved = Path.GetFullPath(_directory);
        var root = Path.GetFullPath(Path.GetTempPath())
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!resolved.StartsWith(root, StringComparison.OrdinalIgnoreCase) ||
            !Path.GetFileName(resolved).StartsWith("mt-glb-sky-admission-", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Refusing to remove a directory outside this sky test's ownership.");
        }

        Directory.Delete(resolved, true);
    }

    /// <summary>
    ///     The model writer declares sky behavior as degraded static geometry; its saved output must not regain sky
    ///     classification while retaining surface transmission, or degrade an ordinary instance sharing the same mesh.
    /// </summary>
    /// <param name="isSky">Whether the source declares camera-centered sky presentation.</param>
    /// <param name="inherited">Whether the declaration is on the mesh node's parent.</param>
    /// <param name="sharedOrdinaryPlacement">Whether an ordinary placement uses the same source mesh and material.</param>
    [Theory]
    [InlineData(true, false, false)]
    [InlineData(true, true, false)]
    [InlineData(true, false, true)]
    [InlineData(true, true, true)]
    [InlineData(false, false, false)]
    public async Task SavedStaticSkyOutputRemainsAdmissible(bool isSky, bool inherited, bool sharedOrdinaryPlacement)
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document(isSky, inherited, sharedOrdinaryPlacement);
        var sourceNodes = source.Nodes.ToArray();
        var material = source.Materials[0];
        var vertices = source.Meshes[0].Primitives[0].Vertices.ToArray();
        var writer = new ModelGlbWriter();
        var options = new ModelConvertOptions();
        var environment = await writer.PreflightAsync(options.WriterOptions, token);
        var plan = writer.Plan(source, environment, options, token);
        Assert.Same(source, plan.Document);
        var output = Path.Combine(_directory, "static-sky.glb");

        var result = await writer.WriteAsync(new ModelWriteRequest(plan, output), token);
        var restored = SceneGlbImporter.Read(await File.ReadAllBytesAsync(output, token), "saved static sky",
            cancellationToken: token);

        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        var presentationRows = result.Fidelity.Rows.Where(row => row.FeatureId == "presentation/static").ToArray();
        if (isSky)
        {
            var row = Assert.Single(presentationRows);
            Assert.Equal(new SceneElementRef(SceneElementKind.Node, inherited ? 1 : 0), row.Target);
            Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
            Assert.Equal("presentation.static-source-pose", row.ReasonCode);
            Assert.Contains("sky behavior is not reproduced", row.Description, StringComparison.Ordinal);
        }
        else
        {
            Assert.Empty(presentationRows);
        }

        Assert.All(restored.Nodes, node => Assert.Null(node.Presentation));
        Assert.Single(restored.Meshes);
        var first = Assert.Single(restored.Nodes, node => node.Name == "first placement");
        Assert.Equal(0, first.MeshIndex);
        if (sharedOrdinaryPlacement)
        {
            var ordinary = Assert.Single(restored.Nodes, node => node.Name == "ordinary placement");
            Assert.Equal(first.MeshIndex, ordinary.MeshIndex);
            Assert.Equal(source.Nodes[^1].LocalTransform, ordinary.LocalTransform);
        }

        // The importer also appends the glTF implicit default; inspect the surface actually bound to the mesh.
        var materialIndex = Assert.Single(restored.Meshes[0].Primitives).MaterialIndex;
        Assert.True(materialIndex.HasValue);
        var restoredMaterial = restored.Materials[materialIndex.Value];
        Assert.Equal(SceneAlphaMode.Opaque, restoredMaterial.AlphaMode);
        Assert.False(restoredMaterial.Unlit);
        Assert.Equal(1, restoredMaterial.TransmissionFactor);
        Assert.Equal(new Vector3(.25f, .125f, .375f),
            restoredMaterial.EmissiveFactor * restoredMaterial.EmissiveStrength);
        NativeSceneMaterialAdmission.Validate(restored, restored.DefaultSceneIndex, token);

        Assert.Same(material, source.Materials[0]);
        Assert.Equal(SceneAlphaMode.Additive, material.AlphaMode);
        Assert.Equal(vertices, source.Meshes[0].Primitives[0].Vertices);
        Assert.Equal(sourceNodes.Length, source.Nodes.Count);
        for (var index = 0; index < sourceNodes.Length; index++)
        {
            Assert.Same(sourceNodes[index], source.Nodes[index]);
        }

        Assert.Equal(isSky, source.Nodes[inherited ? 1 : 0].Presentation?.IsSky == true);
    }

    /// <summary>Creates a uniform unlit additive source with authored identity basis and optional shared ordinary use.</summary>
    private static ModelDocument Document(bool isSky, bool inherited, bool sharedOrdinaryPlacement)
    {
        var nodes = new List<SceneNode>
        {
            new("first placement", Matrix4x4.Identity, meshIndex: 0,
                presentation: isSky && !inherited ? new SceneNodePresentation(true) : null)
        };
        var roots = new List<int>();
        if (inherited)
        {
            nodes.Add(new SceneNode("sky parent", Matrix4x4.Identity, [0],
                presentation: new SceneNodePresentation(true)));
            roots.Add(1);
        }
        else
        {
            roots.Add(0);
        }

        if (sharedOrdinaryPlacement)
        {
            roots.Add(nodes.Count);
            nodes.Add(new SceneNode("ordinary placement", Matrix4x4.CreateTranslation(3, 2, 1), meshIndex: 0));
        }

        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
        return new ModelDocument("fixture", "static sky admission", [new SceneDefinition("scene", roots)], nodes,
            [new SceneMesh("shared mesh", [new ScenePrimitive("triangle", vertices, [0, 1, 2], 0)])],
            [new SceneMaterial("additive", new Vector4(.5f, .25f, .75f, .5f), alphaMode: SceneAlphaMode.Additive)],
            units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, -Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored));
    }
}
