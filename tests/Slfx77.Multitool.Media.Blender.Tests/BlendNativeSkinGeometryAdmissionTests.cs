// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks lazy position contractions without weakening complete vertex and normal measurements.</summary>
/// <remarks>Identity static factors are explicit synthetic conditions, not measured Blender evidence.</remarks>
public sealed class BlendNativeSkinGeometryAdmissionTests
{
    private static readonly int[] Joint = [0];
    private static readonly int[] Roots = [0, 1];
    private static readonly int[] Triangle = [0, 1, 2];
    private static readonly int[] Slots = new int[12];
    private static readonly byte[] FullBytes = [255, 0, 0, 0, 255, 0, 0, 0, 255, 0, 0, 0];
    private static readonly byte[] PartialBytes = [255, 0, 0, 0, 128, 0, 0, 0, 64, 0, 0, 0];
    private static readonly Matrix4x4[] Binds = [Matrix4x4.Identity];

    private static readonly SceneAffineMatrixEnvelope[] Identity =
        [SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity)];

    /// <summary>Complete and bounded admitted queries save the same proof work and retain all original normal evidence.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AdmittedCompleteGeometrySkipsProofsAndRetainsEveryVertexAndNormal(bool nativeInterval)
    {
        var token = TestContext.Current.CancellationToken;
        var (owner, geometry, window, palette) = Prepare(false, nativeInterval);
        Assert.False(window.HasAbsentNativeSample);
        Assert.True(palette.HasPositionContractions);
        var before = owner.WorkItems;
        var tightened = geometry.Enclose(window, palette, token);
        var tightenedWork = owner.WorkItems - before;

        before = owner.WorkItems;
        var admitted = geometry.EncloseForAdmission(window, palette, BlendFidelityBounds.PositionMaximumMeters, token);
        var admittedWork = owner.WorkItems - before;

        Assert.True(admittedWork < tightenedWork,
            $"Admission spent {admittedWork} items; optional tightening spent {tightenedWork}.");
        Assert.Equal(3, admitted.VertexCount);
        Assert.Equal(1, admitted.UndefinedZeroNormalCount);
        Assert.Equal(tightened.MaximumNormalErrorDegrees, admitted.MaximumNormalErrorDegrees);
        Assert.Equal(tightened.MaximumRawNormalLengthChange, admitted.MaximumRawNormalLengthChange);
        Assert.InRange(admitted.MaximumRawNormalLengthChange, 1.29, 1.30);
        Assert.InRange(admitted.MaximumPositionError, tightened.MaximumPositionError,
            BlendFidelityBounds.PositionMaximumMeters);

        before = owner.WorkItems;
        var bounded = geometry.EncloseWithinBounds(window, palette, BlendFidelityBounds.PositionMaximumMeters,
            BlendFidelityBounds.AngleMaximumDegrees, token);
        Assert.Equal(admittedWork, owner.WorkItems - before);
        Assert.Equal(admitted, bounded);
    }

    /// <summary>An early failing vertex cannot hide a later maximum or change its original contracted operands.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CompleteFailureRetainsTheLaterFullyContractedMaximum(bool nativeInterval)
    {
        var token = TestContext.Current.CancellationToken;
        var (owner, geometry, window, palette) = Prepare(true, nativeInterval);
        var before = owner.WorkItems;
        var tightened = geometry.Enclose(window, palette, token);
        var tightenedWork = owner.WorkItems - before;

        before = owner.WorkItems;
        var measured = geometry.EncloseForAdmission(window, palette, BlendFidelityBounds.PositionMaximumMeters, token);
        var completeWork = owner.WorkItems - before;

        // An excessive native interval also attempts admission-only same-time motion, absent from Enclose.
        // Its charged preparation can outweigh saved ancestor visits; the successful case proves those savings.
        if (!nativeInterval)
        {
            Assert.True(completeWork < tightenedWork);
        }

        Assert.Equal(3, measured.VertexCount);
        Assert.Equal(2, measured.PositionDiagnostic?.Vertex);
        Assert.True(measured.MaximumPositionError > 1);
        Assert.Equal(tightened, measured);

        before = owner.WorkItems;
        Assert.Null(geometry.EncloseWithinBounds(window, palette, BlendFidelityBounds.PositionMaximumMeters,
            BlendFidelityBounds.AngleMaximumDegrees, token));
        Assert.True(owner.WorkItems - before < completeWork);
    }

    /// <summary>
    ///     The source's actual optional ancestor visits disappear only after every original kernel and normal remains
    ///     admitted.
    /// </summary>
    [Fact]
    public void AdmittedNativeIntervalSkipsActualAncestorWork()
    {
        var token = TestContext.Current.CancellationToken;
        var (owner, geometry, window, palette) = Prepare(false, true);
        var sourceVisits = 0;
        Span<SceneClockInterval> original = stackalloc SceneClockInterval[3];
        SceneGranny2SkinBounds.TransformPositionDefined(Vector3.UnitX, [0, 0, 0, 0], [255, 0, 0, 0],
            window.SourcePose, 0, original, count => sourceVisits += count, token);
        Assert.True(sourceVisits > 0); // The unchanged fully tightened source path really visits an ancestor.

        var before = owner.WorkItems;
        var admitted = geometry.EncloseForAdmission(window, palette, BlendFidelityBounds.PositionMaximumMeters, token);
        Assert.Equal(6, owner.WorkItems - before); // Three original vertices and all three original normals.
        Assert.Equal(3, admitted.VertexCount);
        Assert.InRange(admitted.MaximumPositionError, 0, BlendFidelityBounds.PositionMaximumMeters);
        Assert.Equal(1, admitted.UndefinedZeroNormalCount);
    }

    /// <summary>A genuine mismatch still enters the original source tightening and cannot bypass its persistent work refusal.</summary>
    [Fact]
    public void CoarseFailurePreservesAncestorWorkExhaustion()
    {
        var token = TestContext.Current.CancellationToken;
        var (owner, geometry, window, palette) = Prepare(true, true);
        // Vertex zero and its normal pass, then vertex one consumes the last vertex visit.
        // Its partial source weights require the original source contraction, whose first visit must refuse.
        owner.ChargeWork(checked((int)(SceneSourcePoseBounds.MaximumWorkItems - owner.WorkItems - 3)));
        BlendNativeSkinGeometryWindow? result = null;
        var failure = Assert.Throws<NotSupportedException>(() => result = geometry.EncloseWithinBounds(window, palette,
            BlendFidelityBounds.PositionMaximumMeters, BlendFidelityBounds.AngleMaximumDegrees, token));
        Assert.True(SceneBoundResourceFailure.IsResourceFailure(failure));
        Assert.Null(result);
        Assert.Equal(SceneSourcePoseBounds.MaximumWorkItems, owner.WorkItems);
    }

    /// <summary>Cancellation during the retained source fallback cannot publish its provisional coarse differences.</summary>
    [Fact]
    public void CoarseFailurePreservesAncestorCancellationAtomicity()
    {
        var token = TestContext.Current.CancellationToken;
        var (_, _, window, palette) = Prepare(true, true);
        var source = window.Layout.Source.Meshes[0].Primitives[0].SkinInfluences!;
        var weights = BlendNativeSkinWeights.Prepare(source, source, 3, 1, token);
        var identity = Identity[0];
        SceneClockInterval[] differences =
            [SceneClockInterval.Exact(19), SceneClockInterval.Exact(19), SceneClockInterval.Exact(19)];
        var diagnostic = new BlendNativePositionDiagnostic(123, 2, default, default, 19, false);
        var previous = diagnostic;
        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(token);
        var sourceVisits = 0;
        var failure = Assert.Throws<OperationCanceledException>(() => BlendNativeSkinPositionBounds.EncloseForAdmission(
            weights, 1, Vector3.UnitX, Vector3.UnitX, window.SourcePose.SkinMatrices[0], palette, identity,
            BlendMatrixEnvelope.FromAffine(identity), differences, BlendFidelityBounds.PositionMaximumMeters,
            out diagnostic, canceled.Token, window.SourcePose, 0, count =>
            {
                sourceVisits += count;
                canceled.Cancel();
            }));
        Assert.Equal(canceled.Token, failure.CancellationToken);
        Assert.True(sourceVisits > 0);
        Assert.Equal(previous, diagnostic);
        Assert.All(differences, value => Assert.Equal(SceneClockInterval.Exact(19), value));
    }

    /// <summary>
    ///     Prepares an ordinary singleton or a complete native-copy interval with the same original skin and static
    ///     factors.
    /// </summary>
    private static (BlendNativeHierarchyPreparation Owner, BlendNativeSkinGeometry Geometry,
        BlendNativeHierarchyWindow Window, BlendArmatureDestinationPalette Palette) Prepare(bool partial,
            bool nativeInterval)
    {
        var token = TestContext.Current.CancellationToken;
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, new Vector3(2, 1, .5f), Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.Zero, Vector4.One, Vector2.Zero),
            new(new Vector3(0, 2, 0), Vector3.UnitZ, Vector4.One, Vector2.Zero)
        ];
        var influences = SceneSkinInfluences.FromGranny2FourWeightSse(Slots, partial ? PartialBytes : FullBytes);
        var joint = nativeInterval
            ? new SceneNode("joint", new SceneGranny2Frame(SceneGrannySrt.Identity,
                SceneGranny2TransformComponents.None, SceneGranny2Precision.Pc53))
            : new SceneNode("joint", Matrix4x4.Identity);
        var source = new ModelDocument("fixture", "skin admission", [new SceneDefinition("scene", Roots)],
            [
                joint,
                new SceneNode("skin", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0,
                    skinIndex: 0)
            ],
            [new SceneMesh("skin", [new ScenePrimitive("skin", vertices, Triangle, skinInfluences: influences)])],
            skins: [new SceneSkin("skin", Joint, Binds)],
            animations:
            [
                new SceneAnimation("static", [], durationSeconds: 1, events: [new SceneAnimationEvent(0, "marker")])
            ],
            units: new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.ZUp);
        var layout = BlendNativeHierarchyLayout.Create(source, Joint, token);
        var owner = BlendNativeHierarchyPreparation.Create(ScenePoseEvaluator.CreateSourceSpace(source, token),
            layout, new BlendGrannySrtPreparation(), 1, token);
        var factors = BlendArmatureStaticBounds.Create(source, 0, 1, Identity, Identity, token);
        var binding = BlendArmatureSceneBinding.Prepare(layout, factors, token, owner.ChargeWork);
        var lanes = BlendSkinLaneLowering.Create(source, token);
        var geometry = BlendNativeSkinGeometry.Prepare(binding, 1, 0, lanes.Primitive(0, 0)!, token, owner.ChargeWork);
        var window = owner.PreparePhase(0, token).Enclose(0, nativeInterval ? 1 : 0, token);
        return (owner, geometry, window, binding.Enclose(window, token));
    }
}
