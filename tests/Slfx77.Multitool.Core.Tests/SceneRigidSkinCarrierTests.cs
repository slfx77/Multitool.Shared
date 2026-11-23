// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Composition;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks rigid palette identities through scene composition and generated JSON metadata.</summary>
public sealed class SceneRigidSkinCarrierTests
{
    /// <summary>Composition offsets the skin domain while preserving joint ordinals and omits absent bindings from dumps.</summary>
    [Fact]
    public void CompositionAndDumpRetainExactPaletteBinding()
    {
        var source = Document();
        var result = ModelSceneComposer.Compose("rigid placements",
            [
                new ModelScenePlacement("other", Document(), Matrix4x4.Identity),
                new ModelScenePlacement("first", source, Matrix4x4.Identity),
                new ModelScenePlacement("second", source, Matrix4x4.CreateTranslation(2, 3, 5))
            ],
            SceneUnits.Unknown, cancellationToken: TestContext.Current.CancellationToken);
        using var dump = ModelDumpJsonTestHelper.Dump(result.Document);
        var nodes = dump.RootElement.GetProperty("document").GetProperty("nodes");
        Assert.NotEqual(0, result.Placements[1].SkinOffset);
        foreach (var placement in result.Placements.Skip(1))
        {
            var index = placement.NodeOffset + 1;
            Assert.Equal(new SceneRigidSkinBinding(placement.SkinOffset, 0),
                result.Document.Nodes[index].RigidSkinBinding);
            Assert.Equal(placement.NodeOffset, result.Document.Skins[placement.SkinOffset].JointNodeIndices[0]);
            var binding = nodes[index].GetProperty("rigidSkinBinding");
            Assert.Equal(placement.SkinOffset, binding.GetProperty("skinIndex").GetInt32());
            Assert.Equal(0, binding.GetProperty("jointIndex").GetInt32());
            Assert.False(nodes[placement.NodeOffset].TryGetProperty("rigidSkinBinding", out _));
        }

        Assert.Equal(new SceneRigidSkinBinding(0, 0), source.Nodes[1].RigidSkinBinding);
    }

    /// <summary>Creates an ordinary joint palette and one exact identity-local rigid mesh without raw vertex skinning.</summary>
    /// <returns>A structurally valid independent source with stable node and palette ordinals.</returns>
    private static ModelDocument Document()
    {
        var triangle = new ScenePrimitive("triangle",
        [
            new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ], [0, 1, 2]);
        return new ModelDocument("fixture", "rigid", [new SceneDefinition("scene", [0])],
            [
                new SceneNode("joint", Matrix4x4.Identity, [1]),
                new SceneNode("rigid", Matrix4x4.Identity, meshIndex: 0)
                    { RigidSkinBinding = new SceneRigidSkinBinding(0, 0) }
            ],
            [new SceneMesh("mesh", [triangle])], skins: [new SceneSkin("palette", [0], [Matrix4x4.Identity], 0)]);
    }
}
