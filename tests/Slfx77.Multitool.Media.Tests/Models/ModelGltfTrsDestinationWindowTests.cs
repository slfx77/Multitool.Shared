// SPDX-License-Identifier: 0BSD

using System.Collections;
using System.Numerics;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Exercises closed output-time evidence over the original encoded factors and retained source chords.</summary>
public sealed class ModelGltfTrsDestinationWindowTests
{
    /// <summary>Restricting a chord excludes unrelated poses without replacing keys, source controls or complete leaf errors.</summary>
    [Fact]
    public void InteriorWindowRestrictsSourceAndRetainsEncodedFactors()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Translation([0, 1, 2], [0, 0, 0, 8, 0, 0, -6, 0, 0], token);
        var factors = ModelGltfAnimatedAffineConversion.Lower(
            SceneGranny1SrtComponentConversion.LowerWindow(source, 0, 2, token), token);
        var originalTimes = factors.Times.ToArray();
        var originalValues = factors.Input.Values.ToArray();
        var whole = ModelGltfTrsDestinationCertificate.Analyze(factors, token);
        var proof = ModelGltfTrsDestinationCertificate.AnalyzeWindow(factors, .25f, .75f, token);
        var sourceX = proof.SourceRuntimeLocalEnvelope.Components[12];
        Assert.Same(factors, proof.Factors);
        Assert.Same(source, proof.Factors.Source.Source);
        Assert.InRange(sourceX.Low, 1.99, 2);
        Assert.InRange(sourceX.High, 6, 6.01);
        Assert.True(whole.SourceRuntimeLocalEnvelope.Components[12].Low < -5);
        Assert.True(proof.CompleteAbsoluteLocalError >= factors.Input.MaximumAbsoluteComponentError);
        var model = Encode(factors, token);
        for (var index = 0; index <= 16; index++)
        {
            var seconds = .25f + .5f * index / 16;
            AssertActual(proof, model, seconds, source.Sample(seconds, token));
        }

        var point = ModelGltfTrsDestinationCertificate.AnalyzeWindow(factors, 1, 1, token);
        AssertActual(point, model, 1, source.Sample(1, token));
        Assert.True(point.SourceRuntimeLocalEnvelope.Components[12].Low > 7.99);
        Assert.Equal(originalTimes, factors.Times);
        Assert.Equal(originalValues, factors.Input.Values);
    }

    /// <summary>A narrow reached output range uses retimed chords, while raw source seconds and clock evidence stay attached.</summary>
    [Fact]
    public void OutputClockWindowKeepsSourceDomainAndClockErrors()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Translation([2, 3], [1, 0, 0, 3, 2, 0], token);
        var clock = new SceneAnimationClock(1, 2, 2, 3, SceneAnimationCycle.Clamp);
        var track = new SceneMatrixTrack(0, source);
        var clip = new SceneAnimation("clock", [], matrixTracks: [track], clock: clock);
        var input = ModelGltfGrannySrtInput.Prepare(clip, track, token);
        var factors = ModelGltfAnimatedAffineConversion.Lower(input, token);
        var proof = ModelGltfTrsDestinationCertificate.AnalyzeWindow(factors, .25f, .75f, token);
        Assert.Same(input, proof.Factors.Input);
        Assert.Equal(2f, proof.Factors.Source.Times[0]);
        Assert.Equal(0f, proof.Factors.Times[0]);
        Assert.True(proof.CompleteAbsoluteLocalError >= input.MaximumAbsoluteClockError);
        Assert.InRange(proof.SourceRuntimeLocalEnvelope.Components[12].Low, 1.49, 1.5);
        Assert.InRange(proof.SourceRuntimeLocalEnvelope.Components[12].High, 2.5, 2.51);
        var model = Encode(factors, token);
        foreach (var seconds in new[] { .25f, .5f, .75f })
        {
            AssertActual(proof, model, seconds, source.Sample(clock.Map(seconds), token));
        }
    }

    /// <summary>Both retained STEP and explicitly bridged LINEAR inputs retain transition errors and their closed endpoints.</summary>
    /// <param name="linearBridge">
    ///     Whether the production output preparation replaces the source selector hold with a disclosed
    ///     chord.
    /// </param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SelectorWindowRetainsBridgeEvidenceAndClosedEndpoints(bool linearBridge)
    {
        var token = TestContext.Current.CancellationToken;
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(0, 3, [0, 1, 1, 2], [0, 0, 0, 2, 0, 0, 4, 0, 0, 6, 0, 0],
                knotSelection: SceneGrannyKnotSelection.FirstAtOrAfter), null, cancellationToken: token);
        var track = new SceneMatrixTrack(0, source);
        var clip = new SceneAnimation("selector", [], matrixTracks: [track], durationSeconds: 2);
        var input = linearBridge
            ? ModelGltfGrannySrtInput.Prepare(clip, track, token)
            : ModelGltfAnimatedAffineInput.Unchanged(
                SceneGranny1SrtComponentConversion.LowerWindow(source, 0, 2, token));
        var factors = ModelGltfAnimatedAffineConversion.Lower(input, token);
        var bridge = factors.Segments.First(static segment =>
            segment.MaximumBoundaryShiftSeconds > 0 && segment.StartSeconds >= .5f);
        var proof = ModelGltfTrsDestinationCertificate.AnalyzeWindow(factors, bridge.StartSeconds, bridge.StopSeconds,
            token);
        Assert.Same(input, proof.Factors.Input);
        Assert.True(proof.MaximumAbsoluteBridgeLocalError >= bridge.MaximumAbsoluteBridgedComponentError);
        Assert.True(proof.Factors.Source.MaximumBoundaryShiftSeconds > 0);
        foreach (var seconds in new[] { bridge.StartSeconds, bridge.StopSeconds })
        {
            AssertSource(proof, source.Sample(seconds, token));
            var point = ModelGltfTrsDestinationCertificate.AnalyzeWindow(factors, seconds, seconds, token);
            AssertSource(point, source.Sample(seconds, token));
            Assert.True(point.MaximumAbsoluteBridgeLocalError >= bridge.MaximumAbsoluteBridgedComponentError);
        }
    }

    /// <summary>Windowing separates nonsingular held rotations whose whole-track component hull includes singular matrices.</summary>
    [Fact]
    public void RotationWindowAvoidsUnrelatedSingularHull()
    {
        var token = TestContext.Current.CancellationToken;
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity, null,
            new SceneGrannyCurve(0, 4, [0, 1, 2], [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 1, 0],
                knotSelection: SceneGrannyKnotSelection.FirstAtOrAfter), cancellationToken: token);
        var track = new SceneMatrixTrack(0, source);
        var input = ModelGltfGrannySrtInput.Prepare(
            new SceneAnimation("turn", [], matrixTracks: [track], durationSeconds: 2), track, token);
        var factors = ModelGltfAnimatedAffineConversion.Lower(input, token);
        var whole = ModelGltfTrsDestinationCertificate.Analyze(factors, token);
        var proof = ModelGltfTrsDestinationCertificate.AnalyzeWindow(factors, .25f, .75f, token);
        var broadDeterminant = Determinant(whole.SourceRuntimeLocalEnvelope);
        Assert.True(broadDeterminant.Low <= 0 && broadDeterminant.High >= 0);
        Assert.True(Determinant(proof.SourceRuntimeLocalEnvelope).Low > .99);
        Assert.True(Determinant(proof.ChildRuntimeEnvelope).Low > .99);
        Assert.True(Determinant(proof.ParentRuntimeEnvelope).Low > .99);
        AssertSource(proof, source.Sample(.5f, token));
    }

    /// <summary>Point-only constant tracks remain valid and rejected windows never mutate their source.</summary>
    [Fact]
    public void PointDomainsCancellationAndInvalidRangesRemainExplicit()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Translation([0], [2, 3, 4], token);
        var factors = ModelGltfAnimatedAffineConversion.Lower(
            SceneGranny1SrtComponentConversion.LowerWindow(source, .5f, .5f, token), token);
        var proof = ModelGltfTrsDestinationCertificate.AnalyzeWindow(factors, .5f, .5f, token);
        Assert.Single(proof.Factors.Times);
        AssertActual(proof, Encode(factors, token), .5f, source.Sample(.5f, token));
        foreach (var (first, last) in new[]
                     { (.4f, .5f), (.5f, .6f), (.6f, .4f), (float.NaN, .5f), (.5f, float.PositiveInfinity) })
        {
            Assert.Throws<NotSupportedException>(() =>
                ModelGltfTrsDestinationCertificate.AnalyzeWindow(factors, first, last, token));
        }

        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            ModelGltfTrsDestinationCertificate.AnalyzeWindow(factors, .5f, .5f, canceled.Token));
        Assert.Single(factors.Times);
        var oversized = new ModelGltfAnimatedAffineResult(factors.Input,
            new float[ModelGltfAnimatedAffineConversion.MaximumKeys + 1], [], [], factors.FirstPoint, []);
        Assert.Throws<NotSupportedException>(() =>
            ModelGltfTrsDestinationCertificate.AnalyzeWindow(oversized, 0, 0, token));
    }

    /// <summary>
    ///     A late point reads logarithmic key metadata and only adjacent source chords, with no enumeration or key
    ///     copies.
    /// </summary>
    [Fact]
    public void LateWindowDoesNotScanOrCopyAllInputKeys()
    {
        var token = TestContext.Current.CancellationToken;
        var times = Enumerable.Range(0, 513).Select(static index => index / 512f).ToArray();
        var source = Translation(times, times.SelectMany(static time => new[] { time, 0f, 0f }).ToArray(), token);
        var factors = ModelGltfAnimatedAffineConversion.Lower(
            SceneGranny1SrtComponentConversion.LowerWindow(source, 0, 1, token), token);
        Assert.True(factors.Input.Times.Count >= times.Length);
        var countedTimes = new CountedList<float>(factors.Input.Times);
        var countedValues = new CountedList<float>(factors.Input.Values);
        var countedSegments = new CountedList<ModelGltfAnimatedAffineInputSegment>(factors.Input.Segments);
        var input = new ModelGltfAnimatedAffineInput(factors.Source, countedTimes, countedValues, countedSegments);
        var retained = new ModelGltfAnimatedAffineResult(input, factors.Times.ToArray(), factors.Children.ToArray(),
            factors.Parents.ToArray(), factors.FirstPoint, factors.Segments.ToArray());
        var proof = ModelGltfTrsDestinationCertificate.AnalyzeWindow(retained, .9001f, .9002f, token);
        Assert.Same(input, proof.Factors.Input);
        Assert.InRange(countedTimes.Reads, 1, 128);
        Assert.InRange(countedValues.Reads, 1, 64);
        Assert.InRange(countedSegments.Reads, 1, 40);
        AssertSource(proof, source.Sample(.90015f, token));
    }

    /// <summary>Creates a retained position source without modifying native quaternion or mapping policies.</summary>
    private static SceneGranny1SrtCurve Translation(float[] times, float[] values, CancellationToken token)
    {
        return new SceneGranny1SrtCurve(SceneGrannySrt.Identity, new SceneGrannyCurve(1, 3, times, values), null,
            cancellationToken: token);
    }

    /// <summary>Encodes the actual factor keys as ordinary GLB channels and reads them with the pinned consumer.</summary>
    private static ModelRoot Encode(ModelGltfAnimatedAffineResult factors, CancellationToken token)
    {
        var tracks = new List<SceneTransformTrack>();
        for (var node = 0; node < 2; node++)
        {
            var values = node == 0 ? factors.Children : factors.Parents;
            tracks.Add(new SceneTransformTrack(node, SceneTransformProperty.Rotation, factors.Times,
                values.SelectMany(static value => new[]
                    { value.Rotation.X, value.Rotation.Y, value.Rotation.Z, value.Rotation.W })));
            tracks.Add(new SceneTransformTrack(node, SceneTransformProperty.Scale, factors.Times,
                values.SelectMany(static value => new[] { value.Scale.X, value.Scale.Y, value.Scale.Z })));
            tracks.Add(new SceneTransformTrack(node, SceneTransformProperty.Translation, factors.Times,
                values.SelectMany(static value =>
                    new[] { value.Translation.X, value.Translation.Y, value.Translation.Z })));
        }

        var document = new ModelDocument("fixture", "window factors", [new SceneDefinition("scene", [1])],
            [new SceneNode("child", factors.Children[0]), new SceneNode("parent", factors.Parents[0], [0])], [],
            animations: [new SceneAnimation("motion", [], transformTracks: tracks)]);
        var bytes = GltfExporter.Encode(SceneGltfBuilder.Build(document, GltfExportIntent.Interchange, token), token);
        using var stream = new MemoryStream(bytes, false);
        return ModelRoot.ReadGLB(stream);
    }

    /// <summary>Checks actual decoded factor matrices and their exact product against every published local envelope.</summary>
    private static void AssertActual(ModelGltfTrsDestinationResult proof, ModelRoot model, float seconds,
        Matrix4x4 source)
    {
        AssertSource(proof, source);
        var clip = Assert.Single(model.LogicalAnimations);
        var child = model.LogicalNodes[0].GetLocalTransform(clip, seconds).Matrix;
        var parent = model.LogicalNodes[1].GetLocalTransform(clip, seconds).Matrix;
        for (var row = 0; row < 4; row++)
        {
            for (var column = 0; column < 4; column++)
            {
                var lane = row * 4 + column;
                var a = proof.ChildRuntimeEnvelope.Components[lane];
                var b = proof.ParentRuntimeEnvelope.Components[lane];
                Assert.InRange(child[row, column], a.Low, a.High);
                Assert.InRange(parent[row, column], b.Low, b.High);
                double product = 0;
                for (var inner = 0; inner < 4; inner++)
                {
                    product += (double)child[row, inner] * parent[inner, column];
                }

                Assert.InRange(Math.Abs(product - source[row, column]), 0, proof.CompleteAbsoluteLocalError);
            }
        }
    }

    /// <summary>Checks the actual native source matrix against all sixteen restricted source components.</summary>
    private static void AssertSource(ModelGltfTrsDestinationResult proof, Matrix4x4 source)
    {
        for (var lane = 0; lane < 16; lane++)
        {
            var interval = proof.SourceRuntimeLocalEnvelope.Components[lane];
            Assert.InRange(source[lane / 4, lane % 4], interval.Low, interval.High);
        }
    }

    /// <summary>Computes a conservative determinant enclosure independently from the hierarchy proof admission.</summary>
    private static Bound Determinant(SceneAffineMatrixEnvelope matrix)
    {
        var a = matrix.Components;
        return a[0] * (a[5] * a[10] - a[6] * a[9]) -
               a[1] * (a[4] * a[10] - a[6] * a[8]) +
               a[2] * (a[4] * a[9] - a[5] * a[8]);
    }

    /// <summary>Counts indexed reads and refuses enumeration, exposing accidental full source scans or copies.</summary>
    private sealed class CountedList<T>(IReadOnlyList<T> source) : IReadOnlyList<T>
    {
        /// <summary>Indexed reads performed by the window operation.</summary>
        internal int Reads { get; private set; }

        /// <summary>The unchanged retained item count.</summary>
        public int Count => source.Count;

        /// <summary>Returns the exact retained item while counting one indexed access.</summary>
        public T this[int index]
        {
            get
            {
                Reads++;
                return source[index];
            }
        }

        /// <summary>Rejects enumeration because a narrow window must use bounded indexed overlap lookup.</summary>
        public IEnumerator<T> GetEnumerator()
        {
            throw new InvalidOperationException("Window certification must not enumerate complete input buffers.");
        }

        /// <summary>Rejects untyped enumeration for the same bounded-work requirement.</summary>
        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }
}
