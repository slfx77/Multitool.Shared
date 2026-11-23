// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks that completed channel images reach motion only through their original binding and phase.</summary>
public sealed class BlendPaletteMotionOwnershipTests
{
    /// <summary>The matched palette prepares motion while another query's numerically identical palette cannot be borrowed.</summary>
    [Fact]
    public void PaletteMustBelongToTheExactWindowAndBinding()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Prepare();
        Assert.NotNull(fixture.Binding.TryPrepareMotion(fixture.Window, fixture.Palette, token));
        var before = fixture.Owner.WorkItems;
        var foreign = Prepare();
        Assert.Throws<ArgumentException>(() =>
            fixture.Binding.TryPrepareMotion(fixture.Window, foreign.Palette, token));
        Assert.Equal(before, fixture.Owner.WorkItems);

        var otherWindow = fixture.Owner.PreparePhase(0, token).Enclose(.2f, .3f, token);
        var otherPalette = fixture.Binding.Enclose(otherWindow, token);
        before = fixture.Owner.WorkItems;
        Assert.Throws<ArgumentException>(() => fixture.Binding.TryPrepareMotion(fixture.Window, otherPalette, token));
        Assert.Equal(before, fixture.Owner.WorkItems);
    }

    /// <summary>Even a rebound internal palette cannot supply a different output context, option scale or source owner.</summary>
    [Fact]
    public void ReboundPaletteStillRequiresOriginalSourceRootAndScale()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Prepare();
        var foreign = Prepare();
        var windows = new[]
        {
            fixture.Window with { SourcePose = foreign.Window.SourcePose },
            fixture.Window with { Output = foreign.Window.Output },
            fixture.Window with { OptionScale = 1 }
        };
        var before = fixture.Owner.WorkItems;
        foreach (var window in windows)
        {
            var rebound = fixture.Palette.ForWindow(fixture.Binding, window);
            Assert.Throws<ArgumentException>(() => fixture.Binding.TryPrepareMotion(window, rebound, token));
        }

        Assert.Equal(before, fixture.Owner.WorkItems);
    }

    /// <summary>A completed channel image cannot survive a later native sampling revision.</summary>
    [Fact]
    public void PaletteMotionRejectsStaleNativeRevision()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Prepare();
        Assert.NotNull(fixture.Binding.TryPrepareMotion(fixture.Window, fixture.Palette, token));
        var curve = BlendAnimationCurves.Enumerate(fixture.Owner.Source.Animations[0]).First();
        fixture.Preparation.RefineGranny2(curve, [.5f], token);
        var before = fixture.Owner.WorkItems;
        Assert.Throws<InvalidOperationException>(() =>
            fixture.Binding.TryPrepareMotion(fixture.Window, fixture.Palette, token));
        Assert.Equal(before, fixture.Owner.WorkItems);
    }

    /// <summary>Creates an ordinary original skin with an explicitly nonidentity package scale.</summary>
    private static Fixture Prepare()
    {
        var token = TestContext.Current.CancellationToken;
        var curve = new SceneGranny2SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, [0, 2], [0, 0, 0, 2, 0, 0]), null, null,
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, token);
        var frame = new SceneGranny2Frame(SceneGrannySrt.Identity, SceneGranny2TransformComponents.None,
            SceneGranny2Precision.Pc24);
        var vertices = new[] { Vector3.Zero, Vector3.UnitX, Vector3.UnitY }
            .Select(static point => new SceneVertex(point, Vector3.UnitZ, Vector4.One, Vector2.Zero)).ToArray();
        var weights = SceneSkinInfluences.FromGranny2FourWeightSse(
            new int[12], [255, 0, 0, 0, 255, 0, 0, 0, 255, 0, 0, 0]);
        // As in the skin-motion fixture, only the native joint requires a direct matrix layout;
        // the passive mesh has an authored identity TRS rather than an undeclared matrix-only rest.
        var source = new ModelDocument("fixture", "palette ownership", [new SceneDefinition("scene", [0, 1])],
            [
                new SceneNode("joint", frame),
                new SceneNode("mesh", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0,
                    skinIndex: 0)
            ],
            [new SceneMesh("mesh", [new ScenePrimitive("triangle", vertices, [0, 1, 2], skinInfluences: weights)])],
            skins: [new SceneSkin("skin", [0], [Matrix4x4.Identity])],
            animations:
            [
                new SceneAnimation("translate", [], matrixTracks: [new SceneMatrixTrack(0, curve)], durationSeconds: 1)
            ],
            units: new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.ZUp);
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(source, token);
        var layout = BlendNativeHierarchyLayout.Create(source, [0], token);
        var preparation = new BlendGrannySrtPreparation();
        var owner = BlendNativeHierarchyPreparation.Create(evaluator, layout, preparation, 2, token);
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var factors = BlendArmatureStaticBounds.Create(source, 0, 2, [identity], [identity], token);
        owner.PrepareArmatures([factors], token);
        var binding = BlendArmatureSceneBinding.Prepare(layout, factors, token, owner.ChargeWork,
            owner.InverseProfile.Schedule);
        var window = owner.PreparePhase(0, token).Enclose(.2f, .3f, token);
        return new Fixture(owner, preparation, binding, window, binding.Enclose(window, token));
    }

    /// <summary>Owns original source preparation and the completed palette for precisely one hierarchy query.</summary>
    private sealed record Fixture(
        BlendNativeHierarchyPreparation Owner,
        BlendGrannySrtPreparation Preparation,
        BlendArmatureSceneBinding Binding,
        BlendNativeHierarchyWindow Window,
        BlendArmatureDestinationPalette Palette);
}
