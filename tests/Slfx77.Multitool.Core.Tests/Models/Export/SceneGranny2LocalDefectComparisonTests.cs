// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Tests.Models.Export;

/// <summary>Checks paired native local defects against the existing qualified complete-point comparison.</summary>
public sealed class SceneGranny2LocalDefectComparisonTests
{
    private static readonly Matrix4x4 IdealOutput = Matrix4x4.CreateScale(2, -.5f, 1.5f);
    private static readonly int[] Slots = [0, 0, 0, 0];
    private static readonly int[] RootParent = [-1];

    /// <summary>A complete hierarchy comparison retains quaternion cancellation while enclosing every stored scalar-component sample.</summary>
    /// <param name="precision">The original native PC24 or PC53 frame policy.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void NativeQuaternionPointImageImprovesCompleteHierarchyBound(SceneGranny2Precision precision)
    {
        var token = TestContext.Current.CancellationToken;
        const double mismatch = 1d / 1048576;
        var translation = new Vector3(1, -2, .25f);
        var frame = Frame(translation, new Quaternion(.5f, .5f, .5f, .5f), precision);
        var low = BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(.5f) - 16);
        var high = BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(.5f) + 16);
        var lanes = SceneGranny2FrameBounds.FromFrame(frame, token).Lanes.ToArray();
        lanes[6] = Bound.FromBounds(low, high);
        var bounds = new SceneGranny2FrameBounds(lanes, frame.Components, precision);
        var local = SceneGranny2TransformBounds.BuildLocalComposite(bounds, token);
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var worldLanes = SceneGranny2TransformBounds.ComposeWorld(bounds, identity, token).Components.ToArray();
        // Widen only the valid source-world enclosure so completed matrix cuts cannot hide the local improvement.
        for (var lane = 0; lane < worldLanes.Length; lane++)
            if ((lane & 3) != 3) worldLanes[lane] = Bound.FromBounds(worldLanes[lane].Low - 1, worldLanes[lane].High + 1);
        var world = new SceneAffineMatrixEnvelope(worldLanes);
        var document = new ModelDocument("granny2", "parallel native point hierarchy",
            [new SceneDefinition("scene", [0])], [new SceneNode("root", frame)], []);
        var pose = new SceneSourcePoseEnclosure(document, null, 0, 1, [local], [world], [], [bounds], RootParent);
        var written = frame.ComposeWorld(Matrix4x4.Identity, token);
        written.M41 += (float)mismatch;
        written.M42 += (float)mismatch;
        written.M43 += (float)mismatch;
        var hierarchy = SceneHierarchyArithmeticCertificate.EncloseSourceWorlds(pose.WorldMatrices,
            [new SceneHierarchyDestinationNode(null, [SceneAffineMatrixEnvelope.FromMatrix(written)])], null, token);
        var comparison = Assert.IsType<SceneHierarchyPointComparison>(hierarchy[0].DestinationPointComparison);
        Bound[] point = [Bound.Exact(1), Bound.Exact(1), Bound.Exact(1), Bound.Exact(1)];
        var errors = new double[3];
        Assert.True(comparison.TryEnclose(point, null, errors, token));

        Assert.True(comparison.TryContractNative(pose, 0, point, null, errors, [], [], token));

        // Each old independent-column dot adds (.5 + w) and (.5 - w). Their unrelated
        // endpoints alone cost high-low, before rounding; the written translation adds mismatch.
        var coefficientOnlyFloor = (double)high - low + mismatch;
        for (var axis = 0; axis < 3; axis++)
            Assert.True(errors[axis] < coefficientOnlyFloor,
                $"Axis {axis}: complete bound {errors[axis]:R}, coefficient-only floor {coefficientOnlyFloor:R}.");
        var destination = Apply(Vector3.One, written);
        for (var w = low; w <= high; w = MathF.BitIncrement(w))
        {
            var sample = Frame(translation, new Quaternion(.5f, .5f, .5f, w), precision);
            var source = Apply(Vector3.One, sample.ComposeWorld(Matrix4x4.Identity, token));
            for (var axis = 0; axis < 3; axis++)
            {
                var actual = Math.Abs(destination[axis] - source[axis]);
                Assert.InRange(actual, 0, errors[axis]);
                if (BitConverter.SingleToInt32Bits(w) == BitConverter.SingleToInt32Bits(.5f)) Assert.Equal(mismatch, actual);
            }
        }
    }

    /// <summary>A complete hierarchy retains opposite quaternion responses until after a mixed-axis output projection.</summary>
    /// <param name="precision">The unchanged native PC24 or PC53 frame policy.</param>
    /// <param name="intervalInputs">Varies point and output coefficients independently to check the full Cartesian enclosure.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24, false)]
    [InlineData(SceneGranny2Precision.Pc53, false)]
    [InlineData(SceneGranny2Precision.Pc24, true)]
    [InlineData(SceneGranny2Precision.Pc53, true)]
    public void ProjectedQuaternionPointImageRetainsCrossAxisCancellation(SceneGranny2Precision precision, bool intervalInputs)
    {
        var token = TestContext.Current.CancellationToken;
        const double mismatch = 1d / 1048576;
        var translation = new Vector3(1, -2, .25f);
        var frame = Frame(translation, new Quaternion(.5f, .5f, .5f, .5f), precision);
        var low = BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(.5f) - 16);
        var high = BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(.5f) + 16);
        var lanes = SceneGranny2FrameBounds.FromFrame(frame, token).Lanes.ToArray();
        lanes[6] = Bound.FromBounds(low, high);
        var bounds = new SceneGranny2FrameBounds(lanes, frame.Components, precision);
        var local = SceneGranny2TransformBounds.BuildLocalComposite(bounds, token);
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var worldLanes = SceneGranny2TransformBounds.ComposeWorld(bounds, identity, token).Components.ToArray();
        // The same valid widening as the local-coordinate fixture keeps complete world cuts from hiding the defect.
        for (var lane = 0; lane < worldLanes.Length; lane++)
            if ((lane & 3) != 3) worldLanes[lane] = Bound.FromBounds(worldLanes[lane].Low - 1, worldLanes[lane].High + 1);
        var world = new SceneAffineMatrixEnvelope(worldLanes);
        var document = new ModelDocument("granny2", "projected native point hierarchy",
            [new SceneDefinition("scene", [0])], [new SceneNode("root", frame)], []);
        var pose = new SceneSourcePoseEnclosure(document, null, 0, 1, [local], [world], [], [bounds], RootParent);
        var written = frame.ComposeWorld(Matrix4x4.Identity, token);
        written.M42 += (float)mismatch;
        var shear = intervalInputs ? Bound.FromBounds(.875, 1.125) : Bound.Exact(1);
        var projected = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity with { M32 = 1 }).Components.ToArray();
        projected[9] = shear;
        var outputImage = new SceneAffineMatrixEnvelope(projected);
        var output = new SceneHierarchyOutputTransform(outputImage, outputImage, new double[16]);
        var hierarchy = SceneHierarchyArithmeticCertificate.EncloseSourceWorlds(pose.WorldMatrices,
            [new SceneHierarchyDestinationNode(null, [SceneAffineMatrixEnvelope.FromMatrix(written)])], output, token);
        var comparison = Assert.IsType<SceneHierarchyPointComparison>(hierarchy[0].DestinationPointComparison);
        Bound[] point = [intervalInputs ? Bound.FromBounds(.75, 1.25) : Bound.Exact(1), Bound.Exact(0), Bound.Exact(0), Bound.Exact(1)];
        var errors = new double[3];
        Assert.True(comparison.TryEnclose(point, output, errors, token));
        var original = errors.ToArray();

        Assert.True(comparison.TryContractNative(pose, 0, point, output, errors, [], [], token));

        if (!intervalInputs)
        {
            // UnitX gives native Y=.5+w and Z=.5-w. Y'=Y+Z cancels w before rounding;
            // independently boxed local axes cost high-low, plus the real written translation mismatch.
            var independentlyMappedFloor = (double)high - low + mismatch;
            Assert.True(errors[1] < independentlyMappedFloor,
                $"Projected Y: complete bound {errors[1]:R}, independent-axis floor {independentlyMappedFloor:R}.");
        }
        else
        {
            // Independently mapping the old signed Y/Z boxes can choose low W for Y and high W for Z.
            // Their positive endpoints alone cost this floor at maximum x and shear, before any rounding.
            // The centered defect must improve the complete bound despite both independent input ranges.
            var independentlyMappedFloor = mismatch + point[0].High * ((.5 - low) + shear.High * (high - .5));
            Assert.True(errors[1] < independentlyMappedFloor,
                $"Interval projected Y: complete bound {errors[1]:R}, independent-axis floor {independentlyMappedFloor:R}.");
        }
        for (var axis = 0; axis < 3; axis++) Assert.InRange(errors[axis], 0, original[axis]);
        foreach (var x in Samples(point[0]))
            foreach (var coefficient in Samples(shear))
            {
                var samplePoint = new Vector3(x, 0, 0);
                var sampleOutput = Matrix4x4.Identity with { M32 = coefficient };
                var destination = Apply(samplePoint, written * sampleOutput);
                for (var w = low; w <= high; w = MathF.BitIncrement(w))
                {
                    var sample = Frame(translation, new Quaternion(.5f, .5f, .5f, w), precision);
                    var source = Map(Apply(samplePoint, sample.ComposeWorld(Matrix4x4.Identity, token)), sampleOutput);
                    for (var axis = 0; axis < 3; axis++) Assert.InRange(Math.Abs(destination[axis] - source[axis]), 0, errors[axis]);
                    if (BitConverter.SingleToInt32Bits(w) == BitConverter.SingleToInt32Bits(.5f))
                        Assert.Equal(mismatch, Math.Abs(destination[1] - source[1]));
                }
            }
    }

    /// <summary>A qualified normalized source remains enclosed after projection with independent point and output uncertainty.</summary>
    /// <param name="precision">The source sampler and finalizer's original arithmetic policy.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void ProjectedNormalizedSourceContainsExecutedSamples(SceneGranny2Precision precision)
    {
        var token = TestContext.Current.CancellationToken;
        var z = Around(-.6787619f);
        var w = Around(.7343584f);
        var source = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, null,
            new SceneGrannyCurve(1, 4, [0, 1], [0, 0, (float)z.Low, (float)w.Low, 0, 0, (float)z.High, (float)w.High]),
            null, precision, precision, token);
        var frame = SceneGranny2SrtBounds.EncloseDefined(source, .25f, .75f, token);
        Assert.NotNull(frame.NormalizedRotationEvidence);
        var plain = new SceneGranny2FrameBounds(frame.Lanes, frame.Components, frame.Precision,
            frame.RotationSigns, [], frame.SseRotationImage!.ToArray());
        Bound[] point = [Bound.FromBounds(.75, 1.25), Bound.Exact(-.5), Bound.Exact(.25), Bound.Exact(1)];
        var shear = Bound.FromBounds(.875, 1.125);
        var matrix = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity with { M32 = 1 }).Components.ToArray();
        matrix[9] = shear;
        Bound[] projection = [matrix[0], matrix[1], matrix[2], matrix[4], matrix[5], matrix[6], matrix[8], matrix[9], matrix[10]];
        var world = SceneGranny2TransformBounds.ComposeWorld(frame, SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity), token);
        var nativePoint = new Bound[4];
        var mapped = new Bound[4];
        Assert.True(SceneHierarchyPointComparison.TransformPoint(point, world, nativePoint));
        Assert.True(SceneHierarchyPointComparison.TransformPoint(nativePoint, new SceneAffineMatrixEnvelope(matrix), mapped));
        var original = mapped[..3];
        var result = original.ToArray();
        Assert.True(SceneGranny2SsePointImages.TryContractProjected(plain, point.AsSpan(0, 3), projection, original, token));
        Assert.True(SceneGranny2SsePointImages.TryContractProjected(frame, point.AsSpan(0, 3), projection, result, token));
        for (var axis = 0; axis < 3; axis++)
        {
            Assert.True(result[axis].Low >= original[axis].Low);
            Assert.True(result[axis].High <= original[axis].High);
        }
        foreach (var time in Samples(Bound.FromBounds(.25, .75)))
            foreach (var x in Samples(point[0]))
                foreach (var coefficient in Samples(shear))
                {
                    var actual = Map(Apply(new Vector3(x, -.5f, .25f), source.SampleFrame(time, token)
                        .ComposeWorld(Matrix4x4.Identity, token)), Matrix4x4.Identity with { M32 = coefficient });
                    for (var axis = 0; axis < 3; axis++) Assert.InRange(actual[axis], result[axis].Low, result[axis].High);
                }
    }

    /// <summary>Invalid optional projected images and cancellation preserve every already completed result lane.</summary>
    [Fact]
    public void ProjectedPointFailuresRemainAtomic()
    {
        var token = TestContext.Current.CancellationToken;
        var frame = SceneGranny2FrameBounds.FromFrame(Frame(Vector3.Zero, Quaternion.Identity, SceneGranny2Precision.Pc53), token);
        Bound[] point = [Bound.Exact(1), Bound.Exact(0), Bound.Exact(0)];
        Bound[] projection = [Bound.Exact(1), Bound.Exact(0), Bound.Exact(0),
            Bound.Exact(0), Bound.Exact(1), Bound.Exact(0), Bound.Exact(0), Bound.Exact(1), Bound.Exact(1)];
        Bound[] disjoint = [Bound.FromBounds(-100, 100), Bound.FromBounds(-100, 100), Bound.Exact(1000)];
        var before = disjoint.ToArray();
        Assert.False(SceneGranny2SsePointImages.TryContractProjected(frame, point, projection, disjoint, token));
        Assert.Equal(before, disjoint);
        projection[0] = Bound.Exact(double.NaN);
        Assert.False(SceneGranny2SsePointImages.TryContractProjected(frame, point, projection, disjoint, token));
        Assert.Equal(before, disjoint);
        Assert.Throws<ArgumentException>(() => SceneGranny2SsePointImages.TryContractProjected(frame,
            point, new Bound[8], disjoint, token));
        var canceled = new CancellationToken(true);
        var failure = Assert.Throws<OperationCanceledException>(() => SceneGranny2SsePointImages.TryContractProjected(frame,
            point, projection, disjoint, canceled));
        Assert.Equal(canceled, failure.CancellationToken);
        Assert.Equal(before, disjoint);
    }

    /// <summary>Shared point uncertainty cancels locally while actual nonunit native samples remain enclosed.</summary>
    /// <param name="precision">The unchanged source arithmetic policy.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void PairedLocalsImproveTheAlreadyQualifiedPointImage(SceneGranny2Precision precision)
    {
        var fixture = Create(precision);
        var point = PointBox();
        var comparison = Assert.IsType<SceneHierarchyPointComparison>(fixture.Hierarchy[^1].DestinationPointComparison);
        var original = Baseline(fixture, comparison, point);
        var errors = original.ToArray();
        var cuts = new int[3];
        var diagnostics = new SceneHierarchyPointAxisAttribution[3];

        Assert.True(comparison.TryContractNative(fixture.Pose, 2, point, fixture.Output,
            errors, cuts, diagnostics, TestContext.Current.CancellationToken));

        for (var axis = 0; axis < 3; axis++)
            Assert.True(errors[axis] < .1 * original[axis],
                $"Axis {axis}: paired {errors[axis]:R}, qualified baseline {original[axis]:R}.");
        AssertSamples(fixture, point, errors);
        Assert.Equal(original, Baseline(fixture, comparison, point));
    }

    /// <summary>Opposing final-axis local defects cancel across edges or a completed cut while independent world rounding remains.</summary>
    /// <param name="stopAtRoot">Uses an unsupported native root edge so only the completed signed ancestor cut can finish the proof.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OpposingNativeDefectsRetainWorldRounding(bool stopAtRoot)
    {
        var token = TestContext.Current.CancellationToken;
        var (pose, frames, hierarchy, writtenWorld) = OpposingDefects(stopAtRoot);
        var comparison = Assert.IsType<SceneHierarchyPointComparison>(hierarchy[^1].DestinationPointComparison);
        Bound[] point = [Bound.Exact(0), Bound.Exact(0), Bound.Exact(0), Bound.Exact(1)];
        var errors = new double[3];
        Assert.True(comparison.TryEnclose(point, null, errors, token));
        var original = errors.ToArray();
        var cuts = new int[3];
        var diagnostics = new SceneHierarchyPointAxisAttribution[3];

        Assert.True(comparison.TryContractNative(pose, 1, point, null, errors, cuts, diagnostics, token));
        var withoutDiagnostics = original.ToArray();
        var withoutDiagnosticCuts = new int[3];
        Assert.True(comparison.TryContractNative(pose, 1, point, null, withoutDiagnostics, withoutDiagnosticCuts, [], token));
        Assert.Equal(withoutDiagnostics, errors);
        Assert.Equal(withoutDiagnosticCuts, cuts);

        var sourceWorld = frames[1].ComposeWorld(frames[0].ComposeWorld(Matrix4x4.Identity, token), token);
        var source = Apply(Vector3.Zero, sourceWorld);
        var destination = Apply(Vector3.Zero, writtenWorld);
        Assert.NotEqual(source[0], destination[0]);
        for (var axis = 0; axis < 3; axis++)
        {
            // The old unsigned native traversal charges both opposing unit defects. Widened source-world
            // translations prevent its independent world-image cuts from already proving their cancellation.
            Assert.True(errors[axis] < .01 && errors[axis] < original[axis] / 10,
                $"Axis {axis}: signed {errors[axis]:R}, prior completed image {original[axis]:R}.");
            Assert.True(diagnostics[axis].DescendantRoundoff > 0);
            Assert.InRange(diagnostics[axis].DescendantRoundoff, 0, errors[axis]);
            Assert.InRange(Math.Abs(destination[axis] - source[axis]), 0, errors[axis]);
            Assert.Equal(stopAtRoot ? 1 : -1, cuts[axis]);
            if (stopAtRoot)
                Assert.True(diagnostics[axis].Kind is SceneHierarchyPointBoundKind.NativeSignedPrefixCut or
                    SceneHierarchyPointBoundKind.NativeJointEdgeCut);
            else Assert.Equal(SceneHierarchyPointBoundKind.SignedLocalTraversal, diagnostics[axis].Kind);
            if (stopAtRoot)
            {
                Assert.Equal(diagnostics[axis].DescendantRoundoff, diagnostics[axis].Prefix);
                Assert.True(diagnostics[axis].HasSignedDifference);
                Assert.Equal(Math.Max(Math.Abs(diagnostics[axis].SignedDifferenceLow),
                    Math.Abs(diagnostics[axis].SignedDifferenceHigh)), diagnostics[axis].Tail);
                var operands = diagnostics[axis].CutOperands;
                if (diagnostics[axis].Kind == SceneHierarchyPointBoundKind.NativeJointEdgeCut)
                {
                    Assert.False(operands.Available);
                }
                else
                {
                    Assert.True(operands.Available);
                    var combined = operands.SignedPrefix + operands.SignedCut;
                    Assert.Equal(diagnostics[axis].SignedDifferenceLow, combined.Low);
                    Assert.Equal(diagnostics[axis].SignedDifferenceHigh, combined.High);
                    Assert.Equal(hierarchy[0].DestinationRuntimeWorld.Components[12 + axis], operands.Row3.Runtime);
                    Assert.Equal(hierarchy[0].ReferenceWorld.Components[12 + axis], operands.Row3.Reference);
                    Assert.Equal(hierarchy[0].DestinationErrors[12 + axis], operands.Row3.ComponentError);
                    Assert.Equal(Bound.Exact(1), operands.Row3.Point);
                }
            }
            else Assert.False(diagnostics[axis].CutOperands.Available);
        }
    }

    /// <summary>A real destination-root translation survives the cancellation of matching native local factors.</summary>
    /// <param name="precision">The unchanged source arithmetic policy.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void RealDestinationMismatchIsNotCanceled(SceneGranny2Precision precision)
    {
        var fixture = Create(precision, shiftedOutput: true);
        var point = PointBox();
        var comparison = Assert.IsType<SceneHierarchyPointComparison>(fixture.Hierarchy[^1].DestinationPointComparison);
        var errors = Baseline(fixture, comparison, point);
        Assert.True(comparison.TryContractNative(fixture.Pose, 2, point, fixture.Output,
            errors, [], [], TestContext.Current.CancellationToken));

        var centerWorld = SampleWorld(fixture, .5f, -.5f);
        var actualSource = Map(Apply(new Vector3(.5f, -.25f, 1), centerWorld), IdealOutput);
        var actualDestination = Apply(new Vector3(.5f, -.25f, 1), fixture.DestinationWorld);
        var mismatch = Math.Abs(actualDestination[0] - actualSource[0]);
        Assert.InRange(mismatch, .124999, .125001);
        Assert.True(errors[0] >= mismatch);
        AssertSamples(fixture, point, errors);
    }

    /// <summary>Every source owner and parent edge must match, including intermediate nodes and the output owner.</summary>
    /// <param name="failure">The independently invalid optional provenance or dispatch premise.</param>
    [Theory]
    [InlineData("intermediate-owner")]
    [InlineData("starting-owner")]
    [InlineData("parent")]
    [InlineData("output")]
    [InlineData("scale-shear")]
    public void UnsupportedEvidencePreservesEveryCompletedLane(string failure)
    {
        var fixture = Create(SceneGranny2Precision.Pc53, scaleShear: failure == "scale-shear");
        var worlds = fixture.Pose.WorldMatrices.ToArray();
        var nodes = fixture.DestinationNodes.ToArray();
        if (failure == "intermediate-owner") worlds[1] = new SceneAffineMatrixEnvelope(worlds[1].Components);
        if (failure == "starting-owner") worlds[2] = new SceneAffineMatrixEnvelope(worlds[2].Components);
        if (failure == "parent") nodes[2] = new SceneHierarchyDestinationNode(0, nodes[2].DestinationFactors);
        var hierarchy = SceneHierarchyArithmeticCertificate.EncloseSourceWorlds(worlds, nodes, fixture.Output,
            TestContext.Current.CancellationToken);
        var comparison = Assert.IsType<SceneHierarchyPointComparison>(hierarchy[^1].DestinationPointComparison);
        var errors = new double[3];
        var cuts = new int[3];
        var diagnostics = new SceneHierarchyPointAxisAttribution[3];
        Assert.True(comparison.TryEnclose(PointBox(), fixture.Output, errors, cuts, diagnostics,
            TestContext.Current.CancellationToken));
        var before = errors.ToArray();
        var previousCuts = cuts.ToArray();
        var previousDiagnostics = diagnostics.ToArray();
        var output = failure == "output" ? CreateOutput(false) : fixture.Output;

        Assert.False(comparison.TryContractNative(fixture.Pose, 2, PointBox(), output,
            errors, cuts, diagnostics, TestContext.Current.CancellationToken));

        Assert.Equal(before, errors);
        Assert.Equal(previousCuts, cuts);
        Assert.Equal(previousDiagnostics, diagnostics);
    }

    /// <summary>Cancellation preserves the original completed bound and both diagnostic buffers with the exact token.</summary>
    [Fact]
    public void CancellationCannotPublishPartialRefinement()
    {
        var fixture = Create(SceneGranny2Precision.Pc24);
        var comparison = Assert.IsType<SceneHierarchyPointComparison>(fixture.Hierarchy[^1].DestinationPointComparison);
        var errors = Baseline(fixture, comparison, PointBox());
        var before = errors.ToArray();
        int[] cuts = [11, 12, 13];
        var previousCuts = cuts.ToArray();
        SceneHierarchyPointAxisAttribution[] diagnostics =
        [new() { Prefix = 17 }, new() { Prefix = 18 }, new() { Prefix = 19 }];
        var previousDiagnostics = diagnostics.ToArray();
        var canceled = new CancellationToken(true);

        var failure = Assert.Throws<OperationCanceledException>(() => comparison.TryContractNative(
            fixture.Pose, 2, PointBox(), fixture.Output, errors, cuts, diagnostics, canceled));

        Assert.Equal(canceled, failure.CancellationToken);
        Assert.Equal(before, errors);
        Assert.Equal(previousCuts, cuts);
        Assert.Equal(previousDiagnostics, diagnostics);
    }

    /// <summary>Three prepaid traversals count each active slot independently and keep the existing 256-ancestor ceiling.</summary>
    [Fact]
    public void AccountingRetainsTheExistingTraversalCap()
    {
        var token = TestContext.Current.CancellationToken;
        foreach (var depth in new[] { 1, 256, 257 })
        {
            var frame = new SceneGranny2Frame(SceneGrannySrt.Identity,
                SceneGranny2TransformComponents.None, SceneGranny2Precision.Pc24);
            var nodes = Enumerable.Range(0, depth).Select(index => new SceneNode("copy", frame,
                index + 1 < depth ? new[] { index + 1 } : [])).ToArray();
            var document = new ModelDocument("granny2", "paired depth accounting",
                [new SceneDefinition("scene", [0])], nodes, [],
                skins: [new SceneSkin("skin", [depth - 1], [Matrix4x4.Identity], 0)]);
            var pose = SceneSourcePoseBounds.Enclose(ScenePoseEvaluator.CreateSourceSpace(document, token),
                null, 0, 1, cancellationToken: token);
            var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
            var destination = Enumerable.Range(0, depth).Select(index =>
                new SceneHierarchyDestinationNode(index == 0 ? null : index - 1, [identity])).ToArray();
            var hierarchy = SceneHierarchyArithmeticCertificate.EncloseSourceWorlds(pose.WorldMatrices, destination, null, token);
            var source = SceneSkinPositionCertificate.PrepareSourcePalettes([hierarchy[^1]],
                [Matrix4x4.Identity], pose, 0, null, token);

            Assert.Equal(3 * Math.Min(depth, 256), SceneSkinPositionCertificate.Granny2ReferenceImageWork(source, Slots, [1, 0, 0, 0]));
            Assert.Equal(6 * Math.Min(depth, 256), SceneSkinPositionCertificate.Granny2ReferenceImageWork(source, Slots, [1, -1, 0, 0]));
            Assert.Equal(0, SceneSkinPositionCertificate.Granny2ReferenceImageWork(source, Slots, [0, 0, 0, 0]));
            if (depth == 257) Assert.Null(hierarchy[^1].DestinationPointComparison);
            else Assert.NotNull(hierarchy[^1].DestinationPointComparison);
        }
    }

    /// <summary>The joint parent cut beats the complete old matrix/path/native-cut baseline without dropping translation or an older prefix.</summary>
    /// <param name="precedingEdge">Adds an independently nonzero older signed prefix before the fused edge.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void JointLastEdgeCutImprovesCompleteBaseline(bool precedingEdge)
    {
        var token = TestContext.Current.CancellationToken;
        var (pose, hierarchy) = JointEdgeFixture(precedingEdge);
        var node = hierarchy.Count - 1;
        var comparison = Assert.IsType<SceneHierarchyPointComparison>(hierarchy[node].DestinationPointComparison);
        Bound[] point = [Bound.FromBounds(1, 2), Bound.Exact(0), Bound.Exact(0), Bound.Exact(1)];
        var nativeImage = new Bound[4];
        Assert.True(SceneGranny2WorldPointImages.TryEnclose(pose, node, point.AsSpan(0, 3), nativeImage, null, token));
        var original = new double[3];
        Assert.True(comparison.TryEnclose(point, null, original, [], [], nativeImage.AsSpan(0, 3), token));
        var errors = original.ToArray();
        var cuts = new int[3];
        var diagnostics = new SceneHierarchyPointAxisAttribution[3];

        Assert.True(comparison.TryContractNative(pose, node, point, null, errors, cuts, diagnostics, token));

        // With the unsupported root, the complete OLD native minimum is 45/16 (or 199/64 with
        // the preceding edge), before nonnegative world losses. The widened child image cut has
        // the same or a larger maximum; direct source-image subtraction is also wider. The old
        // one-edge centered/quaternion refinements do not narrow this scalar affine interval.
        var oldCompleteFloor = precedingEdge ? 199d / 64 : 45d / 16;
        var jointCeiling = precedingEdge ? 45d / 16 : 81d / 32;
        Assert.True(original[0] >= oldCompleteFloor);
        Assert.InRange(errors[0], 0, jointCeiling + 1d / 1024);
        Assert.True(errors[0] < oldCompleteFloor - 1d / 8);
        Assert.Equal(precedingEdge ? 2 : 1, cuts[0]);
        Assert.Equal(SceneHierarchyPointBoundKind.NativeJointEdgeCut, diagnostics[0].Kind);
        Assert.False(diagnostics[0].CutOperands.Available);
        Assert.True(diagnostics[0].DescendantRoundoff > 0);
        Assert.Equal(diagnostics[0].DescendantRoundoff, diagnostics[0].Prefix);
        Assert.Equal(diagnostics[0].Tail, Math.Max(Math.Abs(diagnostics[0].SignedDifferenceLow),
            Math.Abs(diagnostics[0].SignedDifferenceHigh)));
        ReadOnlySpan<double> points = [1d, 1.5d, 2d];
        ReadOnlySpan<double> scales = [7d / 8, 15d / 16, 1d];
        foreach (var x in points)
            foreach (var scale in scales)
            {
                // Dyadic values/products are exact binary64; the native source is (x+.25)*scale.
                // Dropping the prior prefix underestimates the preceding-edge maximum 89/32.
                var written = 2 * x + (precedingEdge ? .75 : .5);
                var source = (x + .25) * scale;
                Assert.InRange(Math.Abs(written - source), 0, errors[0]);
            }
    }

    /// <summary>A sound preexisting complete bound tighter than this optional candidate remains unchanged.</summary>
    [Fact]
    public void WiderJointCutCannotReplaceCompleteInputMinimum()
    {
        var (pose, hierarchy) = JointEdgeFixture(false);
        var comparison = Assert.IsType<SceneHierarchyPointComparison>(hierarchy[^1].DestinationPointComparison);
        Bound[] point = [Bound.FromBounds(1, 2), Bound.Exact(0), Bound.Exact(0), Bound.Exact(1)];
        // Exact monotonic dyadic source/destination arithmetic proves 81/32 for this fixture.
        // The optional interval result adds nonnegative world losses, so it must preserve this bound.
        double[] errors = [81d / 32, 0, 0];
        var before = errors.ToArray();
        int[] cuts = [7, 8, 9];
        var previousCuts = cuts.ToArray();
        SceneHierarchyPointAxisAttribution[] diagnostics = [new() { Prefix = 11 }, new(), new()];
        var previousDiagnostics = diagnostics.ToArray();

        Assert.False(comparison.TryContractNative(pose, 1, point, null, errors, cuts, diagnostics,
            TestContext.Current.CancellationToken));

        Assert.Equal(before, errors);
        Assert.Equal(previousCuts, cuts);
        Assert.Equal(previousDiagnostics, diagnostics);
    }

    /// <summary>Every independent dyadic corner of the full affine residual is enclosed, including all four translation rows.</summary>
    [Fact]
    public void JointEdgeCutContainsIndependentDyadicCorners()
    {
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity).Components.ToArray();
        var written = identity.ToArray();
        var native = identity.ToArray();
        var runtime = identity.ToArray();
        var reference = identity.ToArray();
        Bound[] point = [Bound.FromBounds(-1, 2), Bound.FromBounds(-2, 1), Bound.Exact(.5), Bound.Exact(1)];
        written[1] = Bound.FromBounds(-.5, .25);
        native[4] = Bound.FromBounds(-.25, .5);
        runtime[6] = Bound.FromBounds(-.5, .5);
        reference[2] = Bound.FromBounds(-.25, .25);
        written[13] = Bound.FromBounds(.25, .5);
        native[14] = Bound.FromBounds(-.5, -.25);
        runtime[12] = Bound.Exact(.75);
        reference[13] = Bound.Exact(-.75);
        var result = new Bound[3];
        Assert.True(SceneHierarchyPointComparison.TryEncloseJointNativeEdgeCut(point,
            new SceneAffineMatrixEnvelope(written), native, new SceneAffineMatrixEnvelope(runtime),
            new SceneAffineMatrixEnvelope(reference), result, TestContext.Current.CancellationToken));

        // Exactly eight independent variables, each occurring to degree at most one: all extrema
        // of this multi-affine polynomial lie at corners. This is not a general sampled proof.
        for (var mask = 0; mask < 256; mask++)
        {
            double[] p = [Endpoint(point[0], mask, 0), Endpoint(point[1], mask, 1), .5, 1];
            var l = written.Select(static value => value.Low).ToArray();
            var n = native.Select(static value => value.Low).ToArray();
            var r = runtime.Select(static value => value.Low).ToArray();
            var c = reference.Select(static value => value.Low).ToArray();
            l[1] = Endpoint(written[1], mask, 2);
            n[4] = Endpoint(native[4], mask, 3);
            r[6] = Endpoint(runtime[6], mask, 4);
            c[2] = Endpoint(reference[2], mask, 5);
            l[13] = Endpoint(written[13], mask, 6);
            n[14] = Endpoint(native[14], mask, 7);
            // Independently associate full four-lane point products; every dyadic result is exact here.
            var pl = DyadicPointProduct(p, l);
            var pn = DyadicPointProduct(p, n);
            var destination = DyadicPointProduct(pl, r);
            var source = DyadicPointProduct(pn, c);
            for (var axis = 0; axis < 3; axis++)
                Assert.InRange(destination[axis] - source[axis], result[axis].Low, result[axis].High);
        }
    }

    /// <summary>Malformed shape, nonfinite/nonaffine native inputs and cancellation cannot publish partial output.</summary>
    [Fact]
    public void JointEdgeCutFailurePreservesAllLanes()
    {
        var token = TestContext.Current.CancellationToken;
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var native = identity.Components.ToArray();
        Bound[] point = [Bound.Exact(1), Bound.Exact(2), Bound.Exact(3), Bound.Exact(1)];
        Bound[] result = [Bound.Exact(11), Bound.Exact(12), Bound.Exact(13)];
        var before = result.ToArray();
        native[0] = Bound.Exact(double.NaN);
        Assert.False(SceneHierarchyPointComparison.TryEncloseJointNativeEdgeCut(point, identity, native,
            identity, identity, result, token));
        Assert.Equal(before, result);
        native[0] = Bound.Exact(1);
        native[3] = Bound.Exact(.25);
        Assert.False(SceneHierarchyPointComparison.TryEncloseJointNativeEdgeCut(point, identity, native,
            identity, identity, result, token));
        Assert.Equal(before, result);
        native[3] = Bound.Exact(0);
        Assert.Throws<ArgumentException>(() => SceneHierarchyPointComparison.TryEncloseJointNativeEdgeCut(
            point, identity, new Bound[15], identity, identity, result, token));
        Assert.Equal(before, result);
        var canceled = new CancellationToken(true);
        var failure = Assert.Throws<OperationCanceledException>(() => SceneHierarchyPointComparison.TryEncloseJointNativeEdgeCut(
            point, identity, native, identity, identity, result, canceled));
        Assert.Equal(canceled, failure.CancellationToken);
        Assert.Equal(before, result);
    }

    /// <summary>Creates a supported native leaf over an explicitly unsupported scale/shear root and valid widened worlds.</summary>
    /// <param name="precedingEdge">Whether an additional leaf introduces an older positive signed prefix.</param>
    /// <returns>The same pose/source owners and completed written hierarchy used by the actual query.</returns>
    private static (SceneSourcePoseEnclosure Pose, IReadOnlyList<SceneHierarchyNodeError> Hierarchy)
        JointEdgeFixture(bool precedingEdge)
    {
        var token = TestContext.Current.CancellationToken;
        var rootFrame = new SceneGranny2Frame(SceneGrannySrt.Identity, SceneGranny2TransformComponents.ScaleShear,
            SceneGranny2Precision.Pc53);
        var leafFrame = new SceneGranny2Frame(new SceneGrannySrt(new Vector3(.25f, 0, 0), Quaternion.Identity,
            Matrix4x4.Identity), SceneGranny2TransformComponents.Translation, SceneGranny2Precision.Pc53);
        var frames = new List<SceneGranny2FrameBounds>
        {
            SceneGranny2FrameBounds.FromFrame(rootFrame, token), SceneGranny2FrameBounds.FromFrame(leafFrame, token)
        };
        var rootLanes = frames[0].Lanes.ToArray();
        rootLanes[7] = Bound.FromBounds(7d / 8, 1);
        frames[0] = new SceneGranny2FrameBounds(rootLanes, rootFrame.Components, rootFrame.Precision);
        var root = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity).Components.ToArray();
        root[0] = Bound.FromBounds(7d / 8, 1);
        var leaf = root.ToArray();
        leaf[0] = Bound.FromBounds(3d / 4, 9d / 8);
        leaf[12] = Bound.FromBounds(3d / 16, 9d / 32);
        var worlds = new List<SceneAffineMatrixEnvelope> { new(root), new(leaf) };
        var writtenLeaf = Matrix4x4.CreateScale(2, 1, 1);
        writtenLeaf.M41 = .5f;
        var destination = new List<SceneHierarchyDestinationNode>
        {
            new(null, [SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity)]),
            new(0, [SceneAffineMatrixEnvelope.FromMatrix(writtenLeaf)])
        };
        SceneNode[] nodes = [new("root", rootFrame, [1]), new("leaf", leafFrame)];
        if (precedingEdge)
        {
            var tipFrame = new SceneGranny2Frame(SceneGrannySrt.Identity, SceneGranny2TransformComponents.None,
                SceneGranny2Precision.Pc53);
            frames.Add(SceneGranny2FrameBounds.FromFrame(tipFrame, token));
            var tip = leaf.ToArray();
            tip[0] = Bound.FromBounds(.5, 1.5);
            tip[12] = Bound.FromBounds(.125, .375);
            worlds.Add(new SceneAffineMatrixEnvelope(tip));
            destination.Add(new SceneHierarchyDestinationNode(1,
                [SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateTranslation(.125f, 0, 0))]));
            nodes = [new("root", rootFrame, [1]), new("leaf", leafFrame, [2]), new("tip", tipFrame)];
        }
        var document = new ModelDocument("granny2", "joint last-edge cut", [new SceneDefinition("scene", [0])], nodes, []);
        var locals = frames.Select(frame => SceneGranny2TransformBounds.BuildLocalComposite(frame, token)).ToArray();
        var parents = precedingEdge ? new[] { -1, 0, 1 } : new[] { -1, 0 };
        var pose = new SceneSourcePoseEnclosure(document, null, 0, 1, locals, worlds.ToArray(), [],
            frames.ToArray(), parents);
        return (pose, SceneHierarchyArithmeticCertificate.EncloseSourceWorlds(worlds, destination, null, token));
    }

    /// <summary>Selects one exact dyadic corner endpoint.</summary>
    private static double Endpoint(Bound interval, int mask, int bit) =>
        (mask & (1 << bit)) == 0 ? interval.Low : interval.High;

    /// <summary>Evaluates a tiny full affine point product with exact dyadic coefficients, independently of interval code.</summary>
    private static double[] DyadicPointProduct(double[] point, double[] matrix)
    {
        var result = new double[4];
        for (var axis = 0; axis < 4; axis++)
            for (var row = 0; row < 4; row++) result[axis] += point[row] * matrix[row * 4 + axis];
        return result;
    }

    /// <summary>Creates two opposing translation defects, retaining actual native frames and nonzero stored-world arithmetic.</summary>
    /// <param name="stopAtRoot">Admits the root's complete world image but excludes its scale/shear edge from optional native traversal.</param>
    /// <returns>The original pose and frames, completed hierarchy evidence and an independently executed destination world.</returns>
    /// <remarks>Only translation enclosures are widened. Both edges retain the native identity basis,
    /// so the opposite local defects cancel without assuming shared interval endpoints.
    /// A widened root disables its cut in the full-traversal case; the other case ends at its narrow completed cut.</remarks>
    private static (SceneSourcePoseEnclosure Pose, SceneGranny2Frame[] Frames,
        IReadOnlyList<SceneHierarchyNodeError> Hierarchy, Matrix4x4 WrittenWorld) OpposingDefects(bool stopAtRoot)
    {
        var token = TestContext.Current.CancellationToken;
        var precision = SceneGranny2Precision.Pc24;
        var rootTranslation = new Vector3(1f / 5, 1f / 3, -1f / 7);
        var rootComponents = SceneGranny2TransformComponents.Translation |
            (stopAtRoot ? SceneGranny2TransformComponents.ScaleShear : SceneGranny2TransformComponents.None);
        SceneGranny2Frame[] frames =
        [
            new(new SceneGrannySrt(rootTranslation, Quaternion.Identity, Matrix4x4.Identity), rootComponents, precision),
            new(new SceneGrannySrt(new Vector3(.5f), Quaternion.Identity, Matrix4x4.Identity),
                SceneGranny2TransformComponents.Translation, precision)
        ];
        var bounds = frames.Select(frame => SceneGranny2FrameBounds.FromFrame(frame, token)).ToArray();
        var locals = bounds.Select(frame => SceneGranny2TransformBounds.BuildLocalComposite(frame, token)).ToArray();
        var rootWorld = SceneGranny2TransformBounds.ComposeWorld(bounds[0],
            SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity), token);
        SceneAffineMatrixEnvelope[] worlds = [rootWorld,
            SceneGranny2TransformBounds.ComposeWorld(bounds[1], rootWorld, token)];
        for (var index = stopAtRoot ? 1 : 0; index < worlds.Length; index++)
        {
            var lanes = worlds[index].Components.ToArray();
            for (var axis = 0; axis < 3; axis++)
                lanes[12 + axis] = Bound.FromBounds(lanes[12 + axis].Low - 1, lanes[12 + axis].High + 1);
            worlds[index] = new SceneAffineMatrixEnvelope(lanes);
        }
        var document = new ModelDocument("granny2", "opposing native edge defects",
            [new SceneDefinition("scene", [0])],
            [new SceneNode("root", frames[0], [1]), new SceneNode("leaf", frames[1])], []);
        var pose = new SceneSourcePoseEnclosure(document, null, 0, 1, locals, worlds, [], bounds, new[] { -1, 0 });
        var writtenRoot = Matrix4x4.CreateTranslation(rootTranslation + Vector3.One);
        var writtenLeaf = Matrix4x4.CreateTranslation(new Vector3(-.5f));
        SceneHierarchyDestinationNode[] destination =
        [
            new(null, [SceneAffineMatrixEnvelope.FromMatrix(writtenRoot)]),
            new(0, [SceneAffineMatrixEnvelope.FromMatrix(writtenLeaf)])
        ];
        var hierarchy = SceneHierarchyArithmeticCertificate.EncloseSourceWorlds(worlds, destination, null, token);
        return (pose, frames, hierarchy, writtenLeaf * writtenRoot);
    }

    /// <summary>Builds native nonunit frames and deliberately widens valid world bounds to isolate shared-point correlation.</summary>
    /// <remarks>The small root quaternion box is sampled independently. Widening changes neither source execution
    /// nor destination factors; the baseline receives the same existing native point-image contraction.</remarks>
    private static Fixture Create(SceneGranny2Precision precision, bool shiftedOutput = false, bool scaleShear = false)
    {
        var token = TestContext.Current.CancellationToken;
        SceneGranny2Frame[] frames =
        [
            Frame(new Vector3(.25f, -.5f, .75f), new Quaternion(0, 0, .5f, -.5f), precision),
            new(new SceneGrannySrt(new Vector3(1, -2, .5f), Quaternion.Identity, Matrix4x4.Identity),
                SceneGranny2TransformComponents.Translation, precision),
            Frame(new Vector3(-.75f, .25f, 1), new Quaternion(0, .5f, 0, -.5f), precision, scaleShear)
        ];
        var bounds = frames.Select(frame => SceneGranny2FrameBounds.FromFrame(frame, token)).ToArray();
        var rootLanes = bounds[0].Lanes.ToArray();
        rootLanes[5] = Around(.5f);
        rootLanes[6] = Around(-.5f);
        bounds[0] = new SceneGranny2FrameBounds(rootLanes, frames[0].Components, precision);
        var locals = new SceneAffineMatrixEnvelope[3];
        var worlds = new SceneAffineMatrixEnvelope[3];
        var parent = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        for (var index = 0; index < 3; index++)
        {
            locals[index] = SceneGranny2TransformBounds.BuildLocalComposite(bounds[index], token);
            worlds[index] = SceneGranny2TransformBounds.ComposeWorld(bounds[index], parent, token);
            parent = worlds[index];
        }
        for (var index = 0; index < 3; index++)
        {
            var lanes = worlds[index].Components.ToArray();
            for (var lane = 0; lane < lanes.Length; lane++)
                if ((lane & 3) != 3) lanes[lane] = Bound.FromBounds(lanes[lane].Low - 1, lanes[lane].High + 1);
            worlds[index] = new SceneAffineMatrixEnvelope(lanes);
        }
        var document = new ModelDocument("granny2", "paired native local defects", [new SceneDefinition("scene", [0])],
            [new SceneNode("root", frames[0], [1]), new SceneNode("middle", frames[1], [2]), new SceneNode("leaf", frames[2])], []);
        var pose = new SceneSourcePoseEnclosure(document, null, 0, 1, locals, worlds, [], bounds, new[] { -1, 0, 1 });
        var output = CreateOutput(shiftedOutput);
        var destinationWorld = shiftedOutput ? IdealOutput with { M41 = .125f } : IdealOutput;
        var destinationNodes = new SceneHierarchyDestinationNode[3];
        for (var index = 0; index < 3; index++)
        {
            var local = frames[index].ComposeWorld(Matrix4x4.Identity, token);
            destinationNodes[index] = new SceneHierarchyDestinationNode(index == 0 ? null : index - 1,
                [SceneAffineMatrixEnvelope.FromMatrix(local)]);
            destinationWorld = local * destinationWorld;
        }
        var hierarchy = SceneHierarchyArithmeticCertificate.EncloseSourceWorlds(worlds, destinationNodes, output, token);
        return new Fixture(pose, frames, destinationNodes, hierarchy, output, destinationWorld);
    }

    /// <summary>Runs the unchanged complete comparison with the same already available native reference image.</summary>
    private static double[] Baseline(Fixture fixture, SceneHierarchyPointComparison comparison, Bound[] point)
    {
        var token = TestContext.Current.CancellationToken;
        var native = new Bound[4];
        Assert.True(SceneGranny2WorldPointImages.TryEnclose(fixture.Pose, 2, point.AsSpan(0, 3), native, null, token));
        native[3] = Bound.Exact(1);
        var mapped = new Bound[4];
        Assert.True(SceneHierarchyPointComparison.TransformPoint(native, fixture.Output.IdealSourceTransform, mapped));
        var result = new double[3];
        Assert.True(comparison.TryEnclose(point, fixture.Output, result, [], [], mapped.AsSpan(0, 3), token));
        return result;
    }

    /// <summary>Checks independently executed source worlds at quaternion endpoints/center and every point-box corner/center combination.</summary>
    private static void AssertSamples(Fixture fixture, Bound[] point, double[] errors)
    {
        foreach (var z in Samples(Around(.5f)))
            foreach (var w in Samples(Around(-.5f)))
            {
                var sourceWorld = SampleWorld(fixture, z, w);
                foreach (var x in Samples(point[0]))
                    foreach (var y in Samples(point[1]))
                        foreach (var pz in Samples(point[2]))
                        {
                            var sample = new Vector3(x, y, pz);
                            var source = Map(Apply(sample, sourceWorld), IdealOutput);
                            var destination = Apply(sample, fixture.DestinationWorld);
                            for (var axis = 0; axis < 3; axis++)
                                Assert.InRange(Math.Abs(destination[axis] - source[axis]), 0, errors[axis]);
                        }
            }
    }

    /// <summary>Evaluates the original native composition order without using any interval helper.</summary>
    private static Matrix4x4 SampleWorld(Fixture fixture, float z, float w)
    {
        var root = Frame(new Vector3(.25f, -.5f, .75f), new Quaternion(0, 0, z, w), fixture.Frames[0].Precision);
        var world = root.ComposeWorld(Matrix4x4.Identity, TestContext.Current.CancellationToken);
        for (var index = 1; index < fixture.Frames.Length; index++)
            world = fixture.Frames[index].ComposeWorld(world, TestContext.Current.CancellationToken);
        return world;
    }

    /// <summary>Retains a nonunit quaternion and optional excluded scale/shear dispatch exactly as authored.</summary>
    private static SceneGranny2Frame Frame(Vector3 translation, Quaternion rotation, SceneGranny2Precision precision,
        bool scaleShear = false) => new(new SceneGrannySrt(translation, rotation, Matrix4x4.Identity),
        SceneGranny2TransformComponents.Translation | SceneGranny2TransformComponents.Rotation |
        (scaleShear ? SceneGranny2TransformComponents.ScaleShear : SceneGranny2TransformComponents.None), precision);

    /// <summary>Creates distinct ideal and executed output evidence, with an optional real X translation defect.</summary>
    private static SceneHierarchyOutputTransform CreateOutput(bool shifted)
    {
        var errors = new double[16];
        errors[12] = shifted ? .125 : 0;
        return new SceneHierarchyOutputTransform(SceneAffineMatrixEnvelope.FromMatrix(IdealOutput),
            SceneAffineMatrixEnvelope.FromMatrix(shifted ? IdealOutput with { M41 = .125f } : IdealOutput), errors);
    }

    /// <summary>Supplies shared exact-real point uncertainty rather than independently resampling source and destination points.</summary>
    private static Bound[] PointBox() =>
        [Bound.FromBounds(.25, 1.5), Bound.FromBounds(-.75, .5), Bound.FromBounds(.5, 2), Bound.Exact(1)];

    /// <summary>Uses two adjacent stored values on either side of an exactly represented native component.</summary>
    private static Bound Around(float value) => Bound.FromBounds(MathF.BitDecrement(MathF.BitDecrement(value)),
        MathF.BitIncrement(MathF.BitIncrement(value)));

    /// <summary>Returns finite stored endpoints and the midpoint for independent native execution checks.</summary>
    private static float[] Samples(Bound value) => [(float)value.Low, (float)((value.Low + value.High) * .5), (float)value.High];

    /// <summary>Applies a stored world without adding a point-store operation absent from the comparison contract.</summary>
    private static double[] Apply(Vector3 point, Matrix4x4 matrix) => Map([point.X, point.Y, point.Z], matrix);

    /// <summary>Uses binary64 exact-real reference dots over the small dyadic test domain.</summary>
    private static double[] Map(double[] point, Matrix4x4 matrix) =>
    [
        point[0] * matrix.M11 + point[1] * matrix.M21 + point[2] * matrix.M31 + matrix.M41,
        point[0] * matrix.M12 + point[1] * matrix.M22 + point[2] * matrix.M32 + matrix.M42,
        point[0] * matrix.M13 + point[1] * matrix.M23 + point[2] * matrix.M33 + matrix.M43
    ];

    /// <summary>Owns only immutable test inputs and independently evaluated destination samples.</summary>
    private sealed record Fixture(SceneSourcePoseEnclosure Pose, SceneGranny2Frame[] Frames,
        SceneHierarchyDestinationNode[] DestinationNodes, IReadOnlyList<SceneHierarchyNodeError> Hierarchy,
        SceneHierarchyOutputTransform Output, Matrix4x4 DestinationWorld);
}
