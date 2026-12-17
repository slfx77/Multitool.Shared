// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;
using SceneDrawOrder = Slfx77.Multitool.WinUI.Direct3D12.Scenes.SceneDrawOrder;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Exercises actual published poses at the material-to-shader boundary.</summary>
public sealed class SceneMaterialDrawStateTests
{
    /// <summary>Color, alpha, specular and emission share the selected pose and retain their independent curves.</summary>
    [Fact]
    public void SamplesAllSupportedFactorsAndRestWithoutMutatingSource()
    {
        var token = TestContext.Current.CancellationToken;
        var material = Material();
        var clip = new SceneAnimation("clip", [], propertyTracks:
        [
            new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.MaterialBaseColor, 0),
                new SceneCurve(3, [0, 2], [-2, 0, 4, 2, 4, 8])),
            new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.MaterialAlpha, 0),
                new SceneCurve(1, [0, 4], [0, 1])),
            new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.MaterialSpecularColor, 0),
                new SceneCurve(3, [0], [2, .5f, 3])),
            new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.MaterialEmissiveColor, 0),
                new SceneCurve(3, [0, 2], [0, 1, 2, 2, 3, 4])),
            new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.MaterialEmissiveStrength, 0),
                new SceneCurve(1, [0], [3]))
        ]);
        var document = Document([material], [clip]);
        NativeSceneAnimationAdmission.Validate(document, token);
        NativeSceneMaterialAdmission.Validate(document, 0, token);
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(pose, 0, 1, token);
        SceneMaterialDrawState.Validate(pose, token);
        var sampled = SceneMaterialDrawState.Read(pose, 0);
        Assert.Equal(new Vector4(0, 2, 6, .25f), sampled.BaseColor);
        Assert.Equal(new Vector3(3, 6, 9), sampled.Emission);
        Assert.Equal(new Vector3(2, .5f, 3), sampled.SpecularColor);
        evaluator.EvaluateRest(pose, token);
        var rest = SceneMaterialDrawState.Read(pose, 0);
        Assert.Equal(material.BaseColor, rest.BaseColor);
        Assert.Equal(material.EmissiveFactor * material.EmissiveStrength, rest.Emission);
        Assert.Equal(material.SpecularColorFactor, rest.SpecularColor);
        Assert.Equal(Vector4.One, material.BaseColor);
        Assert.Equal(new Vector3(.25f), material.EmissiveFactor);
        Assert.Equal(2, material.EmissiveStrength);
    }

    /// <summary>Repeated labels retain exact material identities, and normal layer weights include authored rest.</summary>
    [Fact]
    public void LayeredSamplesRetainMaterialIdentityAndRestContribution()
    {
        var token = TestContext.Current.CancellationToken;
        var document = Document([Material(), Material()], [
            new SceneAnimation("alpha", [], propertyTracks:
            [
                new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.MaterialAlpha, 1),
                    new SceneCurve(1, [0], [0]))
            ])
        ]);
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 0, .25f)], 0, token);
        Assert.Equal(1, SceneMaterialDrawState.Read(pose, 0).BaseColor.W);
        Assert.Equal(.75f, SceneMaterialDrawState.Read(pose, 1).BaseColor.W);
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 0)], 0, token);
        Assert.Equal(0, SceneMaterialDrawState.Read(pose, 1).BaseColor.W);
    }

    /// <summary>Multiplying separately finite emission factors must not upload infinities.</summary>
    [Fact]
    public void EmissionOverflowIsRejectedBeforeNativeStaging()
    {
        var token = TestContext.Current.CancellationToken;
        var document = Document([Material()], [
            new SceneAnimation("overflow", [], propertyTracks:
            [
                new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.MaterialEmissiveColor, 0),
                    new SceneCurve(3, [0], [float.MaxValue, 1, 1])),
                new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.MaterialEmissiveStrength, 0),
                    new SceneCurve(1, [0], [2]))
            ])
        ]);
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(pose, 0, 0, token);
        var version = pose.Version;
        Assert.Throws<InvalidDataException>(() => SceneMaterialDrawState.Validate(pose, token));
        Assert.Equal(version, pose.Version);
        evaluator.EvaluateRest(pose, token);
        SceneMaterialDrawState.Validate(pose, token);
    }

    /// <summary>A completed pose is required even for the implicit default material.</summary>
    [Fact]
    public void DefaultSurfaceRequiresPublicationAndRetainsOriginalFactors()
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = new ScenePoseEvaluator(Document([Material()], []), token);
        var pose = evaluator.CreateWorkspace(0, token);
        Assert.Throws<InvalidOperationException>(() => SceneMaterialDrawState.Read(pose, null));
        evaluator.EvaluateRest(pose, token);
        Assert.Equal(new SceneMaterialDrawState(Vector4.One, Vector3.Zero, Vector3.One),
            SceneMaterialDrawState.Read(pose, null));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => SceneMaterialDrawState.Validate(pose, cancellation.Token));
    }

    /// <summary>Drawing and selection omit the same hidden placement while retaining a separately placed copy.</summary>
    [Fact]
    public void NativeDrawOrderAndSelectionUseInheritedVisibilityWithoutCamera()
    {
        var token = TestContext.Current.CancellationToken;
        var geometry = Document([Material()], []);
        var document = new ModelDocument("fixture", "visibility", [new SceneDefinition("scene", [0, 2])],
            [
                new SceneNode("parent", Matrix4x4.Identity, [1]),
                new SceneNode("same", Matrix4x4.Identity, meshIndex: 0),
                new SceneNode("same", Matrix4x4.Identity, meshIndex: 0)
            ], geometry.Meshes, geometry.Materials,
            animations:
            [
                new SceneAnimation("visibility", [], propertyTracks:
                [
                    new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.NodeVisibility, 0),
                        new SceneCurve(1, [0, 1], [0, 1], SceneInterpolation.Step))
                ])
            ]);
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        var presentation = new ScenePresentationWorkspace(document, 0, token);
        var order = new SceneDrawOrder(pose, presentation);
        var parameters = new SceneRenderParameters(Matrix4x4.Identity, Vector3.Zero, Vector3.UnitZ,
            Vector3.Zero, Vector3.UnitZ, 1, Vector3.One);
        evaluator.EvaluateClip(pose, 0, 0, token);
        presentation.Update(pose, null, token);
        order.Update(parameters, presentation, TestContext.Current.CancellationToken);
        Assert.Equal([1], order.Indices.ToArray());
        Assert.False(SceneSelectionGeometry.TryGetBounds(pose, 1, presentation, out _, token));
        Assert.True(SceneSelectionGeometry.TryGetBounds(pose, 2, presentation, out _, token));
        evaluator.EvaluateClip(pose, 0, 1, token);
        presentation.Update(pose, null, token);
        order.Update(parameters, presentation, TestContext.Current.CancellationToken);
        Assert.Equal([0, 1], order.Indices.ToArray());
        Assert.True(SceneSelectionGeometry.TryGetBounds(pose, 1, presentation, out _, token));
    }

    /// <summary>Adding an unrelated property must not bypass native admission for static unsupported lighting.</summary>
    /// <param name="sourceLighting">Whether the selected surface declares Phong instead of ignored unlit emission.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PropertyTracksDoNotAdmitUnsupportedStaticLighting(bool sourceLighting)
    {
        var material = sourceLighting
            ? new SceneMaterial("source lighting", Vector4.One, unlit: false)
                { LightingModel = SceneLightingModel.Phong }
            : new SceneMaterial("unlit emission", Vector4.One) { EmissiveFactor = Vector3.One };
        var document = Document([material], [
            new SceneAnimation("unrelated visibility", [], propertyTracks:
            [
                new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.NodeVisibility, 0),
                    new SceneCurve(1, [0], [1], SceneInterpolation.Step))
            ])
        ]);
        var token = TestContext.Current.CancellationToken;
        SceneValidation.ValidateStructure(document, token);
        NativeSceneAnimationAdmission.Validate(document, token);
        Assert.Throws<NotSupportedException>(() => NativeSceneMaterialAdmission.Validate(document, 0, token));
    }

    /// <summary>Creates an explicitly lit portable material consumed by every implemented factor path.</summary>
    /// <returns>A fresh material with a repeated label and nonzero authored emission.</returns>
    private static SceneMaterial Material()
    {
        return new SceneMaterial("same", Vector4.One, unlit: false)
        {
            LightingModel = SceneLightingModel.MetallicRoughness,
            EmissiveFactor = new Vector3(.25f),
            EmissiveStrength = 2
        };
    }

    /// <summary>Creates one selected primitive so material preflight visits a real draw domain.</summary>
    /// <param name="materials">Original material identities, including duplicate labels.</param>
    /// <param name="clips">Immutable numeric property clips.</param>
    /// <returns>The exact normalized source shared by evaluator, admission and draw-state checks.</returns>
    private static ModelDocument Document(SceneMaterial[] materials, SceneAnimation[] clips)
    {
        return new ModelDocument("fixture", "material",
            [new SceneDefinition("scene", [0])], [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)],
            [
                new SceneMesh("mesh", [
                    new ScenePrimitive("triangle",
                    [
                        new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                        new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
                        new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
                    ], [0, 1, 2], 0)
                ])
            ], materials, animations: clips);
    }
}
