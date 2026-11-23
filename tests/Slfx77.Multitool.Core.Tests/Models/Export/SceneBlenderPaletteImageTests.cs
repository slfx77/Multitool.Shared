// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Tests.Models.Export;

/// <summary>Checks complete Blender channel image reuse without changing clocks, references or output spaces.</summary>
public sealed class SceneBlenderPaletteImageTests
{
    private static readonly IReadOnlyList<Bound> Identity =
        SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity).Components;

    /// <summary>A completed helper/rest cancellation tightens moving geometry, including under an actual output root.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CompletedChannelsTightenTheSamePositionProof(bool scaled)
    {
        var fixture = Create(scaled, moving: true);
        var before = fixture.Channels[0].ToArray();
        var ordinary = Prepare(fixture, null);
        var contracted = Prepare(fixture, fixture.Channels);
        Assert.NotNull(ordinary);
        Assert.NotNull(contracted);
        var originalBound = Position(fixture, ordinary);
        var contractedBound = Position(fixture, contracted);
        Assert.True(originalBound < 1, $"Motion refinement retained the loose input bound: {originalBound:R}.");
        Assert.True(contractedBound < originalBound,
            $"Completed channels must improve the motion bound: {contractedBound:R} versus {originalBound:R}.");
        Assert.InRange(contractedBound, 0, originalBound);
        Assert.Equal(before, fixture.Channels[0]);

        // The source keeps moving while the helper/rest chain rounds this whole window to x=.5.
        // Independent original four-slot skin execution must stay inside the all-time bound;
        // these endpoint samples do not establish that bound or replace the whole-window proof.
        var evaluator = new ScenePoseEvaluator(fixture.Source.Document, TestContext.Current.CancellationToken);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        Vector3? previousSource = null;
        foreach (var time in new[] { fixture.Source.StartSeconds, fixture.Source.StopSeconds })
        {
            evaluator.EvaluateClip(pose, 0, time, TestContext.Current.CancellationToken);
            var source = SceneGranny2SkinMath.TransformPosition(Vector3.Zero, [0, 0, 0, 0], [255, 0, 0, 0],
                pose.GetSkinMatrices(0).Span, TestContext.Current.CancellationToken);
            var destination = new Vector3(.5f, 0, 0);
            Assert.InRange(Vector3.Distance(source, destination) * (scaled ? 2 : 1), 0, contractedBound);
            if (previousSource is { } previous)
            {
                Assert.NotEqual(previous, source);
            }

            previousSource = source;
        }
    }

    /// <summary>Complete optional evidence is not borrowed from an identically shaped source or root owner.</summary>
    [Fact]
    public void ForeignSourceOrOutputIsRejectedBeforeCharging()
    {
        var charged = 0;
        var fixture = Create(true, count => charged += count);
        var foreign = Create(true);
        var before = charged;
        Assert.Throws<ArgumentException>(() => Prepare(fixture, fixture.Channels, foreign.Source));
        Assert.Throws<ArgumentException>(() => Prepare(fixture, fixture.Channels, output: foreign.Output));
        Assert.Equal(before, charged);
    }

    /// <summary>Malformed channel domains refuse before arithmetic; inconsistent optional values retain the ordinary proof.</summary>
    [Fact]
    public void MissingLanesRefuseAndInconsistentImagesCannotTighten()
    {
        var fixture = Create(false);
        Assert.Throws<ArgumentException>(() => Prepare(fixture, []));
        Assert.Throws<ArgumentException>(() => Prepare(fixture, [Identity.Take(15).ToArray()]));
        var inconsistent = Identity.ToArray();
        inconsistent[12] = Bound.Exact(1_000_000);
        var ordinary = Prepare(fixture, null);
        var retained = Prepare(fixture, [inconsistent]);
        Assert.NotNull(ordinary);
        Assert.NotNull(retained);
        Assert.Equal(Position(fixture, ordinary), Position(fixture, retained));
    }

    /// <summary>Cancellation precedes all palette work and caller work refusal is never optional numerical fallback.</summary>
    [Fact]
    public void CancellationAndPersistentWorkRefusalPropagate()
    {
        var charged = 0;
        Exception? failure = null;
        var fixture = Create(false, count =>
        {
            if (failure is not null)
            {
                throw failure;
            }

            charged += count;
        });
        var before = charged;
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => Prepare(fixture, fixture.Channels, token: canceled.Token));
        Assert.Equal(before, charged);
        failure = new NotSupportedException("Persistent caller work refusal");
        Assert.Same(failure, Assert.Throws<NotSupportedException>(() => Prepare(fixture, fixture.Channels)));
    }

    /// <summary>A whole-window stored image covers both endpoints while keeping their separate smooth references.</summary>
    [Fact]
    public void FullWindowImagesKeepEndpointReferencesAndAllSixteenLanes()
    {
        var token = TestContext.Current.CancellationToken;
        var phases = new[] { Bound.FromBounds(10, 12), Bound.Exact(10), Bound.Exact(12) };
        var runtime = Enumerable.Repeat(Bound.FromBounds(9.75, 12.25), 16).ToArray();
        foreach (var reference in phases)
        {
            var phase = Enumerable.Range(0, 16).Select(lane => new SceneScalarTaylorNode(
                reference, Bound.Exact(lane + 1), Bound.Exact(-lane), 10)).ToArray();
            var original = phase.ToArray();
            SceneMotionRuntimeImages.ContractErrors(phase, runtime, token);
            for (var lane = 0; lane < 16; lane++)
            {
                Assert.Equal(original[lane].Value, phase[lane].Value);
                Assert.Equal(original[lane].First, phase[lane].First);
                Assert.Equal(original[lane].Second, phase[lane].Second);
                Assert.InRange(phase[lane].Error, 2.25, 2.250000000001);
                Assert.InRange(9.75, phase[lane].LowInclusive, phase[lane].HighInclusive);
                Assert.InRange(12.25, phase[lane].LowInclusive, phase[lane].HighInclusive);
            }
        }
    }

    /// <summary>Calls the unchanged public path or the owner-checked internal completed-image path.</summary>
    private static SceneGranny2SkinMotion? Prepare(Fixture fixture,
        IReadOnlyList<IReadOnlyList<Bound>>? channels, SceneSourcePoseEnclosure? source = null,
        SceneHierarchyOutputTransform? output = null, CancellationToken? token = null)
    {
        var cancellation = token ?? TestContext.Current.CancellationToken;
        return channels is null
            ? fixture.Motion.TryPrepareBlenderSkin(0, [0], [fixture.Helper], [fixture.InverseRest], fixture.InverseRoot,
                Identity, Identity, fixture.Root, cancellation)
            : fixture.Motion.TryPrepareBlenderSkin(source ?? fixture.Source, output ?? fixture.Output,
                0, [0], [fixture.Helper], [fixture.InverseRest], fixture.InverseRoot, Identity, Identity,
                fixture.Root, channels, cancellation);
    }

    /// <summary>Runs the unchanged original four-slot source and actual one-group Blender position comparison.</summary>
    private static double Position(Fixture fixture, SceneGranny2SkinMotion motion)
    {
        return motion.RefineBlender(fixture.Source, 0, [0, 0, 0, 0], [255, 0, 0, 0], [0], [1],
            Vector3.Zero, Vector3.Zero, 10, TestContext.Current.CancellationToken);
    }

    /// <summary>
    ///     Creates native motion and independently admitted channel images; the moving case crosses a stored
    ///     cancellation.
    /// </summary>
    private static Fixture Create(bool scaled, Action<int>? charge = null, bool moving = false)
    {
        var token = TestContext.Current.CancellationToken;
        var curve = new SceneGranny2SrtCurve(SceneGrannySrt.Identity,
            moving
                ? new SceneGrannyCurve(1, 3, [0, 2], [0, 0, 0, 4, 0, 0])
                : new SceneGrannyCurve(1, 3, [0, 2], [128, -64, 32, 128, -64, 32]), null, null,
            SceneGranny2Precision.Pc24, SceneGranny2Precision.Pc53, token);
        var frame = new SceneGranny2Frame(SceneGrannySrt.Identity, SceneGranny2TransformComponents.None,
            SceneGranny2Precision.Pc24);
        var document = new ModelDocument("fixture", "Blender completed channel images",
            [new SceneDefinition("scene", [0])], [new SceneNode("joint", frame)], [],
            animations: [new SceneAnimation("translation", [], matrixTracks: [new SceneMatrixTrack(0, curve)])],
            skins: [new SceneSkin("skin", [0], [Matrix4x4.Identity], 0)]);
        var source = SceneSourcePoseBounds.Enclose(new ScenePoseEvaluator(document, token), 0,
            moving ? .25f : .2f, moving ? .250125f : .3f,
            cancellationToken: token);
        var channel = SceneAffineMatrixEnvelope.FromMatrix(moving
            ? Matrix4x4.CreateTranslation(.5f, 0, 0)
            : Matrix4x4.CreateTranslation(128, -64, 32));
        var local = channel;
        var localMotion = SceneTrsLocalMotion.CreateConstant(local, source.StartSeconds, source.StopSeconds, token);
        if (moving)
        {
            var left = Identity.Select(component => (float)component.Low).ToArray();
            var right = left.ToArray();
            right[12] = 4;
            var errors = new double[16];
            errors[12] = .000001;
            localMotion = SceneTrsLocalMotion.CreateLinearMatrix(left, right, 0, 2,
                source.StartSeconds, source.StopSeconds, errors, token);
            var components = channel.Components.ToArray();
            // This covers x=2*t and its admitted Float32 chord execution losses throughout the window.
            components[12] = Bound.FromBounds(.499999, .500251);
            local = new SceneAffineMatrixEnvelope(components);
            // Both extrema round to the same stored helper translation. Monotonic rounding proves
            // that every intermediate time does too; subtracting 8192 then gives the exact channel .5.
            Assert.Equal(8192.5f, (float)(8192 + components[12].Low));
            Assert.Equal(8192.5f, (float)(8192 + components[12].High));
        }

        var root = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(scaled ? 2 : 1));
        var inverse = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(scaled ? .5f : 1));
        var output = new SceneHierarchyOutputTransform(root, root, new double[16]);
        var destination = new SceneHierarchyDestinationNode(null, [local], [localMotion]);
        var motion = SceneGranny2MotionComparison.TryCreateBlender(source, [0], [destination], output,
            SceneSourcePoseBounds.MaximumWorkItems, charge ?? (static _ => { }), token);
        Assert.NotNull(motion);
        var helper = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateTranslation(moving ? 8192 : 0, 0, 0));
        var inverseRest = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateTranslation(moving ? -8192 : 0, 0, 0));
        return new Fixture(source, output, motion, root.Components, inverse.Components,
            helper.Components, inverseRest.Components, [channel.Components]);
    }

    /// <summary>Retains the matching original source, output root, motion graph and completed exact channels.</summary>
    private sealed record Fixture(
        SceneSourcePoseEnclosure Source,
        SceneHierarchyOutputTransform Output,
        SceneGranny2MotionComparison Motion,
        IReadOnlyList<Bound> Root,
        IReadOnlyList<Bound> InverseRoot,
        IReadOnlyList<Bound> Helper,
        IReadOnlyList<Bound> InverseRest,
        IReadOnlyList<IReadOnlyList<Bound>> Channels);
}
