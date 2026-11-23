// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks same-output-time motion through the actual native/Blender skin admission path.</summary>
public sealed class BlendNativeSkinMotionTests
{
    private static readonly int[] Roots = [0, 3];
    private static readonly int[] Joints = [1, 2];
    private static readonly int[] Direct = [0, 1, 2];
    private static readonly int[] Triangle = [0, 1, 2];
    private static readonly int[] Slots = [0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0];
    private static readonly byte[] Bytes = [128, 127, 0, 0, 128, 127, 0, 0, 128, 127, 0, 0];
    private static readonly float[] NativeTimes = [0, 2];
    private static readonly float[] Positive = [1, 0, 0, 3, 0, 0];
    private static readonly float[] Negative = [1, 0, 0, -1, 0, 0];
    private static readonly float[] ExtraKey = [.5f];
    private static readonly float[] SampleTimes = [0, .5f, 1];
    private static readonly Vector3[] Positions = [Vector3.Zero, Vector3.UnitY, new(1, 1, 0)];
    private static readonly Matrix4x4 Parent = new(1, .25f, 0, 0, 0, 1, .5f, 0, .125f, 0, 1, 0, 2, -3, 1, 1);

    /// <summary>
    ///     Opposing joint motion stays paired under the explicitly qualified inverse schedule without relaxing static
    ///     factors.
    /// </summary>
    [Fact]
    public void PairedResidualAcceptsWholeSkinnedWindowWithoutResampling()
    {
        var token = TestContext.Current.CancellationToken;
        // This conditional proof covers the exact measured executable profile used by a qualified write.
        // The separate unqualified case below keeps the broader reciprocal uncertainty.
        var measured = Assert.Single(BlendRuntimeQualification.Measured, static entry =>
            entry.Version == "5.1.1" && entry.BuildHash == "b70da489d7f4" && entry.Length == 108_686_296 &&
            entry.Sha256 == "b952b58cafe44050ae016bda94c91de0968b028b1c7082a824d7087985619642" &&
            entry.Schedule == BlendInverseReciprocalSchedule.Division);
        var fixture = Prepare(inverseProfile: BlendInverseProfile.Qualified(measured.Schedule, measured.Sha256));
        var old = fixture.Geometry.Enclose(fixture.Window, fixture.Palette, token);
        Assert.True(old.MaximumPositionError > BlendFidelityBounds.PositionMaximumMeters);

        var admitted = fixture.Geometry.EncloseForAdmission(fixture.Window, fixture.Palette,
            BlendFidelityBounds.PositionMaximumMeters, token);
        Assert.InRange(admitted.MaximumPositionError, 0, BlendFidelityBounds.PositionMaximumMeters);
        Assert.Equal(old.MaximumNormalErrorDegrees, admitted.MaximumNormalErrorDegrees);
        Assert.Equal(old.MaximumRawNormalLengthChange, admitted.MaximumRawNormalLengthChange);
        Assert.Equal(old.UndefinedZeroNormalCount, admitted.UndefinedZeroNormalCount);
        Assert.NotNull(fixture.Geometry.EncloseWithinBounds(fixture.Window, fixture.Palette,
            BlendFidelityBounds.PositionMaximumMeters, BlendFidelityBounds.AngleMaximumDegrees, token));

        // Independent affine/byte oracle before the authored common parent:
        // (128*(p+t) + 127*(p-t))/255 = p+t/255. The source pose remains in document space;
        // the destination proof additionally executes its nonidentity scale-two output root.
        // Native stores may differ by a few ulps; this literal tolerance is unrelated to the new proof helper.
        var pose = fixture.Evaluator.CreateWorkspace(0, token);
        foreach (var seconds in SampleTimes)
        {
            fixture.Evaluator.EvaluateClip(pose, 0, seconds, token);
            var actual = pose.GetWorldPositions(0).Span;
            for (var vertex = 0; vertex < Positions.Length; vertex++)
            {
                var expected = Vector3.Transform(Positions[vertex] + new Vector3(seconds / 255f, 0, 0), Parent);
                Assert.InRange(Vector3.Distance(expected, actual[vertex]), 0, 0.000002f);
            }
        }

        var result = fixture.Owner.AnalyzeGeometry(token);
        Assert.Equal(0, fixture.Preparation.NativeRevision);
        Assert.Equal(2,
            result.Hierarchy.AcceptedWindowCount); // Complete rest and the whole animated window are admitted.
        var animated = Assert.Single(result.Phases, static phase => phase.AnimationIndex == 0);
        Assert.InRange(animated.MaximumPositionError, 0, BlendFidelityBounds.PositionMaximumMeters);
        Assert.Equal(measured.Sha256, result.InverseProfile.ExecutableSha256);
        // The position allowance is defined before output scaling. This scale-two fixture therefore
        // admits rest at .001 output meters; optional motion is unnecessary for its passing rest bound.
        var rest = Assert.Single(result.Phases, static phase => phase.AnimationIndex is null);
        Assert.InRange(rest.MaximumPositionError, 0,
            BlendFidelityBounds.PositionMaximumMeters * result.Hierarchy.OptionScale);
    }

    /// <summary>
    ///     The same geometry with an unqualified executable keeps the broader inverse uncertainty and cannot borrow
    ///     qualification.
    /// </summary>
    [Fact]
    public void UnqualifiedInverseRetainsStaticUncertaintyAndScaleAwareAdmission()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Prepare();
        Assert.False(fixture.Owner.InverseProfile.IsQualified);
        var result = fixture.Owner.AnalyzeGeometry(token);
        var rest = Assert.Single(result.Phases, static phase => phase.AnimationIndex is null);
        var animated = Assert.Single(result.Phases, static phase => phase.AnimationIndex == 0);
        Assert.InRange(rest.MaximumPositionError, 0,
            BlendFidelityBounds.PositionMaximumMeters * result.Hierarchy.OptionScale);
        Assert.InRange(animated.MaximumPositionError, 0, BlendFidelityBounds.PositionMaximumMeters);
        Assert.Same(BlendInverseProfile.Admitted, result.InverseProfile);
    }

    /// <summary>
    ///     A nonidentity source clock refuses the smooth witness while closed-cell range refinement retains its actual
    ///     mapping.
    /// </summary>
    [Theory]
    [InlineData(2f, 0f)]
    [InlineData(1f, .25f)]
    public void SourceRateOrOffsetKeepsOriginalClockAndRangeAdmission(float frequency, float offset)
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Prepare(new SceneAnimationClock(frequency, offset, 0, 2, SceneAnimationCycle.Clamp));
        var old = fixture.Geometry.Enclose(fixture.Window, fixture.Palette, token);
        var current = fixture.Geometry.EncloseForAdmission(fixture.Window, fixture.Palette,
            BlendFidelityBounds.PositionMaximumMeters, token);
        Assert.Null(fixture.Window.TryPrepareMotion(token));
        Assert.InRange(current.MaximumPositionError, 0, old.MaximumPositionError);
        Assert.Equal(old.MaximumNormalErrorDegrees, current.MaximumNormalErrorDegrees);
    }

    /// <summary>A nominal branch crossing or a STEP within expanded fuzzy reach has no smooth matrix witness.</summary>
    [Theory]
    [InlineData(.25f, .75f)]
    [InlineData(.49f, .5f)]
    public void MatrixKeyOrStepReachRetainsRangeOnly(float first, float last)
    {
        var token = TestContext.Current.CancellationToken;
        float[] times = [0, .5f, 1];
        var values = new float[48];
        for (var key = 0; key < 3; key++)
        {
            values[key * 16] = values[key * 16 + 5] = values[key * 16 + 10] = values[key * 16 + 15] = 1;
            values[key * 16 + 12] = key;
        }

        SceneInterpolation[] modes = [SceneInterpolation.Linear, SceneInterpolation.Step];
        var matrix = BlendMatrixDestinationCertificate.Prepare(times, values, SceneInterpolation.Linear, modes, token);
        var visits = 0;
        Assert.Null(matrix.TryCreateMotion(first, last, count => visits += count, token));
        Assert.True(visits > 0);
    }

    /// <summary>A continuous neighboring span contributes its larger slope; constant lanes retain no invented timing error.</summary>
    [Fact]
    public void MatrixMotionIncludesReachedNeighborSlopeAndEndpointHolds()
    {
        var token = TestContext.Current.CancellationToken;
        float[] times = [0, 1, 2];
        float[] translation = [0, 1, 10001];
        var values = new float[48];
        for (var key = 0; key < 3; key++)
        {
            values[key * 16] = values[key * 16 + 5] = values[key * 16 + 10] = values[key * 16 + 15] = 1;
            values[key * 16 + 12] = translation[key];
        }

        var matrix = BlendMatrixDestinationCertificate.Prepare(times, values, SceneInterpolation.Linear, null, token);
        var within = matrix.TryEncloseMotionErrors(.5f, .75f, static _ => { }, token, out var keyWithin);
        var neighbor = matrix.TryEncloseMotionErrors(.5f, 1, static _ => { }, token, out var keyNeighbor);
        var firstHold = matrix.TryEncloseMotionErrors(0, .5f, static _ => { }, token, out _);
        var lastHold = matrix.TryEncloseMotionErrors(1.5f, 2, static _ => { }, token, out _);
        Assert.NotNull(within);
        Assert.NotNull(neighbor);
        Assert.NotNull(firstHold);
        Assert.NotNull(lastHold);
        Assert.Equal(0, keyWithin);
        Assert.Equal(0, keyNeighbor);
        Assert.NotNull(matrix.TryCreateMotion(.5f, 1, static _ => { }, token));

        // The literal chords have slopes 1 and 10000 units/second. Only the query ending at the
        // shared key reaches the second span. Subtract the unchanged native error to inspect
        // the independently expected slope-times-time-reach displacement, including endpoint holds.
        var reach = matrix.MaximumPlaybackTimeErrorSeconds;
        var native = matrix.NativeErrors[12];
        Assert.InRange(within[12] - native, .999 * reach, 1.001 * reach);
        Assert.InRange(neighbor[12] - native, 9999 * reach, 10001 * reach);
        Assert.Equal(within[12], firstHold[12]);
        Assert.Equal(neighbor[12], lastHold[12]);
        for (var lane = 0; lane < 16; lane++)
        {
            if (lane == 12)
            {
                continue;
            }

            Assert.Equal(0d, within[lane]);
            Assert.Equal(0d, neighbor[lane]);
        }

        Assert.InRange(neighbor[12], native, Math.BitIncrement(native + matrix.SnapAbsoluteError));
    }

    /// <summary>A successfully narrowed position never bypasses the original normal-direction refusal.</summary>
    [Fact]
    public void PairedPositionDoesNotAcceptOppositeNormals()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Prepare(reverseNormal: true);
        var result = fixture.Geometry.EncloseForAdmission(fixture.Window, fixture.Palette,
            BlendFidelityBounds.PositionMaximumMeters, token);
        Assert.InRange(result.MaximumPositionError, 0, BlendFidelityBounds.PositionMaximumMeters);
        Assert.True(result.MaximumNormalErrorDegrees > BlendFidelityBounds.AngleMaximumDegrees);
        Assert.Null(fixture.Geometry.EncloseWithinBounds(fixture.Window, fixture.Palette,
            BlendFidelityBounds.PositionMaximumMeters, BlendFidelityBounds.AngleMaximumDegrees, token));
    }

    /// <summary>Optional proof cancellation and resource refusal preserve exact identity and the spent persistent allowance.</summary>
    [Fact]
    public async Task OptionalMotionPreservesCancellationAndPersistentWorkFailure()
    {
        var fixture = Prepare();
        using var canceled = new CancellationTokenSource();
        await canceled.CancelAsync();
        var before = fixture.Owner.WorkItems;
        var failure = Assert.Throws<OperationCanceledException>(() => fixture.Window.TryPrepareMotion(canceled.Token));
        Assert.Equal(canceled.Token, failure.CancellationToken);
        Assert.Equal(before, fixture.Owner.WorkItems);

        fixture.Owner.ChargeWork(checked((int)(SceneSourcePoseBounds.MaximumWorkItems - fixture.Owner.WorkItems - 1)));
        before = fixture.Owner.WorkItems;
        var exhausted = Assert.Throws<NotSupportedException>(() =>
            fixture.Window.TryPrepareMotion(TestContext.Current.CancellationToken));
        Assert.True(SceneBoundResourceFailure.IsResourceFailure(exhausted));
        Assert.Equal(before, fixture.Owner.WorkItems);
        Assert.Throws<NotSupportedException>(() =>
            fixture.Window.TryPrepareMotion(TestContext.Current.CancellationToken));
        Assert.Equal(before, fixture.Owner.WorkItems);
    }

    /// <summary>Neither same-shaped foreign source poses nor later native keys can reuse a query-local motion owner.</summary>
    [Fact]
    public void MotionRejectsForeignPoseAndLaterNativeRevision()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Prepare();
        Assert.NotNull(fixture.Window.TryPrepareMotion(token));
        var foreign = Prepare();
        var substituted = fixture.Window with { SourcePose = foreign.Window.SourcePose };
        Assert.Throws<ArgumentException>(() => substituted.TryPrepareMotion(token));
        var smaller = fixture.Owner.PreparePhase(0, token).Enclose(.25f, .75f, token);
        var sameDocument = fixture.Window with { SourcePose = smaller.SourcePose };
        Assert.Throws<ArgumentException>(() => sameDocument.TryPrepareMotion(token));
        var curve = BlendAnimationCurves.Enumerate(fixture.Owner.Source.Animations[0]).First();
        fixture.Preparation.RefineGranny2(curve, ExtraKey, token);
        Assert.Throws<InvalidOperationException>(() => fixture.Window.TryPrepareMotion(token));
    }

    /// <summary>Exact native loads keep the complete geometry admission, including normal refusal, after real key insertion.</summary>
    /// <param name="reverseNormal">Retains the existing independently failing normal-direction fixture.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ConstantKeyLoadMotionPreservesGeometryAdmissionAfterRefinement(bool reverseNormal)
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Prepare(reverseNormal: reverseNormal);
        var first = BitConverter.Int32BitsToSingle(814701610);
        var last = BitConverter.Int32BitsToSingle(815149002);
        var phase = fixture.Owner.PreparePhase(0, token);
        var before = phase.Enclose(first, last, token);
        Assert.NotNull(before.TryPrepareMotion(token));
        var allowance = BlendFidelityBounds.PositionMaximumMeters * before.OptionScale;
        var original = fixture.Geometry.EncloseWithinBounds(before, fixture.Binding.Enclose(before, token),
            allowance, BlendFidelityBounds.AngleMaximumDegrees, token);
        Assert.Equal(reverseNormal, original is null);

        fixture.Owner.RefineNative(0, [BitConverter.Int32BitsToSingle(979006479)], phase.RetainedBytes, token);
        var after = fixture.Owner.PreparePhase(0, token).Enclose(first, last, token);
        Assert.NotNull(after.TryPrepareMotion(token));
        var refined = fixture.Geometry.EncloseWithinBounds(after, fixture.Binding.Enclose(after, token),
            allowance, BlendFidelityBounds.AngleMaximumDegrees, token);
        Assert.Equal(reverseNormal, refined is null);
        if (refined is not null)
        {
            Assert.InRange(refined.MaximumPositionError, 0, allowance);
            Assert.InRange(refined.MaximumNormalErrorDegrees, 0, BlendFidelityBounds.AngleMaximumDegrees);
        }
    }

    /// <summary>Builds two exact opposing translations with original byte slots and deliberately nonidentity static factors.</summary>
    private static Fixture Prepare(SceneAnimationClock? clock = null, bool reverseNormal = false,
        BlendInverseProfile? inverseProfile = null)
    {
        var token = TestContext.Current.CancellationToken;
        var plus = Native(Positive, token);
        var minus = Native(Negative, token);
        var frame = new SceneGranny2Frame(new SceneGrannySrt(Vector3.UnitX, Quaternion.Identity, Matrix4x4.Identity),
            SceneGranny2TransformComponents.Translation, SceneGranny2Precision.Pc24);
        var vertices = Positions
            .Select(static point => new SceneVertex(point, Vector3.UnitZ, Vector4.One, Vector2.Zero)).ToArray();
        var influences = SceneSkinInfluences.FromGranny2FourWeightSse(Slots, Bytes);
        var bind = Matrix4x4.CreateTranslation(-1, 0, 0);
        var source = new ModelDocument("fixture", "same-time Blender skin", [new SceneDefinition("scene", Roots)],
            [
                new SceneNode("parent", Parent, Joints), new SceneNode("plus", frame), new SceneNode("minus", frame),
                new SceneNode("mesh", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0,
                    skinIndex: 0)
            ],
            [new SceneMesh("mesh", [new ScenePrimitive("triangle", vertices, Triangle, skinInfluences: influences)])],
            skins: [new SceneSkin("skin", Joints, [bind, bind])],
            animations:
            [
                new SceneAnimation("opposing", [],
                    matrixTracks: [new SceneMatrixTrack(1, plus), new SceneMatrixTrack(2, minus)],
                    durationSeconds: 1, clock: clock)
            ],
            units: new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.ZUp);
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(source, token);
        var layout = BlendNativeHierarchyLayout.Create(source, Direct, token);
        var preparation = new BlendGrannySrtPreparation();
        var owner = BlendNativeHierarchyPreparation.Create(evaluator, layout, preparation, 2, token,
            inverseProfile: inverseProfile);
        var rest = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateTranslation(2, 0, 0));
        var helper = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(1, 1, reverseNormal ? -1 : 1) *
                                                          Matrix4x4.CreateTranslation(1, 0, 0));
        var factors = BlendArmatureStaticBounds.Create(source, 0, 2, [rest, rest], [helper, helper], token);
        owner.PrepareArmatures([factors], token);
        var binding = BlendArmatureSceneBinding.Prepare(layout, factors, token, owner.ChargeWork,
            owner.InverseProfile.Schedule);
        var lanes = BlendSkinLaneLowering.Create(source, token);
        var geometry = BlendNativeSkinGeometry.Prepare(binding, 3, 0, lanes.Primitive(0, 0)!, token, owner.ChargeWork);
        var window = owner.PreparePhase(0, token).Enclose(0, 1, token);
        return new Fixture(owner, preparation, evaluator, geometry, window, binding.Enclose(window, token), binding);
    }

    /// <summary>
    ///     Creates a position-only Granny curve at times zero and two with identity rest and explicit PC precision
    ///     policies.
    /// </summary>
    /// <param name="positions">Packed three-component position controls for the shared key times.</param>
    /// <param name="token">Cancellation token passed to curve construction.</param>
    private static SceneGranny2SrtCurve Native(float[] positions, CancellationToken token)
    {
        return new SceneGranny2SrtCurve(SceneGrannySrt.Identity, new SceneGrannyCurve(1, 3, NativeTimes, positions),
            null, null,
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, token);
    }

    /// <summary>Groups the prepared source, destination and interval objects used together by the skin-motion assertions.</summary>
    /// <param name="Owner">Prepared native hierarchy owner.</param>
    /// <param name="Preparation">Prepared Granny curves.</param>
    /// <param name="Evaluator">Source pose evaluator.</param>
    /// <param name="Geometry">Prepared skin geometry.</param>
    /// <param name="Window">Hierarchy interval used by the assertions.</param>
    /// <param name="Palette">Destination armature palette for that interval.</param>
    /// <param name="Binding">Armature binding associated with the source scene.</param>
    private sealed record Fixture(
        BlendNativeHierarchyPreparation Owner,
        BlendGrannySrtPreparation Preparation,
        ScenePoseEvaluator Evaluator,
        BlendNativeSkinGeometry Geometry,
        BlendNativeHierarchyWindow Window,
        BlendArmatureDestinationPalette Palette,
        BlendArmatureSceneBinding Binding);
}
