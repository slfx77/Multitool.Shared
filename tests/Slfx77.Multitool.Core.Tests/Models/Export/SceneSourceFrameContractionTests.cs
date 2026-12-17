// SPDX-License-Identifier: 0BSD

using System.Collections;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Tests.Models.Export;

/// <summary>Checks early error contraction against complete native SRT images without imposing matrix lane rules.</summary>
public sealed class SceneSourceFrameContractionTests
{
    /// <summary>All raw SRT positions, including apparent matrix borders, retain their references and contract independently.</summary>
    /// <param name="identity">Whether the runtime image consists of exact zero and identity component cells.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CompleteSrtImageContractsEveryLaneWithoutChangingReferenceBits(bool identity)
    {
        double[] values = identity
            ? [0, 0, 0, 0, 0, 0, 1, 1, 0, 0, 0, 1, 0, 0, 0, 1]
            : [1024, -512, .125, .11, -.23, .37, .89, 2, -.25, .5, .125, 3, -.75, -.5, .25, 4];
        var runtime = values.Select(Bound.Exact).ToArray();
        var phase = values.Select((value, lane) => new Node(
            identity ? Bound.Exact(value) : Bound.FromBounds(value - .25, value + .125),
            Bound.FromBounds(-0d, lane + 1), Bound.Exact(-lane), 2)).ToArray();
        if (identity)
        {
            phase[0] = Node.Constant(-0d);
        }

        var original = phase.ToArray();
        var retainedImage = runtime.ToArray();

        SceneMotionRuntimeImages.ContractErrors(phase, runtime, TestContext.Current.CancellationToken);

        for (var lane = 0; lane < phase.Length; lane++)
        {
            AssertReferenceBits(original[lane], phase[lane]);
            Assert.InRange(phase[lane].Error, 0, original[lane].Error);
            Assert.InRange(values[lane], phase[lane].LowInclusive, phase[lane].HighInclusive);
            Assert.InRange(phase[lane].LowInclusive, original[lane].LowInclusive, original[lane].HighInclusive);
            Assert.InRange(phase[lane].HighInclusive, original[lane].LowInclusive, original[lane].HighInclusive);
            Assert.InRange(phase[lane].Error, identity ? 0 : .25, identity ? 1e-12 : .250000000001);
            AssertIntervalBits(retainedImage[lane], runtime[lane]);
        }

        if (identity)
        {
            Assert.Equal(0L, BitConverter.DoubleToInt64Bits(phase[0].Error));
        }
    }

    /// <summary>
    ///     A late invalid runtime range or nonfinite original certificate prevents all earlier contractions from
    ///     escaping.
    /// </summary>
    /// <param name="failure">The invalid optional lane or original certificate to inject at the final SRT component.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void UnavailableFinalLaneLeavesTheWholeFrameUnchanged(int failure)
    {
        var phase = Enumerable.Range(0, 16).Select(lane => new Node(
            Bound.Exact(lane), Bound.Exact(1), Bound.Exact(-0d), 2)).ToArray();
        var runtime = Enumerable.Range(0, 16).Select(lane => Bound.Exact(lane)).ToArray();
        switch (failure)
        {
            case 0: runtime[15] = Bound.Exact(double.NaN); break;
            case 1: runtime[15] = Bound.Around(0, double.PositiveInfinity); break;
            case 2: runtime[15] = Bound.Around(0, -1); break;
            case 3: runtime[15] = Bound.Exact(100); break;
            case 4:
                phase[15] = new Node(Bound.Exact(15), Bound.Exact(1), Bound.Exact(0), double.PositiveInfinity); break;
            case 5:
                phase[15] = new Node(Bound.Exact(15), Bound.Exact(double.PositiveInfinity), Bound.Exact(0), 2); break;
        }

        var original = phase.ToArray();

        SceneMotionRuntimeImages.ContractErrors(phase, runtime, TestContext.Current.CancellationToken);

        AssertNodesUnchanged(original, phase);
    }

    /// <summary>Cancellation during the final image read propagates before any prepared lane is published.</summary>
    [Fact]
    public void CancellationDuringLastLaneRetainsTheOriginalFrame()
    {
        var phase = Enumerable.Range(0, 16).Select(lane => new Node(
            Bound.Exact(lane), Bound.Exact(0), Bound.Exact(0), 2)).ToArray();
        var original = phase.ToArray();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var runtime = new CancelingImage(cancellation);

        var failure = Assert.Throws<OperationCanceledException>(() =>
            SceneMotionRuntimeImages.ContractErrors(phase, runtime, cancellation.Token));

        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.Equal(16, runtime.Reads);
        AssertNodesUnchanged(original, phase);
    }

    /// <summary>Both the owned phase and independent runtime image must describe one complete sixteen-scalar frame.</summary>
    /// <param name="phaseCount">The supplied smooth-reference lane count.</param>
    /// <param name="runtimeCount">The supplied independent runtime-image lane count.</param>
    [Theory]
    [InlineData(15, 16)]
    [InlineData(17, 16)]
    [InlineData(16, 15)]
    [InlineData(16, 17)]
    public void InvalidFrameCardinalityIsRejected(int phaseCount, int runtimeCount)
    {
        var phase = Enumerable.Repeat(Node.Constant(0), phaseCount).ToArray();
        var original = phase.ToArray();
        var runtime = Enumerable.Repeat(Bound.Exact(0), runtimeCount).ToArray();

        Assert.Throws<ArgumentException>(() => SceneMotionRuntimeImages.ContractErrors(phase, runtime,
            TestContext.Current.CancellationToken));

        AssertNodesUnchanged(original, phase);
    }

    /// <summary>Finalized frame images improve native worlds and ordinary descendants while retaining every source sample.</summary>
    /// <param name="precision">The unchanged native sampling and world-composition precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void FinalizedFrameContractionReachesEveryWorldPhase(SceneGranny2Precision precision)
    {
        var token = TestContext.Current.CancellationToken;
        var bind = new SceneGrannySrt(Vector3.Zero, Quaternion.Identity, Matrix4x4.Identity);
        var curve = new SceneGranny2SrtCurve(bind,
            new SceneGrannyCurve(0, 3, [0], [1024, -512, 256]),
            new SceneGrannyCurve(0, 4, [0], [.11f, -.23f, .37f, .89f]),
            [
                new SceneGrannyCurve(0, 3, [0], [2, -.25f, .5f]),
                new SceneGrannyCurve(0, 3, [0], [.125f, 3, -.75f]),
                new SceneGrannyCurve(0, 3, [0], [-.5f, .25f, 4])
            ],
            precision, precision, token);
        var document = new ModelDocument("fixture", "finalized source frame contraction",
            [new SceneDefinition("scene", [0])],
            [
                new SceneNode("native parent", new SceneGranny2Frame(bind, curve.Components, precision), [1]),
                new SceneNode("ordinary child",
                    Matrix4x4.CreateScale(128, 64, 32) * Matrix4x4.CreateTranslation(64, 32, -16))
            ],
            [],
            animations:
            [
                new SceneAnimation("constant native channels", [], matrixTracks: [new SceneMatrixTrack(0, curve)])
            ]);
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(document, token);
        var admitted = SceneSourcePoseBounds.Enclose(evaluator, 0, .25f, .375f, cancellationToken: token);
        var native = admitted.NativeFrames[0];
        Assert.NotNull(native);
        // Every channel has one constant control; finalization therefore has the same stored result at every time.
        var exact = SceneGranny2FrameBounds.FromFrame(curve.SampleFrame(.25f, token), token);
        var tightFrame =
            new SceneGranny2FrameBounds(exact.Lanes, native.Components, native.Precision, native.RotationSigns, []);
        var wideFrame = new SceneGranny2FrameBounds(exact.Lanes.Select(lane =>
                Bound.FromBounds(lane.Low - 1, lane.High + 1)).ToArray(), native.Components, native.Precision,
            native.RotationSigns, []);
        // Identical wide world evidence leaves early frame contraction responsible for any later improvement.
        var worlds = admitted.WorldMatrices.Select(image => new SceneAffineMatrixEnvelope(image.Components
            .Select((lane, index) =>
                (index & 3) == 3 ? lane : Bound.FromBounds(lane.Low - 256, lane.High + 256)).ToArray())).ToArray();
        var loose = SceneSourcePoseTaylor.TryCreate(WithFrame(admitted, wideFrame, worlds), 100, null, token);
        var tight = SceneSourcePoseTaylor.TryCreate(WithFrame(admitted, tightFrame, worlds), 100, null, token);
        Assert.NotNull(loose);
        Assert.NotNull(tight);
        var pose = evaluator.CreateWorkspace(0, token);

        for (var phase = SceneSourcePoseTaylor.Full; phase <= SceneSourcePoseTaylor.End; phase++)
        for (var node = 0; node < document.Nodes.Count; node++)
        {
            var before = loose.World(node, phase).ToArray();
            var after = tight.World(node, phase).ToArray();
            // Optional contraction cannot widen a bound; another refinement can already be equally tight.
            // PC24 remains a discriminating integration fixture for strict improvement.
            if (precision == SceneGranny2Precision.Pc24)
            {
                Assert.True(after.Sum(lane => lane.Error) < before.Sum(lane => lane.Error));
            }

            for (var lane = 0; lane < after.Length; lane++)
            {
                AssertReferenceBits(before[lane], after[lane]);
                Assert.InRange(after[lane].Error, 0, before[lane].Error);
            }
        }

        foreach (var seconds in new[] { .25f, .3125f, .375f })
        {
            evaluator.EvaluateClip(pose, 0, seconds, token);
            for (var phase = SceneSourcePoseTaylor.Full; phase <= SceneSourcePoseTaylor.End; phase++)
            for (var node = 0; node < document.Nodes.Count; node++)
            for (var lane = 0; lane < 16; lane++)
            {
                var certificate = tight.World(node, phase)[lane];
                Assert.InRange(pose.WorldMatrices.Span[node][lane / 4, lane % 4],
                    certificate.LowInclusive, certificate.HighInclusive);
            }
        }

        Assert.Same(tightFrame, tight.Source.NativeFrames[0]);
        Assert.Same(wideFrame, loose.Source.NativeFrames[0]);
        Assert.Same(native, admitted.NativeFrames[0]);
    }

    /// <summary>Changes only the parent frame image while retaining the completed source identities and common world evidence.</summary>
    /// <param name="source">The independently admitted source pose.</param>
    /// <param name="frame">Its complete constant native image.</param>
    /// <param name="worlds">The same conservative world images for both comparisons.</param>
    /// <returns>A distinct immutable test owner.</returns>
    private static SceneSourcePoseEnclosure WithFrame(SceneSourcePoseEnclosure source, SceneGranny2FrameBounds frame,
        SceneAffineMatrixEnvelope[] worlds)
    {
        return new SceneSourcePoseEnclosure(source.Document, source.AnimationIndex, source.StartSeconds,
            source.StopSeconds,
            source.LocalMatrices.ToArray(), worlds.ToArray(), source.SkinMatrices.ToArray(), [frame, null],
            Enumerable.Range(0, source.Document.Nodes.Count).Select(source.GetParentIndex).ToArray());
    }

    /// <summary>Requires atomic fallback, including every runtime error bit.</summary>
    /// <param name="expected">The original complete frame.</param>
    /// <param name="actual">The frame after an unavailable refinement.</param>
    private static void AssertNodesUnchanged(Node[] expected, Node[] actual)
    {
        Assert.Equal(expected.Length, actual.Length);
        for (var lane = 0; lane < expected.Length; lane++)
        {
            AssertReferenceBits(expected[lane], actual[lane]);
            Assert.Equal(BitConverter.DoubleToInt64Bits(expected[lane].Error),
                BitConverter.DoubleToInt64Bits(actual[lane].Error));
        }
    }

    /// <summary>Requires the original smooth value and both derivative intervals, including signed zero endpoints.</summary>
    /// <param name="expected">The original scalar graph.</param>
    /// <param name="actual">The independently contracted scalar graph.</param>
    private static void AssertReferenceBits(Node expected, Node actual)
    {
        AssertIntervalBits(expected.Value, actual.Value);
        AssertIntervalBits(expected.First, actual.First);
        AssertIntervalBits(expected.Second, actual.Second);
    }

    /// <summary>Compares exact interval endpoint representations without numeric tolerance.</summary>
    /// <param name="expected">The original interval.</param>
    /// <param name="actual">The retained interval.</param>
    private static void AssertIntervalBits(Bound expected, Bound actual)
    {
        Assert.Equal(BitConverter.DoubleToInt64Bits(expected.Low), BitConverter.DoubleToInt64Bits(actual.Low));
        Assert.Equal(BitConverter.DoubleToInt64Bits(expected.High), BitConverter.DoubleToInt64Bits(actual.High));
    }

    /// <summary>Injects cancellation at the last runtime lane to exercise the publication boundary deterministically.</summary>
    private sealed class CancelingImage : IReadOnlyList<Bound>
    {
        private readonly CancellationTokenSource _cancellation;

        /// <summary>Retains the caller-owned cancellation source for one bounded image traversal.</summary>
        /// <param name="cancellation">The token source canceled on the final lane.</param>
        internal CancelingImage(CancellationTokenSource cancellation)
        {
            _cancellation = cancellation;
        }

        /// <summary>The number of lane reads observed before the cancellation propagated.</summary>
        internal int Reads { get; private set; }

        /// <summary>The complete native scalar frame width.</summary>
        public int Count => 16;

        /// <summary>Returns one exact native scalar and cancels at the end of the complete image.</summary>
        /// <param name="index">The zero-based scalar index.</param>
        /// <returns>The independent exact stored scalar.</returns>
        public Bound this[int index]
        {
            get
            {
                Reads++;
                if (index == Count - 1)
                {
                    _cancellation.Cancel();
                }

                return Bound.Exact(index);
            }
        }

        /// <summary>Enumerates the same sixteen exact scalar values without injecting traversal cancellation.</summary>
        /// <returns>The finite scalar enumerator.</returns>
        public IEnumerator<Bound> GetEnumerator()
        {
            return Enumerable.Range(0, Count).Select(lane => Bound.Exact(lane)).GetEnumerator();
        }

        /// <summary>Enumerates the independent scalar image through the nongeneric collection contract.</summary>
        /// <returns>The finite scalar enumerator.</returns>
        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }
}
