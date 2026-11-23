// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Tests.Models.Export;

/// <summary>Checks that completed matrix images tighten inherited execution errors before further hierarchy composition.</summary>
public sealed class SceneHierarchyRuntimeContractionTests
{
    /// <summary>A sharper constant native parent image benefits its child without replacing either ideal reference.</summary>
    /// <param name="precision">The parent's explicit native world-composition precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void NativeParentContractionReachesChildWithUnchangedReference(SceneGranny2Precision precision)
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = CreateSource(precision, true);
        var admitted = SceneSourcePoseBounds.Enclose(evaluator, null, .25f, .375f, cancellationToken: token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        var parent = SceneAffineMatrixEnvelope.FromMatrix(pose.WorldMatrices.Span[0]);
        var child = Widen(SceneAffineMatrixEnvelope.FromMatrix(pose.WorldMatrices.Span[1]));
        var loose = SceneSourcePoseTaylor.TryCreate(WithWorlds(admitted, Widen(parent), child), 100, null, token);
        var tight = SceneSourcePoseTaylor.TryCreate(WithWorlds(admitted, parent, child), 100, null, token);
        Assert.NotNull(loose);
        Assert.NotNull(tight);

        for (var phase = 0; phase < 3; phase++)
        {
            var previous = loose.World(1, phase).ToArray();
            var improved = tight.World(1, phase).ToArray();
            Assert.True(improved.Sum(lane => lane.Error) < previous.Sum(lane => lane.Error));
            for (var node = 0; node < 2; node++)
            {
                var before = loose.World(node, phase);
                var after = tight.World(node, phase);
                for (var lane = 0; lane < 16; lane++)
                {
                    AssertReferenceBits(before[lane], after[lane]);
                    Assert.InRange(after[lane].Error, 0, before[lane].Error);
                    var actual = pose.WorldMatrices.Span[node][lane / 4, lane % 4];
                    Assert.InRange(actual, after[lane].LowInclusive, after[lane].HighInclusive);
                }
            }
        }

        // Rest has no clock or sampled channels, so the stored native matrices are constant over this entire window.
        Assert.Same(child, loose.Source.WorldMatrices[1]);
        Assert.Same(child, tight.Source.WorldMatrices[1]);
        Assert.Equal(admitted.NativeFrames.ToArray(), tight.Source.NativeFrames);
    }

    /// <summary>
    ///     Actual written factor images tighten the final skin comparison while retaining a deliberate destination
    ///     displacement.
    /// </summary>
    [Fact]
    public void WrittenFactorContractionImprovesSkinBoundWithoutMutatingBorrowedMotion()
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = CreateSource(SceneGranny2Precision.Pc24, false);
        var source = SceneSourcePoseBounds.Enclose(evaluator, null, .25f, .375f, cancellationToken: token);
        var factors = new[]
        {
            CreateFactor(new Vector3(1024, -512, 256)),
            CreateFactor(new Vector3(16, 8, -4)), CreateFactor(new Vector3(48.125f, 24, -12))
        };
        var before = factors.Select(factor =>
            Enumerable.Range(0, 3).Select(phase => factor.Motion.Phase(phase).ToArray()).ToArray()).ToArray();

        // Keeps the same parent/child factor chain and borrowed graphs, changing only admitted runtime-image tightness.
        // <summary>Builds the same two-node parent/child factor chain while selecting original or widened runtime images and retaining the captured motion graphs.</summary>
        // <param name="wide">Whether to widen each factor image for the loose comparison.</param>
        // <returns>The destination nodes with unchanged factor order and parent relationship.</returns>
        SceneHierarchyDestinationNode[] Destination(bool wide)
        {
            return
            [
                new SceneHierarchyDestinationNode(null, [wide ? Widen(factors[0].Image) : factors[0].Image],
                    [factors[0].Motion]),
                new SceneHierarchyDestinationNode(0,
                    [
                        wide ? Widen(factors[1].Image) : factors[1].Image,
                        wide ? Widen(factors[2].Image) : factors[2].Image
                    ],
                    [factors[1].Motion, factors[2].Motion])
            ];
        }

        var loose = SceneGranny2MotionComparison.TryCreate(source, [0, 1], Destination(true), null, 1000, _ => { },
            token);
        var tight = SceneGranny2MotionComparison.TryCreate(source, [0, 1], Destination(false), null, 1000, _ => { },
            token);
        Assert.NotNull(loose);
        Assert.NotNull(tight);
        var previous = loose.TryPrepareSkin(0, [1], [Matrix4x4.Identity], token);
        var improved = tight.TryPrepareSkin(0, [1], [Matrix4x4.Identity], token);
        Assert.NotNull(previous);
        Assert.NotNull(improved);
        var point = new Vector3(64, 32, 16);
        var oldBound = previous.Refine([0, 0, 0, 0], [255, 0, 0, 0], [1, 0, 0, 0], point, 1, token);
        var newBound = improved.Refine([0, 0, 0, 0], [255, 0, 0, 0], [1, 0, 0, 0], point, 1, token);
        Assert.True(newBound < oldBound);
        Assert.InRange(.125, 0, newBound);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        var actualSource = SceneGranny2SkinMath.TransformPosition(point, [0, 0, 0, 0], [255, 0, 0, 0],
            pose.GetSkinMatrices(0).ToArray(), token);
        var actualDestination = Vector3.Transform(point, Matrix4x4.CreateTranslation(1088.125f, -480, 240));
        Assert.InRange(Vector3.Distance(actualSource, actualDestination), 0, newBound);
        for (var factor = 0; factor < factors.Length; factor++)
        for (var phase = 0; phase < 3; phase++)
        {
            Assert.Equal(before[factor][phase], factors[factor].Motion.Phase(phase).ToArray());
        }
    }

    /// <summary>
    ///     Additional contraction work remains charged, and its exhaustion or cancellation never publishes a partial
    ///     owner.
    /// </summary>
    [Fact]
    public void ThreePhaseContractionChargesAndCancellationRemainAtomic()
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = CreateSource(SceneGranny2Precision.Pc24, true);
        var source = SceneSourcePoseBounds.Enclose(evaluator, null, .25f, .375f, cancellationToken: token);
        var charged = 0;
        var complete = SceneSourcePoseTaylor.TryCreate(source, 25, count => charged += count, token);
        Assert.NotNull(complete);
        Assert.Equal(25, charged);
        SceneSourcePoseTaylor? published = null;
        charged = 0;
        var failure = Assert.Throws<NotSupportedException>(() => published = SceneSourcePoseTaylor.TryCreate(source,
            24, count => charged += count, token));
        Assert.True(SceneBoundResourceFailure.IsResourceFailure(failure));
        Assert.Null(published);
        Assert.Equal(24, charged);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
        charged = 0;
        var canceled = Assert.Throws<OperationCanceledException>(() => published = SceneSourcePoseTaylor.TryCreate(
            source,
            25, count =>
            {
                charged += count;
                if (charged >= 10)
                {
                    cancellation.Cancel();
                }
            }, cancellation.Token));
        Assert.Equal(cancellation.Token, canceled.CancellationToken);
        Assert.Null(published);
        Assert.Equal(10, charged);
        Assert.Same(source, complete.Source);
    }

    /// <summary>Runtime images follow noncommuting helper factors and unordered parents, applying the output root only once.</summary>
    /// <param name="withOutput">Whether an independently admitted nonuniform output scale is present.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ProductImagesRetainHelperOrderAndSingleOutputRoot(bool withOutput)
    {
        var token = TestContext.Current.CancellationToken;
        var (source, destination, output) = ProductFixture(withOutput);
        var charged = 0;
        var comparison = SceneGranny2MotionComparison.TryCreate(source, [1, 0], destination, output,
            1000, count => charged += count, token);
        Assert.NotNull(comparison);
        Assert.Equal(withOutput ? 58 : 55, charged);
        var skin = comparison.TryPrepareSkin(0, [1], [Matrix4x4.Identity], token);
        Assert.NotNull(skin);
        var point = new Vector3(1, 2, 3);
        var bound = skin.Refine([0, 0, 0, 0], [255, 0, 0, 0], [1, 0, 0, 0], point, 1, token);
        Assert.InRange(bound, 0, .01);

        var evaluator = ScenePoseEvaluator.CreateSourceSpace(source.Document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        var actual = SceneGranny2SkinMath.TransformPosition(point, [0, 0, 0, 0], [255, 0, 0, 0],
            pose.GetSkinMatrices(0).ToArray(), token);
        Assert.Equal(new Vector3(1090, -476, 246), actual);
        if (withOutput)
        {
            actual *= new Vector3(2, 3, 4);
        }

        var expected = withOutput ? new Vector3(2180, -1428, 984) : new Vector3(1090, -476, 246);
        Assert.InRange(Vector3.Distance(expected, actual), 0, bound);
    }

    /// <summary>Every executed product-image pass is charged before publication, including the optional root edge.</summary>
    /// <param name="withOutput">Whether each destination root executes an additional matrix product.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ProductImageWorkAndCancellationRemainAtomic(bool withOutput)
    {
        var token = TestContext.Current.CancellationToken;
        var (source, destination, output) = ProductFixture(withOutput);
        var required = withOutput ? 58 : 55;
        var charged = 0;
        Assert.NotNull(SceneGranny2MotionComparison.TryCreate(source, [1, 0], destination, output,
            required, count => charged += count, token));
        Assert.Equal(required, charged);
        SceneGranny2MotionComparison? published = null;
        charged = 0;
        var exhausted = Assert.Throws<NotSupportedException>(() => published = SceneGranny2MotionComparison.TryCreate(
            source, [1, 0], destination, output, required - 1, count => charged += count, token));
        Assert.True(SceneBoundResourceFailure.IsResourceFailure(exhausted));
        Assert.Null(published);
        Assert.Equal(required - 1, charged);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
        charged = 0;
        var canceled = Assert.Throws<OperationCanceledException>(() => published =
            SceneGranny2MotionComparison.TryCreate(
                source, [1, 0], destination, output, required,
                count =>
                {
                    charged += count;
                    cancellation.Cancel();
                }, cancellation.Token));
        Assert.Equal(cancellation.Token, canceled.CancellationToken);
        Assert.Null(published);
        Assert.Equal(withOutput ? 33 : 30, charged);
    }

    /// <summary>
    ///     Builds a native parent and scaled child, splitting the written child into ordered scale and translation
    ///     factors.
    /// </summary>
    /// <param name="withOutput">Whether to include a separate exact output scale.</param>
    /// <returns>The completed source, child-first compact destination and unchanged output context.</returns>
    private static (SceneSourcePoseEnclosure Source, SceneHierarchyDestinationNode[] Destination,
        SceneHierarchyOutputTransform? Output) ProductFixture(bool withOutput)
    {
        var token = TestContext.Current.CancellationToken;
        var parent = new SceneGranny2Frame(new SceneGrannySrt(new Vector3(1024, -512, 256),
                Quaternion.Identity, Matrix4x4.Identity), SceneGranny2TransformComponents.Translation,
            SceneGranny2Precision.Pc24);
        var child = Matrix4x4.CreateScale(2) * Matrix4x4.CreateTranslation(64, 32, -16);
        var document = new ModelDocument("fixture", "runtime product order", [new SceneDefinition("scene", [0])],
            [new SceneNode("parent", parent, [1]), new SceneNode("child", child)], [],
            skins: [new SceneSkin("skin", [1], [Matrix4x4.Identity], 0)]);
        var source = SceneSourcePoseBounds.Enclose(ScenePoseEvaluator.CreateSourceSpace(document, token),
            null, .25f, .375f, cancellationToken: token);
        var root = CreateFactor(new Vector3(1024, -512, 256));
        var translation = CreateFactor(new Vector3(64, 32, -16));
        var scale = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(2));
        var scaleMotion = SceneTrsLocalMotion.CreateConstant(scale, .25f, .375f, token);
        SceneHierarchyDestinationNode[] destination =
        [
            new(1, [scale, translation.Image], [scaleMotion, translation.Motion]),
            new(null, [root.Image], [root.Motion])
        ];
        var outputImage = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(2, 3, 4));
        return (source, destination,
            withOutput ? new SceneHierarchyOutputTransform(outputImage, outputImage, new double[16]) : null);
    }

    /// <summary>Builds a static native parent, ordinary child and identity-bound child palette with actual source dispatch.</summary>
    /// <param name="precision">Native parent precision.</param>
    /// <param name="rotated">Whether to amplify a nontrivial parent rotation.</param>
    /// <returns>The validated native source evaluator.</returns>
    private static ScenePoseEvaluator CreateSource(SceneGranny2Precision precision, bool rotated)
    {
        var transform = new SceneGrannySrt(new Vector3(1024, -512, 256),
            rotated ? new Quaternion(.11f, -.23f, .37f, .89f) : Quaternion.Identity, Matrix4x4.Identity);
        var components = SceneGranny2TransformComponents.Translation |
                         (rotated ? SceneGranny2TransformComponents.Rotation : SceneGranny2TransformComponents.None);
        var parent = new SceneGranny2Frame(transform, components, precision);
        var child = rotated
            ? Matrix4x4.CreateScale(128, 64, 32) * Matrix4x4.CreateTranslation(64, 32, -16)
            : Matrix4x4.CreateTranslation(64, 32, -16);
        var document = new ModelDocument("fixture", "early runtime images", [new SceneDefinition("scene", [0])],
            [new SceneNode("native parent", parent, [1]), new SceneNode("child", child)], [],
            skins: [new SceneSkin("child skin", [1], [Matrix4x4.Identity], 0)]);
        return ScenePoseEvaluator.CreateSourceSpace(document, TestContext.Current.CancellationToken);
    }

    /// <summary>Provides independently known constant-world images while preserving all completed native source evidence.</summary>
    /// <param name="source">The completed original rest owner.</param>
    /// <param name="parent">Complete parent image.</param>
    /// <param name="child">Complete child image, shared unchanged between both comparisons.</param>
    /// <returns>A distinct immutable test owner.</returns>
    private static SceneSourcePoseEnclosure WithWorlds(SceneSourcePoseEnclosure source,
        SceneAffineMatrixEnvelope parent, SceneAffineMatrixEnvelope child)
    {
        return new SceneSourcePoseEnclosure(source.Document, source.AnimationIndex, source.StartSeconds,
            source.StopSeconds,
            source.LocalMatrices.ToArray(), [parent, child], source.SkinMatrices.ToArray(),
            source.NativeFrames.ToArray(),
            Enumerable.Range(0, source.Document.Nodes.Count).Select(source.GetParentIndex).ToArray());
    }

    /// <summary>Creates a repeated-key written translation and obtains its complete native-profile factor image.</summary>
    /// <param name="translation">The same stored value at both original keys.</param>
    /// <returns>Independent admitted image and borrowed motion.</returns>
    private static (SceneAffineMatrixEnvelope Image, SceneTrsLocalMotion Motion) CreateFactor(Vector3 translation)
    {
        var token = TestContext.Current.CancellationToken;
        var node = new SceneNode("factor", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One));
        var track = new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1],
            [translation.X, translation.Y, translation.Z, translation.X, translation.Y, translation.Z]);
        var motion = SceneTrsLocalMotion.TryCreate(node, [track], .25f, .375f, token);
        Assert.NotNull(motion);
        var lanes = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity).Components.ToArray();
        for (var axis = 0; axis < 3; axis++)
        {
            Assert.True(SceneTrsVectorBounds.TryImage((0, 1), (.25f, .375f),
                (translation[axis], translation[axis]), false, out var image));
            lanes[12 + axis] = image;
        }

        return (new SceneAffineMatrixEnvelope(lanes), motion);
    }

    /// <summary>Widens a valid stored image without changing the exact affine border or its represented execution.</summary>
    /// <param name="image">An independently completed finite image.</param>
    /// <returns>A deliberately looser valid envelope.</returns>
    private static SceneAffineMatrixEnvelope Widen(SceneAffineMatrixEnvelope image)
    {
        return new SceneAffineMatrixEnvelope(image.Components
            .Select((lane, index) => (index & 3) == 3 ? lane : Bound.FromBounds(lane.Low - 1, lane.High + 1))
            .ToArray());
    }

    /// <summary>Requires unchanged ideal-reference and derivative endpoint bits through the inherited error contraction.</summary>
    /// <param name="before">The wider-runtime graph.</param>
    /// <param name="after">The independently contracted graph.</param>
    private static void AssertReferenceBits(Node before, Node after)
    {
        foreach (var (original, actual) in new[]
                     { (before.Value, after.Value), (before.First, after.First), (before.Second, after.Second) })
        {
            Assert.Equal(BitConverter.DoubleToInt64Bits(original.Low), BitConverter.DoubleToInt64Bits(actual.Low));
            Assert.Equal(BitConverter.DoubleToInt64Bits(original.High), BitConverter.DoubleToInt64Bits(actual.High));
        }
    }
}
