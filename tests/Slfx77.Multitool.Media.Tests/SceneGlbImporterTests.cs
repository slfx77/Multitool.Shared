using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models.Import;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks owned normalized data and independently expected poses after real GLB import.</summary>
public sealed class SceneGlbImporterTests
{
    private static readonly int[] ChildIndices = [0, 2];
    private static readonly int[] TriangleIndices = [2, 0, 1];
    private static readonly float[] MeshDefaults = [.25f, .5f];
    private static readonly float[] NodeDefaults = [.75f, 0];
    private static readonly float[] PaddingWeights = [0, 0];

    /// <summary>Indexed hierarchy, instancing, source extras, defaults and rest appearance survive the owned import.</summary>
    [Fact]
    public void PreservesDefaultSceneInstancesMetadataAndRestMorphOverrides()
    {
        var bytes = GlbImportFixture.Encode(GlbImportFixture.Scene());
        var document = SceneGlbImporter.Read(bytes, "input", "source:42",
            cancellationToken: TestContext.Current.CancellationToken);
        Array.Fill(bytes, (byte)0);
        Assert.Equal(1, document.DefaultSceneIndex);
        Assert.Equal("source:42", document.SourceIdentity);
        Assert.Equal(2, document.Scenes.Count);
        Assert.Empty(document.Scenes[0].RootNodeIndices);
        Assert.Empty(document.Animations);
        Assert.Equal(ChildIndices, document.Nodes[1].Children);
        Assert.Equal(document.Nodes[0].MeshIndex, document.Nodes[2].MeshIndex);
        Assert.Equal(MeshDefaults, document.Meshes[0].MorphWeights);
        Assert.Equal(NodeDefaults, document.Nodes[0].MorphWeights);
        Assert.Null(document.Nodes[2].MorphWeights);
        Assert.Equal(TriangleIndices, document.Meshes[0].Primitives[0].Indices);
        using var metadata = JsonDocument.Parse(document.Nodes[0].ExtrasJson!);
        Assert.Equal(0, metadata.RootElement.GetProperty("glTFIndex").GetInt32());
        Assert.Equal(123, metadata.RootElement.GetProperty("glTFExtras").GetProperty("sourceId").GetInt32());
        var evaluator = new ScenePoseEvaluator(document, TestContext.Current.CancellationToken);
        var pose = evaluator.CreateWorkspace(1, TestContext.Current.CancellationToken);
        evaluator.EvaluateRest(pose, TestContext.Current.CancellationToken);
        Assert.Null(pose.AuthoredDurationSeconds);
        Assert.Equal(0, pose.SampleTimeSeconds);
        Assert.Equal(NodeDefaults, pose.GetMorphWeights(0).ToArray());
        Assert.Equal(MeshDefaults, pose.GetMorphWeights(2).ToArray());
        Assert.Equal(new Vector3(2, 3, 0), Vector3.Transform(Vector3.Zero, pose.WorldMatrices.Span[0]));
    }

    /// <summary>Cubic tangents and clip identity remain exact while linear, step and morph channels are independently sampled.</summary>
    [Fact]
    public void PreservesCubicTrsAndCompleteMorphChannels()
    {
        var baseScene = GlbImportFixture.Scene();
        float[] cubic = [0, 0, 0, 2, 0, 0, 4, 0, 0, -2, 0, 0, 6, 0, 0, 0, 0, 0];
        float[] weights = [0, 0, .25f, .5f, 1, -1, -1, 1, .75f, 0, 0, 0];
        var source = new ModelDocument("fixture", "animated", baseScene.Scenes, baseScene.Nodes, baseScene.Meshes,
            baseScene.Materials, animations:
            [
                new SceneAnimation("same", [new SceneMorphTrack(0, 2, [1, 3], weights, SceneInterpolation.CubicSpline)],
                    transformTracks:
                    [
                        new SceneTransformTrack(0, SceneTransformProperty.Translation, [1, 3], cubic,
                            SceneInterpolation.CubicSpline),
                        new SceneTransformTrack(2, SceneTransformProperty.Scale, [0, 2], [1, 1, 1, 2, 2, 2],
                            SceneInterpolation.Step)
                    ]),
                new SceneAnimation("same", [], transformTracks:
                    [new SceneTransformTrack(2, SceneTransformProperty.Translation, [0, 2], [5, 0, 0, 9, 0, 0])])
            ], defaultSceneIndex: 1);
        var imported = SceneGlbImporter.Read(GlbImportFixture.Encode(source), "animated",
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(2, imported.Animations.Count);
        Assert.Equal("same", imported.Animations[1].Name);
        Assert.Equal(3, imported.Animations[0].DurationSeconds);
        Assert.Equal(2, imported.Animations[1].DurationSeconds);
        Assert.Equal(cubic, imported.Animations[0].TransformTracks[0].Values);
        Assert.Equal(weights, imported.Animations[0].MorphTracks[0].Weights);
        Assert.Equal(SceneInterpolation.CubicSpline, imported.Animations[0].MorphTracks[0].Interpolation);
        var evaluator = new ScenePoseEvaluator(imported, TestContext.Current.CancellationToken);
        var pose = evaluator.CreateWorkspace(1, TestContext.Current.CancellationToken);
        evaluator.EvaluateClip(pose, 0, 2, TestContext.Current.CancellationToken);
        Assert.Equal(5.5f, pose.WorldMatrices.Span[0].M41);
        evaluator.EvaluateClip(pose, 1, 1, TestContext.Current.CancellationToken);
        Assert.Equal(7, pose.WorldMatrices.Span[2].M41);
        Assert.Equal(NodeDefaults, pose.GetMorphWeights(0).ToArray());
    }

    /// <summary>A single authored key at zero remains a static clip instead of inventing a positive playback range.</summary>
    [Fact]
    public void StaticZeroKeyHasZeroDuration()
    {
        var baseline = GlbImportFixture.Scene();
        var source = new ModelDocument("fixture", "static", baseline.Scenes, baseline.Nodes, baseline.Meshes,
            baseline.Materials, animations:
            [
                new SceneAnimation("static", [], transformTracks:
                    [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0], [2, 0, 0])])
            ], defaultSceneIndex: 1);
        var document = SceneGlbImporter.Read(GlbImportFixture.Encode(source), "static",
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(0, Assert.Single(document.Animations).DurationSeconds);
    }

    /// <summary>
    ///     Explicit holds, shorter authored intervals and zero survive import and re-export independently of channel
    ///     ends.
    /// </summary>
    [Theory]
    [InlineData(9f)]
    [InlineData(1f)]
    [InlineData(0f)]
    public void AuthoredDurationRoundTripsWithoutClampingToKeys(float duration)
    {
        var baseline = GlbImportFixture.Scene();
        var source = new ModelDocument("fixture", "authored-duration", baseline.Scenes, baseline.Nodes, baseline.Meshes,
            baseline.Materials, animations:
            [
                new SceneAnimation("clip", [], transformTracks:
                    [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 2], [2, 0, 0, 4, 0, 0])],
                    durationSeconds: duration)
            ], defaultSceneIndex: 1);
        var imported = SceneGlbImporter.Read(GlbImportFixture.Encode(source), "authored",
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(duration, Assert.Single(imported.Animations).DurationSeconds);
        var restored = SceneGlbImporter.Read(GlbImportFixture.Encode(imported), "restored",
            cancellationToken: TestContext.Current.CancellationToken);
        var clip = Assert.Single(restored.Animations);
        Assert.Equal(duration, clip.DurationSeconds);
        Assert.Equal(2, Assert.Single(clip.TransformTracks).Times[^1]);
    }

    /// <summary>Three four-component skin sets keep ten useful influences, zero padding and inverse bind matrices.</summary>
    [Fact]
    public void PreservesAllSkinSetsAndJointPaletteIdentity()
    {
        var nodes = Enumerable.Range(0, 10)
            .Select(index => new SceneNode("same", Matrix4x4.CreateTranslation(0, index, 0))).ToList();
        nodes.Add(new SceneNode("mesh", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0,
            skinIndex: 0));
        nodes.Add(new SceneNode("armature", Matrix4x4.Identity, Enumerable.Range(0, 10)));
        var influences = new SceneSkinInfluences(10,
            Enumerable.Range(0, 3).SelectMany(_ => Enumerable.Range(0, 10)),
            Enumerable.Range(0, 30).Select(_ => .1f));
        var palette = Enumerable.Range(0, 10).Reverse().ToArray();
        var binds = Enumerable.Range(0, 10).Select(index => Matrix4x4.CreateTranslation(index, 0, 0)).ToArray();
        var source = new ModelDocument("fixture", "skin", [new SceneDefinition("scene", [10, 11])], nodes,
            [GlbImportFixture.Mesh(influences)], [new SceneMaterial("unlit", Vector4.One)],
            skins: [new SceneSkin("same", palette, binds, 11)]);
        var document = SceneGlbImporter.Read(GlbImportFixture.Encode(source), "skin",
            cancellationToken: TestContext.Current.CancellationToken);
        var skin = Assert.Single(document.Skins);
        Assert.Equal(palette, skin.JointNodeIndices);
        Assert.Equal(binds, skin.InverseBindMatrices);
        var retained = document.Meshes[0].Primitives[0].SkinInfluences!;
        Assert.Equal(12, retained.InfluencesPerVertex);
        Assert.Equal(Enumerable.Range(0, 10), retained.JointIndices.Take(10));
        Assert.All(retained.Weights.Take(10), value => Assert.Equal(.1f, value));
        Assert.Equal(PaddingWeights, retained.Weights.Skip(10).Take(2));
        var evaluator = new ScenePoseEvaluator(document, TestContext.Current.CancellationToken);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        evaluator.EvaluateRest(pose, TestContext.Current.CancellationToken);
        Assert.InRange(pose.GetWorldPositions(0).Span[0].X, 4.49999f, 4.50001f);
        Assert.InRange(pose.GetWorldPositions(0).Span[0].Y, 4.49999f, 4.50001f);
    }

    /// <summary>glTF's implicit material remains lit white metallic-roughness instead of adopting an unlit Core fallback.</summary>
    [Fact]
    public void MissingMaterialUsesActualGltfDefaults()
    {
        var bytes = GlbImportFixture.Edit(GlbImportFixture.Encode(GlbImportFixture.Scene()), root =>
            root["meshes"]![0]!["primitives"]![0]!.AsObject().Remove("material"));
        var document =
            SceneGlbImporter.Read(bytes, "default", cancellationToken: TestContext.Current.CancellationToken);
        var primitive = document.Meshes[0].Primitives[0];
        var material = document.Materials[primitive.MaterialIndex!.Value];
        Assert.False(material.Unlit);
        Assert.Equal(SceneLightingModel.MetallicRoughness, material.LightingModel);
        Assert.Equal(1, material.MetallicFactor);
        Assert.Equal(1, material.RoughnessFactor);
    }

    /// <summary>Authored scalar PBR values survive independently of whether each optional texture is present.</summary>
    [Fact]
    public void PreservesExplicitPbrEmissionAndSpecularFactors()
    {
        var bytes = GlbImportFixture.Edit(GlbImportFixture.Encode(GlbImportFixture.Scene()), root =>
        {
            root["extensionsUsed"] = new JsonArray("KHR_materials_specular");
            root.Remove("extensionsRequired");
            root["materials"]![0] = new JsonObject
            {
                ["pbrMetallicRoughness"] = new JsonObject { ["metallicFactor"] = .3f, ["roughnessFactor"] = .6f },
                ["emissiveFactor"] = new JsonArray(.1f, .2f, .3f),
                ["extensions"] = new JsonObject
                    { ["KHR_materials_specular"] = new JsonObject { ["specularFactor"] = .4f } }
            };
        });
        var material = SceneGlbImporter.Read(bytes, "pbr", cancellationToken: TestContext.Current.CancellationToken)
            .Materials[0];
        Assert.False(material.Unlit);
        Assert.Equal(SceneLightingModel.MetallicRoughness, material.LightingModel);
        Assert.Equal(.3f, material.MetallicFactor);
        Assert.Equal(.6f, material.RoughnessFactor);
        Assert.Equal(.4f, material.SpecularFactor);
        Assert.Equal(new Vector3(.1f, .2f, .3f), material.EmissiveFactor);
    }
}
