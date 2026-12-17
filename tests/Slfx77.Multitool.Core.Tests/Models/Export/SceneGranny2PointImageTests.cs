// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks complete native tuple-to-point images without losing source slots, output conversion or ownership.</summary>
public sealed class SceneGranny2PointImageTests
{
    private static readonly int[] JointSlots = [0, 1, 1, 1];
    private static readonly byte[] SourceWeights = [255, 0, 0, 0];
    private static readonly int[] CompleteCharges = [9, 192];
    private static readonly Vector3 Position = new(112.91193f, 6.1833706f, 124.94249f);

    /// <summary>Every completed native tuple remains enclosed after point evaluation and a nonidentity ideal output transform.</summary>
    /// <param name="activeSlot">Original slot holding the single full-byte influence.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void CompletePointImageContainsEveryTupleAndStrictlyNarrows(int activeSlot)
    {
        var token = TestContext.Current.CancellationToken;
        var pose = Create();
        var outputMatrix = Matrix4x4.CreateScale(.25f, 2, -.5f) with { M12 = .125f };
        var envelope = SceneAffineMatrixEnvelope.FromMatrix(outputMatrix);
        var output = new SceneHierarchyOutputTransform(envelope, envelope, new double[16]);
        var palette = Prepare(pose, output);
        var indices = new[] { 1, 1, 1, 1 };
        var bytes = new byte[4];
        var written = new float[4];
        indices[activeSlot] = 0;
        bytes[activeSlot] = 255;
        written[activeSlot] = 1;
        var original = SceneSkinPositionCertificate.EncloseGranny2DefinedRanges(palette, indices, bytes,
            written, Position, token).ReferencePosition.ToArray();
        Bound[] refined = [original[0], original[1], original[2], Bound.Exact(73)];
        var originalPalette = pose.SkinMatrices[0];
        var originalLanes = originalPalette.Select(matrix => matrix.Components.ToArray()).ToArray();
        var originalFrames = pose.NativeFrames.Select(frame => frame?.Lanes.ToArray()).ToArray();
        var calls = new List<int>();

        Assert.True(SceneSkinPositionCertificate.TryRefineGranny2SourcePoint(palette, indices, bytes, Position,
            refined, 201, calls.Add, token));

        Assert.Equal(CompleteCharges, calls);
        Assert.Equal(Bound.Exact(73), refined[3]);
        Assert.Contains(Enumerable.Range(0, 3), axis => refined[axis].Low > original[axis].Low ||
                                                        refined[axis].High < original[axis].High);
        for (var axis = 0; axis < 3; axis++)
        {
            Assert.True(refined[axis].Low >= original[axis].Low);
            Assert.True(refined[axis].High <= original[axis].High);
        }

        var count = 0;
        foreach (var actualPalette in ActualPalettes(pose))
        {
            var actual = SceneGranny2SkinMath.TransformPosition(Position, indices, bytes,
                [actualPalette, Matrix4x4.Identity], token);
            // The output conversion is ideal arithmetic after the stored native point, without another Float32 store.
            double[] expected = [.25 * actual.X, .125 * actual.X + 2d * actual.Y, -.5 * actual.Z];
            for (var axis = 0; axis < 3; axis++)
            {
                Assert.InRange(expected[axis], refined[axis].Low, refined[axis].High);
            }

            count++;
        }

        Assert.Equal(16, count);
        Assert.Same(originalPalette, pose.SkinMatrices[0]);
        for (var joint = 0; joint < originalLanes.Length; joint++)
        {
            Assert.Equal(originalLanes[joint], pose.SkinMatrices[0][joint].Components);
        }

        for (var node = 0; node < originalFrames.Length; node++)
        {
            Assert.Equal(originalFrames[node], pose.NativeFrames[node]?.Lanes);
        }
    }

    /// <summary>
    ///     Missing ownership, unsupported weights, tuple caps and insufficient optional work cannot replace prior
    ///     evidence.
    /// </summary>
    /// <param name="reason">The independently refused optional-image prerequisite.</param>
    [Theory]
    [InlineData("owner")]
    [InlineData("weights")]
    [InlineData("cap")]
    [InlineData("zero-budget")]
    [InlineData("small-budget")]
    public void UnavailableImageRetainsEveryOutputLane(string reason)
    {
        var token = TestContext.Current.CancellationToken;
        var pose = Create(reason == "cap" ? 33 : 2);
        var palette = Prepare(pose, retainOwner: reason != "owner");
        var bytes = reason == "weights" ? [128, 127, 0, 0] : SourceWeights;
        var maximumWork = reason switch { "zero-budget" => 0, "small-budget" => 200, _ => 100_000 };
        var original = BroadReference();
        var before = original.ToArray();
        var calls = new List<int>();

        Assert.False(SceneSkinPositionCertificate.TryRefineGranny2SourcePoint(palette, JointSlots, bytes,
            Position, original, maximumWork, calls.Add, token));

        Assert.Equal(before, original);
        Assert.Equal(9, Assert.Single(calls));
    }

    /// <summary>Invalid zero-byte identities are errors even when optional ownership or work is unavailable.</summary>
    /// <param name="retainOwner">Whether the typed original source enclosure accompanies the palette.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InvalidZeroByteSlotCannotBecomeOptionalFallback(bool retainOwner)
    {
        var palette = Prepare(Create(), retainOwner: retainOwner);
        var original = BroadReference();
        var before = original.ToArray();
        Assert.Throws<ArgumentException>(() => SceneSkinPositionCertificate.TryRefineGranny2SourcePoint(palette,
            new[] { 0, 2, 1, 1 }, SourceWeights, Position, original, 0,
            cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(before, original);
    }

    /// <summary>Every original skin slot must remain finite, including an overflowing zero-byte slot.</summary>
    /// <param name="zeroWeight">Whether the unsafe matrix belongs to an unused rather than active slot.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NativeSourceOverflowPropagatesBeforeOptionalFallback(bool zeroWeight)
    {
        // Keep palette preparation finite; overflow must occur in the actual point multiplication.
        var palette = Prepare(Create(unusedScale: float.MaxValue / 4));
        var original = BroadReference();
        var before = original.ToArray();
        int[] indices = zeroWeight ? [0, 1, 0, 0] : [1, 0, 0, 0];
        Assert.Throws<ArithmeticException>(() => SceneSkinPositionCertificate.TryRefineGranny2SourcePoint(palette,
            indices, SourceWeights, new Vector3(8, 0, 0), original, 0,
            cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(before, original);
    }

    /// <summary>Cancellation and work-accounting exceptions are never swallowed as unsupported optional evidence.</summary>
    [Fact]
    public void CancellationAndWorkFailuresPreserveOutputAndPropagate()
    {
        var palette = Prepare(Create());
        var original = BroadReference();
        var before = original.ToArray();
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Equal(canceled.Token, Assert.Throws<OperationCanceledException>(() =>
            SceneSkinPositionCertificate.TryRefineGranny2SourcePoint(palette, JointSlots, SourceWeights, Position,
                original, 1024, _ => throw new InvalidOperationException("Canceled work cannot be admitted."),
                canceled.Token)).CancellationToken);

        var failure = new NotSupportedException("The caller rejected its persistent work budget.");
        var calls = new List<int>();
        Assert.Same(failure, Assert.Throws<NotSupportedException>(() =>
            SceneSkinPositionCertificate.TryRefineGranny2SourcePoint(palette, JointSlots, SourceWeights, Position,
                original, 1024, work =>
                {
                    calls.Add(work);
                    if (work != 9)
                    {
                        throw failure;
                    }
                },
                TestContext.Current.CancellationToken)));
        Assert.Equal(CompleteCharges, calls);

        using var during = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        Assert.Equal(during.Token, Assert.Throws<OperationCanceledException>(() =>
            SceneSkinPositionCertificate.TryRefineGranny2SourcePoint(palette, JointSlots, SourceWeights, Position,
                original, 1024, work =>
                {
                    if (work != 9)
                    {
                        during.Cancel();
                    }
                }, during.Token)).CancellationToken);
        Assert.Equal(before, original);
    }

    /// <summary>Creates two native nodes under an exact translated boundary and retains a distinct unused palette entry.</summary>
    /// <param name="quaternionValues">Consecutive stored rotation-x values per native node.</param>
    /// <param name="unusedScale">Scale of the unused ordinary joint, including finite overflow fixtures.</param>
    /// <returns>Already completed native frame, world and nonidentity-bind palette evidence.</returns>
    private static SceneSourcePoseEnclosure Create(int quaternionValues = 2, float unusedScale = 1)
    {
        var token = TestContext.Current.CancellationToken;
        const SceneGranny2Precision precision = SceneGranny2Precision.Pc53;
        const SceneGranny2TransformComponents flags = (SceneGranny2TransformComponents)7;
        var seed = Matrix4x4.CreateTranslation(2, 3, 4);
        var rotation =
            SceneGranny2PoseMath.NormalizeAccumulatedRotation(new Quaternion(.2f, .3f, .1f, .9f), precision, token);
        var parent = new SceneGranny2Frame(new SceneGrannySrt(new Vector3(1, -2, 3), rotation, Matrix4x4.Identity),
            flags, precision);
        var leaf = new SceneGranny2Frame(new SceneGrannySrt(new Vector3(-2, 1, .5f), rotation, Matrix4x4.Identity),
            flags, precision);
        var unused = Matrix4x4.CreateScale(unusedScale, 1, 1);
        SceneGranny2FrameBounds?[] frames =
            [null, Range(parent, quaternionValues), Range(leaf, quaternionValues), null];
        var bind = Matrix4x4.CreateScale(.5f, 2, 1) * Matrix4x4.CreateTranslation(-1, 2, -3);
        var document = new ModelDocument("synthetic", "native point image", [new SceneDefinition("scene", [0, 3])],
            [
                new SceneNode("boundary", seed, [1]), new SceneNode("parent", parent, [2]),
                new SceneNode("joint", leaf), new SceneNode("unused", unused)
            ], [],
            skins: [new SceneSkin("skin", [2, 3], [bind, Matrix4x4.Identity])]);
        SceneAffineMatrixEnvelope[] locals =
        [
            SceneAffineMatrixEnvelope.FromMatrix(seed),
            SceneGranny2TransformBounds.BuildLocalComposite(frames[1]!, token),
            SceneGranny2TransformBounds.BuildLocalComposite(frames[2]!, token),
            SceneAffineMatrixEnvelope.FromMatrix(unused)
        ];
        var worlds = new SceneAffineMatrixEnvelope[4];
        worlds[0] = locals[0];
        worlds[1] = SceneGranny2TransformBounds.ComposeWorld(frames[1]!, worlds[0], token);
        worlds[2] = SceneGranny2TransformBounds.ComposeWorld(frames[2]!, worlds[1], token);
        worlds[3] = locals[3];
        var skin = SceneGranny2TransformBounds.ComposeSkinMatrix(bind, worlds[2], flags, precision, token);
        return new SceneSourcePoseEnclosure(document, null, 0, 1, locals, worlds, [[skin, worlds[3]]], frames,
            new[] { -1, 0, 1, -1 });
    }

    /// <summary>Prepares actual source ownership against independent identity destination worlds in the same output context.</summary>
    /// <param name="pose">Original completed native enclosure.</param>
    /// <param name="output">Optional ideal output conversion.</param>
    /// <param name="retainOwner">Selects typed ownership or the existing matrix-only compatibility overload.</param>
    /// <returns>A palette with unchanged source ranges and destination inverse binds.</returns>
    private static SceneSkinPositionPalette Prepare(SceneSourcePoseEnclosure pose,
        SceneHierarchyOutputTransform? output = null, bool retainOwner = true)
    {
        var token = TestContext.Current.CancellationToken;
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        SceneAffineMatrixEnvelope[] worlds = [pose.WorldMatrices[2], pose.WorldMatrices[3]];
        SceneHierarchyDestinationNode[] destination = [new(null, [identity]), new(null, [identity])];
        var hierarchy = SceneHierarchyArithmeticCertificate.EncloseSourceWorlds(worlds, destination, output, token);
        return retainOwner
            ? SceneSkinPositionCertificate.PrepareSourcePalettes(hierarchy, pose.Document.Skins[0].InverseBindMatrices,
                pose, 0, output, token)
            : SceneSkinPositionCertificate.PrepareSourcePalettes(hierarchy, pose.Document.Skins[0].InverseBindMatrices,
                pose.SkinMatrices[0], output, token);
    }

    /// <summary>Provides broad existing point evidence and an extra sentinel lane for atomic-write assertions.</summary>
    /// <returns>Three enclosing axes followed by a lane outside the point output.</returns>
    private static Bound[] BroadReference()
    {
        return [Bound.FromBounds(-1e6, 1e6), Bound.FromBounds(-1e6, 1e6), Bound.FromBounds(-1e6, 1e6), Bound.Exact(73)];
    }

    /// <summary>Retains the whole two-value translation domain and requested stored rotation lattice.</summary>
    /// <param name="frame">Final native frame.</param>
    /// <param name="quaternionValues">Stored rotation-x count.</param>
    /// <returns>Final frame bounds before any matrix composition.</returns>
    private static SceneGranny2FrameBounds Range(SceneGranny2Frame frame, int quaternionValues)
    {
        var lanes = SceneGranny2FrameBounds.FromFrame(frame, TestContext.Current.CancellationToken).Lanes.ToArray();
        lanes[0] = Bound.FromBounds(frame.Transform.Translation.X, MathF.BitIncrement(frame.Transform.Translation.X));
        var bits = BitConverter.SingleToInt32Bits(frame.Transform.Rotation.X);
        lanes[3] = Bound.FromBounds(frame.Transform.Rotation.X,
            BitConverter.Int32BitsToSingle(bits + quaternionValues - 1));
        return new SceneGranny2FrameBounds(lanes, frame.Components, frame.Precision);
    }

    /// <summary>Executes all sixteen admitted source tuples without combining matrix components from different executions.</summary>
    /// <param name="pose">Two-node native fixture.</param>
    /// <returns>Actual stored skin palettes.</returns>
    private static IEnumerable<Matrix4x4> ActualPalettes(SceneSourcePoseEnclosure pose)
    {
        var token = TestContext.Current.CancellationToken;
        for (var tuple = 0; tuple < 16; tuple++)
        {
            var parent = Frame(pose.NativeFrames[1]!, (tuple & 1) != 0, (tuple & 2) != 0);
            var leaf = Frame(pose.NativeFrames[2]!, (tuple & 4) != 0, (tuple & 8) != 0);
            var world = leaf.ComposeWorld(parent.ComposeWorld(pose.Document.Nodes[0].LocalTransform, token), token);
            yield return leaf.ComposeSkinMatrix(pose.Document.Skins[0].InverseBindMatrices[0], world, token);
        }
    }

    /// <summary>Selects one final stored frame tuple with the original native flags and precision.</summary>
    /// <param name="range">Final frame ranges.</param>
    /// <param name="highTranslation">Selects the second translation.</param>
    /// <param name="highRotation">Selects the second rotation.</param>
    /// <returns>Independently executed frame input.</returns>
    private static SceneGranny2Frame Frame(SceneGranny2FrameBounds range, bool highTranslation, bool highRotation)
    {
        var values = range.Lanes.Select(lane => (float)lane.Low).ToArray();
        if (highTranslation)
        {
            values[0] = (float)range.Lanes[0].High;
        }

        if (highRotation)
        {
            values[3] = (float)range.Lanes[3].High;
        }

        return new SceneGranny2Frame(new SceneGrannySrt(new Vector3(values[0], values[1], values[2]),
                new Quaternion(values[3], values[4], values[5], values[6]), Matrix4x4.Identity), range.Components,
            range.Precision);
    }
}
