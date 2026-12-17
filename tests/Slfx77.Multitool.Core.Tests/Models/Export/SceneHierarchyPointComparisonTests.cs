// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Scalar = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     Checks point-contracted parent evidence without removing independent hierarchy, palette or point execution
///     losses.
/// </summary>
public sealed class SceneHierarchyPointComparisonTests
{
    private const float Delta = 1f / 1024;
    private static readonly Vector3 Point = new(1024.25f, -255.5f, 63.75f);
    private static readonly Matrix4x4 Bind = Matrix4x4.CreateTranslation(8, -4, 2);
    private static readonly Matrix4x4 Child = Matrix4x4.CreateTranslation(-1032, 260, -66);

    /// <summary>
    ///     Authoritative world snapshots support independent destination contraction through rotated ancestors and both
    ///     skin schedules.
    /// </summary>
    /// <param name="mixedWeights">Retains repeated, negative and zero slots instead of a sole unit influence.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DestinationReferenceContractionContainsRotatedDeepChain(bool mixedWeights)
    {
        var token = TestContext.Current.CancellationToken;
        var (joint, output, locals) = DestinationFixture(token);
        Assert.Null(joint.PointComparison);
        Assert.Equal(locals.Length, joint.DestinationPointComparisonWork);
        var palette = SceneSkinPositionCertificate.Prepare([joint], [Bind], output, token);
        var control = SceneSkinPositionCertificate.Prepare([WithoutPointComparison(joint)], [Bind], output, token);
        int[] indices = [0, 0, 0, 0];
        float[] weights = mixedWeights ? [.75f, -.25f, .5f, 0] : [0, 1, 0, 0];
        var proof = SceneSkinPositionCertificate.Enclose(palette, indices, weights, weights, Point, token);
        var previous = SceneSkinPositionCertificate.Enclose(control, indices, weights, weights, Point, token);
        Assert.Equal(previous.Position.ReferencePosition, proof.Position.ReferencePosition);
        Assert.Equal(previous.Position.SourceArithmeticErrors, proof.Position.SourceArithmeticErrors);
        Assert.Equal(previous.LinearMap.DestinationErrors, proof.LinearMap.DestinationErrors);
        Assert.Equal(previous.WeightConversionAxisErrors, proof.WeightConversionAxisErrors);
        Assert.Equal(control.Joint(0).DestinationRuntime.Components, palette.Joint(0).DestinationRuntime.Components);
        Assert.True(
            Enumerable.Range(0, 3).Any(axis =>
                proof.Position.DestinationErrors[axis] < previous.Position.DestinationErrors[axis]),
            $"Contracted [{string.Join(", ", proof.Position.DestinationErrors)}]; original [{string.Join(", ", previous.Position.DestinationErrors)}].");
        for (var axis = 0; axis < 3; axis++)
        {
            Assert.InRange(proof.Position.DestinationErrors[axis], 0, previous.Position.DestinationErrors[axis]);
        }

        Bound[] jointPoint =
            [Bound.Exact(Point.X + 8), Bound.Exact(Point.Y - 4), Bound.Exact(Point.Z + 2), Bound.Exact(1)];
        var contracted = new double[3];
        var uncontracted = new double[3];
        Assert.True(joint.TryContractDestinationPoint(jointPoint, output, contracted, token));
        Assert.All(contracted, static error => Assert.True(double.IsFinite(error) && error >= 0));
        Assert.False(WithoutPointComparison(joint)
            .TryContractDestinationPoint(jointPoint, output, uncontracted, token));
        Assert.All(uncontracted, static error => Assert.Equal(0d, error));
        var scaled = jointPoint.ToArray();
        scaled[3] = Bound.Exact(2);
        Assert.False(joint.TryContractDestinationPoint(scaled, output, uncontracted, token));
        Assert.False(joint.TryContractDestinationPoint(jointPoint, null, uncontracted, token));
        var attribution = proof.DestinationAttribution;
        var controlAttribution = previous.DestinationAttribution;
        Assert.True(attribution.RefinementRan);
        Assert.True(controlAttribution.RefinementRan);
        Assert.Equal(mixedWeights ? 3 : 1, attribution.ActiveCount);
        Assert.Equal(!mixedWeights, attribution.HasSingleUnitInfluence);
        Assert.Equal(0, controlAttribution.ContractedSlots);
        Assert.True(attribution.ContractedSlots >= 1);
        for (var axis = 0; axis < 3; axis++)
        {
            Assert.Equal(controlAttribution.PaletteRoundoff[axis], attribution.PaletteRoundoff[axis]);
            Assert.InRange(attribution.HierarchyContraction[axis], 0, controlAttribution.HierarchyContraction[axis]);
            Assert.Equal(Math.Min(attribution.OriginalBound[axis], attribution.RefinedBound[axis]),
                proof.Position.DestinationErrors[axis]);
            Assert.Equal(-2, controlAttribution.SingleUnitCutDepth[axis]);
            Assert.Equal(SceneHierarchyPointBoundKind.None,
                controlAttribution.SingleUnitHierarchyAttribution[axis].Kind);
            if (mixedWeights)
            {
                Assert.Equal(SceneHierarchyPointBoundKind.None, attribution.SingleUnitHierarchyAttribution[axis].Kind);
            }
            else
            {
                Assert.NotEqual(SceneHierarchyPointBoundKind.None,
                    attribution.SingleUnitHierarchyAttribution[axis].Kind);
                Assert.Equal(attribution.SingleUnitCutDepth[axis],
                    attribution.SingleUnitHierarchyAttribution[axis].CutDepth);
            }

            if (mixedWeights)
            {
                Assert.Equal(-2, attribution.SingleUnitCutDepth[axis]);
            }
            else
            {
                Assert.True(attribution.SingleUnitCutDepth[axis] >= -1);
            }
        }

        ReadOnlySpan<float> samples = [0, .5f, 1];
        foreach (var sample in samples)
        {
            for (var profile = 0; profile < 4; profile++)
            for (var schedule = 0; schedule < 2; schedule++)
            {
                var fused = schedule != 0;
                var world = Matrix4x4.CreateScale(1 + sample * Delta, 1 + sample * 2 * Delta, 1 + sample * 3 * Delta);
                foreach (var local in locals)
                {
                    world = Product(Matrix4x4.CreateScale(2),
                        Product(Matrix4x4.CreateScale(.5f) * local, world, fused, profile), fused, profile);
                }

                var stored = Product(Bind, world, fused, profile);
                for (var grouping = 0; grouping < 2; grouping++)
                {
                    var actual = Skin(Point, stored, weights, grouping != 0, fused, profile);
                    for (var axis = 0; axis < 3; axis++)
                    {
                        Assert.InRange(actual[axis],
                            proof.Position.ReferencePosition[axis].Low - proof.Position.DestinationErrors[axis],
                            proof.Position.ReferencePosition[axis].High + proof.Position.DestinationErrors[axis]);
                    }
                }
            }
        }
    }

    /// <summary>Equal-valued foreign reference or root owners cannot borrow the separate destination recurrence.</summary>
    [Fact]
    public void DestinationReferenceOwnershipAndCancellationPreserveFallback()
    {
        var token = TestContext.Current.CancellationToken;
        var (joint, output, _) = DestinationFixture(token);
        var recurrence = Assert.IsType<SceneHierarchyPointComparison>(joint.DestinationPointComparison);
        var foreignReference = new SceneAffineMatrixEnvelope(joint.ReferenceWorld.Components);
        Assert.False(recurrence.MatchesDestinationReference(foreignReference, output));
        var foreign = new SceneHierarchyNodeError(foreignReference, joint.SourceArithmeticErrors.ToArray(),
                joint.DestinationErrors.ToArray(), joint.SourceDocumentWorld,
                joint.SourceDocumentArithmeticErrors.ToArray(),
                joint.SourceDocumentRuntimeWorld, joint.DestinationRuntimeWorld)
            { DestinationPointComparison = recurrence };
        var palette = SceneSkinPositionCertificate.Prepare([foreign], [Bind], output, token);
        var bind = Assert.IsType<SceneSkinBindError>(palette.Joint(0).BindError);
        Scalar[] point =
            [Scalar.Constant(Point.X), Scalar.Constant(Point.Y), Scalar.Constant(Point.Z), Scalar.Constant(1)];
        var errors = new double[3];
        bind.DestinationErrors(point, output, errors, token);
        for (var axis = 0; axis < 3; axis++)
        {
            Assert.Equal(bind.DestinationError(point, axis), errors[axis]);
        }

        var otherOutput = new SceneHierarchyOutputTransform(output.IdealSourceTransform,
            output.ActualDestinationRoot, output.MaximumRootComponentErrors.ToArray());
        Assert.False(recurrence.MatchesDestinationReference(joint.ReferenceWorld, otherOutput));
        Bound[] input = [Bound.Exact(2), Bound.Exact(3), Bound.Exact(4), Bound.Exact(1)];
        var retained = errors.ToArray();
        Assert.False(recurrence.TryEnclose(input, otherOutput, errors, token));
        Assert.Equal(retained, errors);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Equal(canceled.Token, Assert.Throws<OperationCanceledException>(() =>
            bind.DestinationErrors(point, output, errors, canceled.Token)).CancellationToken);
        Assert.Equal(retained, errors);
        bind.DestinationErrors(point.AsSpan(0, 3), output, errors, token);
        Assert.All(errors, static error => Assert.Equal(double.PositiveInfinity, error));
    }

    /// <summary>
    ///     Ancestor translation cancels before magnitudes while all existing arrays and independently executed losses
    ///     survive.
    /// </summary>
    /// <param name="native">Selects qualified PC53 source world composition.</param>
    /// <param name="converted">Adds a signed nonunit output permutation and an actual destination root edge.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void AncestorContractionContainsIndependentSchedules(bool native, bool converted)
    {
        var token = TestContext.Current.CancellationToken;
        var (palette, control, output) = Prepare(native, converted);
        int[] indices = [0, 0, 0, 0];
        float[] weights = [0, 1, BitConverter.Int32BitsToSingle(int.MinValue), 0];
        var proof = SceneSkinPositionCertificate.Enclose(palette, indices, weights, weights, Point, token);
        var previous = SceneSkinPositionCertificate.Enclose(control, indices, weights, weights, Point, token);
        Assert.True(proof.MaximumEuclideanDisplacement < previous.MaximumEuclideanDisplacement / 8,
            $"Contracted {proof.MaximumEuclideanDisplacement:R}; matrix-only {previous.MaximumEuclideanDisplacement:R}.");
        AssertReportingUnchanged(previous, proof);
        Assert.Equal(control.Joint(0).Source, palette.Joint(0).Source);
        Assert.Equal(control.Joint(0).Destination, palette.Joint(0).Destination);
        Assert.Equal(control.Joint(0).SourceRuntime.Components, palette.Joint(0).SourceRuntime.Components);
        Assert.Equal(control.Joint(0).DestinationRuntime.Components, palette.Joint(0).DestinationRuntime.Components);
        Assert.Equal(control.Joint(0).RuntimeComparisonErrors, palette.Joint(0).RuntimeComparisonErrors);

        ReadOnlySpan<float> samples = [1, 1.25f, 1.5f, 1.75f, 2];
        var halfChild = Matrix4x4.CreateScale(.5f) * Child;
        foreach (var scale in samples)
        {
            for (var profile = 0; profile < 4; profile++)
            for (var sourceSchedule = 0; sourceSchedule < (native ? 1 : 2); sourceSchedule++)
            {
                var sourceWorld = native
                    ? SceneGrannySrtMath.ComposeWorld(Child, Parent(scale))
                    : Product(Child, Parent(scale), sourceSchedule != 0, profile);
                var sourcePalette = Product(Bind, sourceWorld, sourceSchedule != 0, profile);
                var source = ScenePositionDeformation.Skin(Point,
                    new SceneSkinInfluences(4, indices, weights), 0, [sourcePalette], token);
                for (var destinationSchedule = 0; destinationSchedule < 2; destinationSchedule++)
                {
                    var fused = destinationSchedule != 0;
                    var parent = converted
                        ? Product(Parent(scale + Delta), output, fused, profile)
                        : Parent(scale + Delta);
                    var world = Product(Matrix4x4.CreateScale(2), Product(halfChild, parent, fused, profile), fused,
                        profile);
                    var destinationPalette = Product(Bind, world, fused, profile);
                    Check(proof, source, output, Skin(Point, destinationPalette, weights, false, fused, profile));
                    Check(proof, source, output, Skin(Point, destinationPalette, weights, true, fused, profile));
                }
            }
        }
    }

    /// <summary>
    ///     The terminal actual-root difference remains nonzero after all source-local contractions and affects every
    ///     output axis.
    /// </summary>
    [Fact]
    public void RootOutputLossIsChargedAfterContraction()
    {
        var token = TestContext.Current.CancellationToken;
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var actualMatrix = Matrix4x4.Identity with { M11 = 1 + Delta, M12 = -Delta, M13 = 2 * Delta };
        var actual = SceneAffineMatrixEnvelope.FromMatrix(actualMatrix);
        var rootErrors = new double[16];
        rootErrors[0] = Delta;
        rootErrors[1] = Delta;
        rootErrors[2] = 2 * Delta;
        var output = new SceneHierarchyOutputTransform(identity, actual, rootErrors);
        var local = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateTranslation(-1024, 0, 0));
        var joint = SceneHierarchyArithmeticCertificate.Enclose(
            [new SceneHierarchyConversionNode(null, local, 0, [local])], output, token)[0];
        var recurrence = Assert.IsType<SceneHierarchyPointComparison>(joint.PointComparison);
        Bound[] point = [Bound.Exact(1024.25), Bound.Exact(0), Bound.Exact(0), Bound.Exact(1)];
        var errors = new double[3];
        Assert.True(recurrence.TryEnclose(point, output, errors, token));
        for (var axis = 0; axis < 3; axis++)
        {
            Assert.InRange(.25 * rootErrors[axis], 0, errors[axis]);
        }

        var palette = SceneSkinPositionCertificate.Prepare([joint], [Matrix4x4.Identity], output, token);
        var control =
            SceneSkinPositionCertificate.Prepare([WithoutPointComparison(joint)], [Matrix4x4.Identity], output, token);
        var storedPoint = new Vector3(1024.25f, 0, 0);
        var proof = SceneSkinPositionCertificate.Enclose(palette, [0], [1], [1], storedPoint, token);
        var previous = SceneSkinPositionCertificate.Enclose(control, [0], [1], [1], storedPoint, token);
        // Singleton palette images retain signed root cancellation. Refined stored-product rounding may
        // further tighten their bound, but every axis must still charge the independently known root loss.
        for (var axis = 0; axis < 3; axis++)
        {
            Assert.InRange(proof.Position.MaximumAbsoluteAxisErrors[axis], .25 * rootErrors[axis],
                previous.Position.MaximumAbsoluteAxisErrors[axis]);
        }

        Assert.InRange(proof.MaximumEuclideanDisplacement, 0, previous.MaximumEuclideanDisplacement);
        AssertReportingUnchanged(previous, proof);
        var destinationWorld = Product(Matrix4x4.CreateTranslation(-1024, 0, 0), actualMatrix, true, 0);
        Check(proof, new Vector3(.25f, 0, 0), Matrix4x4.Identity,
            Skin(storedPoint, destinationWorld, [1], true, true, 0));
    }

    /// <summary>Changed, nonunit or multiple active influences keep exactly the previous combined comparison.</summary>
    [Fact]
    public void OtherInfluenceShapesDoNotUseHierarchyContraction()
    {
        var token = TestContext.Current.CancellationToken;
        var (palette, control, _) = Prepare(false, true);
        // Two independently indexed palette entries exercise the multijoint gate, including duplicate zero slots.
        palette = new SceneSkinPositionPalette([palette.Joint(0), palette.Joint(0)], palette.Output);
        control = new SceneSkinPositionPalette([control.Joint(0), control.Joint(0)], control.Output);
        int[] indices = [0, 1, 0, 1];
        (float[] Source, float[] Written)[] cases =
        [
            ([.5f, 0, 0, 0], [.5f, 0, 0, 0]),
            ([-1, 0, 0, 0], [-1, 0, 0, 0]),
            ([.5f, .5f, 0, 0], [.5f, .5f, 0, 0]),
            ([1, 0, 0, 0], [MathF.BitIncrement(1), 0, 0, 0]),
            ([1, 0, 0, 0], [0, 0, 0, 0])
        ];
        foreach (var (source, written) in cases)
        {
            var proof = SceneSkinPositionCertificate.Enclose(palette, indices, source, written, Point, token);
            var previous = SceneSkinPositionCertificate.Enclose(control, indices, source, written, Point, token);
            AssertReportingUnchanged(previous, proof);
            Assert.Equal(previous.Position.MaximumAbsoluteAxisErrors, proof.Position.MaximumAbsoluteAxisErrors);
            Assert.Equal(previous.MaximumEuclideanDisplacement, proof.MaximumEuclideanDisplacement);
        }
    }

    /// <summary>The optional depth cap does not reject a deeper original hierarchy or accidentally restart a missing chain.</summary>
    [Fact]
    public void DepthLimitPreservesOriginalEvidenceAndFallback()
    {
        var token = TestContext.Current.CancellationToken;
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var nodes = new SceneHierarchyConversionNode[SceneHierarchyPointComparison.MaximumDepth + 2];
        for (var index = 0; index < nodes.Length; index++)
        {
            nodes[index] = new SceneHierarchyConversionNode(index == 0 ? null : index - 1, identity, 0, [identity]);
        }

        var hierarchy = SceneHierarchyArithmeticCertificate.Enclose(nodes, token);
        var lastAvailable = Assert.IsType<SceneHierarchyPointComparison>(hierarchy[^3].PointComparison);
        Assert.Null(hierarchy[^2].PointComparison);
        Assert.Null(hierarchy[^1].PointComparison);
        Bound[] point = [Bound.Exact(2), Bound.Exact(-3), Bound.Exact(.5), Bound.Exact(1)];
        var errors = new double[3];
        Assert.True(lastAvailable.TryEnclose(point, null, errors, token));
        var palette =
            SceneSkinPositionCertificate.Prepare([hierarchy[^1]], [Matrix4x4.Identity], cancellationToken: token);
        var bind = Assert.IsType<SceneSkinBindError>(palette.Joint(0).BindError);
        Scalar[] scalars = [Scalar.Constant(2), Scalar.Constant(-3), Scalar.Constant(.5), Scalar.Constant(1)];
        bind.ComparisonErrors(scalars, null, errors, token);
        for (var axis = 0; axis < 3; axis++)
        {
            Assert.Equal(bind.ComparisonError(scalars, axis, null), errors[axis]);
        }

        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Equal(canceled.Token, Assert.Throws<OperationCanceledException>(() =>
            lastAvailable.TryEnclose(point, null, errors, canceled.Token)).CancellationToken);

        var destination = nodes
            .Select(static node => new SceneHierarchyDestinationNode(node.ParentIndex, node.DestinationFactors))
            .ToArray();
        var stored = Enumerable.Repeat(identity, nodes.Length).ToArray();
        var snapshots =
            SceneHierarchyArithmeticCertificate.EncloseSourceWorlds(stored, destination, cancellationToken: token);
        Assert.Equal(SceneHierarchyPointComparison.MaximumDepth, snapshots[^3].DestinationPointComparisonWork);
        Assert.Null(snapshots[^2].DestinationPointComparison);
        Assert.Null(snapshots[^1].DestinationPointComparison);
        var snapshotPalette =
            SceneSkinPositionCertificate.Prepare([snapshots[^1]], [Matrix4x4.Identity], cancellationToken: token);
        var snapshotBind = Assert.IsType<SceneSkinBindError>(snapshotPalette.Joint(0).BindError);
        snapshotBind.DestinationErrors(scalars, null, errors, token);
        for (var axis = 0; axis < 3; axis++)
        {
            Assert.Equal(snapshotBind.DestinationError(scalars, axis), errors[axis]);
        }
    }

    /// <summary>
    ///     Private copies, complete result publication and exact output identity prevent partial or unrelated evidence
    ///     reuse.
    /// </summary>
    [Fact]
    public void OptionalFailuresKeepCallerBoundsAndOwnedEvidence()
    {
        var token = TestContext.Current.CancellationToken;
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var contributions = new double[16];
        contributions[0] = .125;
        contributions[5] = .25;
        contributions[10] = .5;
        var root = Assert.IsType<SceneHierarchyPointComparison>(
            SceneHierarchyPointComparison.TryCreate(identity, null, null, contributions));
        Bound[] point = [Bound.Exact(2), Bound.FromBounds(-3, 4), Bound.FromBounds(-.5, .25), Bound.Exact(1)];
        var expected = new double[3];
        Assert.True(root.TryEnclose(point, null, expected, token));
        Array.Fill(contributions, double.NaN);
        var actual = new double[3];
        Assert.True(root.TryEnclose(point, null, actual, token));
        Assert.Equal(expected, actual);
        Assert.InRange(.25, 0, actual[0]);
        Assert.InRange(1, 0, actual[1]);
        Assert.InRange(.25, 0, actual[2]);
        Assert.Null(SceneHierarchyPointComparison.TryCreate(identity, null, null, contributions));

        var output = new SceneHierarchyOutputTransform(identity, identity, new double[16]);
        var unavailable = new SceneHierarchyNodeError(identity, new double[16], new double[16], identity,
            new double[16], identity, identity);
        Assert.Null(SceneHierarchyPointComparison.TryCreate(identity, unavailable, null, new double[16]));
        var withParent = new SceneHierarchyNodeError(identity, new double[16], new double[16], identity,
            new double[16], identity, identity, null, root);
        Assert.Null(SceneHierarchyPointComparison.TryCreate(identity, withParent, output, new double[16]));
        double[] expectedRetained = [7, 8, 9];
        var retained = expectedRetained.ToArray();
        Assert.False(root.TryEnclose(point, output, retained, token));
        Assert.Equal(expectedRetained, retained);
        point[3] = Bound.Exact(0);
        Assert.False(root.TryEnclose(point, null, retained, token));
        Assert.Equal(expectedRetained, retained);
        point[3] = Bound.Exact(1);
        point[0] = Bound.Exact(double.MaxValue);
        var scale = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(2));
        var overflow =
            Assert.IsType<SceneHierarchyPointComparison>(
                SceneHierarchyPointComparison.TryCreate(scale, withParent, null, new double[16]));
        Assert.False(overflow.TryEnclose(point, null, retained, token));
        Assert.Equal(expectedRetained, retained);
    }

    /// <summary>
    ///     Original inactive-slot overflow, invalid point premises and cancellation cannot be bypassed by optional
    ///     evidence.
    /// </summary>
    [Fact]
    public void OriginalAdmissionAndCancellationRemainRequired()
    {
        var token = TestContext.Current.CancellationToken;
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var scale = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(4));
        var hierarchy = SceneHierarchyArithmeticCertificate.Enclose(
        [
            new SceneHierarchyConversionNode(null, identity, 0, [identity]),
            new SceneHierarchyConversionNode(null, scale, 0, [scale])
        ], token);
        var palette = SceneSkinPositionCertificate.Prepare(hierarchy,
            [Matrix4x4.Identity, Matrix4x4.Identity], cancellationToken: token);
        var large = new Vector3(float.MaxValue / 2, 0, 0);
        _ = SceneSkinPositionCertificate.Enclose(palette, [0], [1], [1], large, token);
        Assert.Throws<NotSupportedException>(() => SceneSkinPositionCertificate.Enclose(palette,
            [0, 1], [1, 0], [1, 0], large, token));
        var bind = Assert.IsType<SceneSkinBindError>(palette.Joint(0).BindError);
        Scalar[] invalid =
            [new(Bound.Exact(2), default, default, .25), Scalar.Constant(0), Scalar.Constant(0), Scalar.Constant(1)];
        var errors = new double[3];
        bind.ComparisonErrors(invalid, null, errors, token);
        Assert.All(errors, static value => Assert.Equal(double.PositiveInfinity, value));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Equal(canceled.Token, Assert.Throws<OperationCanceledException>(() =>
            bind.ComparisonErrors(invalid, null, errors, canceled.Token)).CancellationToken);
        Assert.Equal(canceled.Token, Assert.Throws<OperationCanceledException>(() =>
            SceneSkinPositionCertificate.Enclose(palette, [0], [1], [1], Point, canceled.Token)).CancellationToken);
    }

    /// <summary>
    ///     Builds exact authoritative worlds and two-factor rotated destination chains under an independently uncertain
    ///     root.
    /// </summary>
    /// <param name="token">Cancellation for the original complete matrix proof.</param>
    /// <returns>The final joint, exact phase output owner and actual local matrices for independent execution.</returns>
    private static (SceneHierarchyNodeError Joint, SceneHierarchyOutputTransform Output, Matrix4x4[] Locals)
        DestinationFixture(CancellationToken token)
    {
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var root = identity.Components.ToArray();
        var rootErrors = new double[16];
        for (var axis = 0; axis < 3; axis++)
        {
            rootErrors[axis * 5] = (axis + 1) * Delta;
            root[axis * 5] = Bound.FromBounds(1, 1 + rootErrors[axis * 5]);
        }

        var output = new SceneHierarchyOutputTransform(identity, new SceneAffineMatrixEnvelope(root), rootErrors);
        var rotation = new Matrix4x4(0, 1, 0, 0, -1, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1);
        var locals = Enumerable.Repeat(rotation, 12).ToArray();
        locals[^1] = Child;
        var worlds = new SceneAffineMatrixEnvelope[locals.Length];
        var nodes = new SceneHierarchyDestinationNode[locals.Length];
        var world = Matrix4x4.Identity;
        for (var index = 0; index < nodes.Length; index++)
        {
            world = locals[index] * world;
            worlds[index] = SceneAffineMatrixEnvelope.FromMatrix(world);
            nodes[index] = new SceneHierarchyDestinationNode(index == 0 ? null : index - 1,
            [
                SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(2)),
                SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(.5f) * locals[index])
            ]);
        }

        var hierarchy = SceneHierarchyArithmeticCertificate.EncloseSourceWorlds(worlds, nodes, output, token);
        Assert.Same(worlds[^1], hierarchy[^1].SourceDocumentWorld);
        return (hierarchy[^1], output, locals);
    }

    /// <summary>Builds truthful paired moving local domains with two destination factors and a matrix-only control.</summary>
    /// <param name="native">Source hierarchy multiplication policy.</param>
    /// <param name="converted">Optional signed output permutation.</param>
    /// <returns>Identical palettes except the optional ancestor contraction, plus the ideal output matrix.</returns>
    private static (SceneSkinPositionPalette Palette, SceneSkinPositionPalette Control, Matrix4x4 Output) Prepare(
        bool native, bool converted)
    {
        var token = TestContext.Current.CancellationToken;
        var outputMatrix = converted
            ? new Matrix4x4(0, .5f, 0, 0, 0, 0, -.25f, 0, 2, 0, 0, 0, 0, 0, 0, 1)
            : Matrix4x4.Identity;
        var outputEnvelope = SceneAffineMatrixEnvelope.FromMatrix(outputMatrix);
        var output = converted
            ? new SceneHierarchyOutputTransform(outputEnvelope, outputEnvelope, new double[16])
            : null;
        var source = ParentRange(1, 2);
        var destination = ParentRange(1 + Delta, 2 + Delta);
        var difference = new double[16];
        difference[0] = Delta;
        var child = SceneAffineMatrixEnvelope.FromMatrix(Child);
        var halfChild = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(.5f) * Child);
        var twice = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(2));
        var joint = SceneHierarchyArithmeticCertificate.Enclose(
        [
            new SceneHierarchyConversionNode(null, source, difference, [destination]),
            new SceneHierarchyConversionNode(0, child, 0, [twice, halfChild],
                native ? SceneWorldComposition.Granny1Pc53 : SceneWorldComposition.Standard)
        ], output, token)[1];
        Assert.NotNull(joint.PointComparison);
        var control = WithoutPointComparison(joint);
        Assert.Equal(joint.RuntimeComparisonErrors, control.RuntimeComparisonErrors);
        return (SceneSkinPositionCertificate.Prepare([joint], [Bind], output, token),
            SceneSkinPositionCertificate.Prepare([control], [Bind], output, token), outputMatrix);
    }

    /// <summary>Copies the original immutable evidence without granting optional point-contracted authority.</summary>
    /// <param name="joint">A fully admitted hierarchy node.</param>
    /// <returns>The unchanged matrix-only comparison contract.</returns>
    private static SceneHierarchyNodeError WithoutPointComparison(SceneHierarchyNodeError joint)
    {
        return new SceneHierarchyNodeError(joint.ReferenceWorld,
            joint.SourceArithmeticErrors.ToArray(), joint.DestinationErrors.ToArray(), joint.SourceDocumentWorld,
            joint.SourceDocumentArithmeticErrors.ToArray(), joint.SourceDocumentRuntimeWorld,
            joint.DestinationRuntimeWorld,
            joint.RuntimeComparisonErrors.ToArray());
    }

    /// <summary>Creates an actual moving parent with a subnormal second scale to exercise flushing profiles.</summary>
    /// <param name="scale">Stored first scale.</param>
    /// <returns>The actual affine parent.</returns>
    private static Matrix4x4 Parent(float scale)
    {
        return Matrix4x4.Identity with { M11 = scale, M22 = 32 * float.Epsilon };
    }

    /// <summary>Encloses all stored parent scales in the paired source or destination domain.</summary>
    /// <param name="first">Minimum first scale.</param>
    /// <param name="last">Maximum first scale.</param>
    /// <returns>The complete affine parent image.</returns>
    private static SceneAffineMatrixEnvelope ParentRange(double first, double last)
    {
        var values = SceneAffineMatrixEnvelope.FromMatrix(Parent(1)).Components.ToArray();
        values[0] = Bound.FromBounds(first, last);
        return new SceneAffineMatrixEnvelope(values);
    }

    /// <summary>Requires unchanged reference-relative, weight and direction evidence after combined-only refinement.</summary>
    /// <param name="expected">Original matrix-only skin proof.</param>
    /// <param name="actual">Point-contracted skin proof.</param>
    private static void AssertReportingUnchanged(SceneSkinPositionError expected, SceneSkinPositionError actual)
    {
        Assert.Equal(expected.Position.ReferencePosition, actual.Position.ReferencePosition);
        Assert.Equal(expected.Position.SourceArithmeticErrors, actual.Position.SourceArithmeticErrors);
        Assert.Equal(expected.Position.DestinationErrors, actual.Position.DestinationErrors);
        Assert.Equal(expected.WeightConversionAxisErrors, actual.WeightConversionAxisErrors);
        Assert.Equal(expected.LinearMap.Reference.Components, actual.LinearMap.Reference.Components);
        Assert.Equal(expected.LinearMap.SourceDocumentReference.Components,
            actual.LinearMap.SourceDocumentReference.Components);
        Assert.Equal(expected.LinearMap.SourceDocumentErrors, actual.LinearMap.SourceDocumentErrors);
        Assert.Equal(expected.LinearMap.SourceArithmeticErrors, actual.LinearMap.SourceArithmeticErrors);
        Assert.Equal(expected.LinearMap.DestinationErrors, actual.LinearMap.DestinationErrors);
    }

    /// <summary>Executes an independent stored affine matrix product with separately selected FMA and denormal behavior.</summary>
    /// <param name="left">First actual matrix.</param>
    /// <param name="right">Second actual matrix.</param>
    /// <param name="fused">Whether each accumulation uses FMA.</param>
    /// <param name="profile">DAZ and FTZ flags.</param>
    /// <returns>The independently rounded product.</returns>
    private static Matrix4x4 Product(Matrix4x4 left, Matrix4x4 right, bool fused, int profile)
    {
        var result = new Matrix4x4();
        for (var row = 0; row < 4; row++)
        for (var axis = 0; axis < 4; axis++)
        for (var lane = 0; lane < 4; lane++)
        {
            result[row, axis] = Accumulate(result[row, axis], left[row, lane], right[lane, axis], fused, profile);
        }

        return result;
    }

    /// <summary>Executes all retained slots under either weighted-point or weighted-matrix grouping.</summary>
    /// <param name="point">Actual stored point.</param>
    /// <param name="palette">Actual stored palette matrix.</param>
    /// <param name="weights">All original slots.</param>
    /// <param name="grouped">Selects matrix blending before the point dot.</param>
    /// <param name="fused">FMA accumulation choice.</param>
    /// <param name="profile">DAZ and FTZ flags.</param>
    /// <returns>The independently stored destination point.</returns>
    private static Vector3 Skin(Vector3 point, Matrix4x4 palette, float[] weights, bool grouped, bool fused,
        int profile)
    {
        var matrix = palette;
        if (grouped)
        {
            matrix = new Matrix4x4();
            foreach (var weight in weights)
            {
                for (var row = 0; row < 4; row++)
                for (var axis = 0; axis < 3; axis++)
                {
                    matrix[row, axis] = Accumulate(matrix[row, axis], palette[row, axis], weight, fused, profile);
                }
            }
        }

        var result = Vector3.Zero;
        for (var axis = 0; axis < 3; axis++)
        {
            var dot = 0f;
            for (var row = 0; row < 4; row++)
            {
                dot = Accumulate(dot, row < 3 ? point[row] : 1, matrix[row, axis], fused, profile);
            }

            if (grouped)
            {
                result[axis] = dot;
            }
            else
            {
                foreach (var weight in weights)
                {
                    result[axis] = Accumulate(result[axis], dot, weight, fused, profile);
                }
            }
        }

        return result;
    }

    /// <summary>Evaluates a separately rounded or fused stored multiply-add with explicit DAZ and FTZ.</summary>
    /// <param name="sum">Stored accumulator.</param>
    /// <param name="left">Stored first factor.</param>
    /// <param name="right">Stored second factor.</param>
    /// <param name="fused">FMA choice.</param>
    /// <param name="profile">Bit zero enables DAZ; bit one enables FTZ.</param>
    /// <returns>The actual stored result.</returns>
    private static float Accumulate(float sum, float left, float right, bool fused, int profile)
    {
        var daz = (profile & 1) != 0;
        var ftz = (profile & 2) != 0;
        sum = Flush(sum, daz);
        left = Flush(left, daz);
        right = Flush(right, daz);
        if (fused)
        {
            return Flush(MathF.FusedMultiplyAdd(left, right, sum), ftz);
        }

        return Flush(sum + Flush(Flush(left * right, ftz), daz), ftz);
    }

    /// <summary>Flushes only subnormal values when the selected runtime profile requires it.</summary>
    /// <param name="value">Stored operand or result.</param>
    /// <param name="enabled">Whether flushing applies.</param>
    /// <returns>The stored value or exact zero.</returns>
    private static float Flush(float value, bool enabled)
    {
        return enabled && float.IsSubnormal(value) ? 0 : value;
    }

    /// <summary>Checks every actual axis after ideal output is applied to the source's completed stored point.</summary>
    /// <param name="proof">The combined skin proof.</param>
    /// <param name="source">Source point after its final Float32 store.</param>
    /// <param name="output">Exact signed power-of-two output transform.</param>
    /// <param name="destination">Independent destination point.</param>
    private static void Check(SceneSkinPositionError proof, Vector3 source, Matrix4x4 output, Vector3 destination)
    {
        for (var axis = 0; axis < 3; axis++)
        {
            var converted = (double)source.X * output[0, axis] + (double)source.Y * output[1, axis] +
                            (double)source.Z * output[2, axis];
            Assert.InRange(Math.Abs(converted - destination[axis]), 0, proof.Position.MaximumAbsoluteAxisErrors[axis]);
        }
    }
}
