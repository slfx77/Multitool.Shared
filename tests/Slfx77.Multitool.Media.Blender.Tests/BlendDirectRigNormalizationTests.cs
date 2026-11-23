// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Preserves the common native reciprocal through bounded complete pose alternatives.</summary>
public sealed class BlendDirectRigNormalizationTests
{
    private static readonly B[] Translation = [B.Exact(0), B.Exact(0), B.Exact(0)];
    private static readonly B[] Scale = [B.Exact(1), B.Exact(1), B.Exact(1)];
    private static readonly B[] Rotation =
    [
        B.Exact(0.706560134887695f), B.Exact(-0.0277977753430605f),
        B.Exact(0.0277977772057056f), B.Exact(0.70656019449234f)
    ];

    /// <summary>Both admitted normalization outcomes remain represented rather than choosing the measured branch.</summary>
    [Fact]
    public void EveryStoredReciprocalInTheOriginalIntervalIsRetained()
    {
        var token = TestContext.Current.CancellationToken;
        var reciprocal = BlendOrdinaryLocalDestinationArithmetic.NormalizationReciprocal(Rotation, out var raw, token);
        Assert.Equal(1d, reciprocal.Low);
        Assert.Equal((double)MathF.BitIncrement(1f), reciprocal.High);
        var alternatives = BlendDirectRigLocalAlternatives.Enclose(Translation, Rotation, Scale, out _, token);
        Assert.Equal(2, alternatives.Count);
        foreach (var value in new[] { 1f, MathF.BitIncrement(1f) })
        {
            var normalized = BlendOrdinaryLocalDestinationArithmetic.ApplyReciprocal(raw, B.Exact(value));
            var expected = BlendOrdinaryLocalDestinationArithmetic.EncloseNormalized(Translation, normalized, Scale, token);
            Assert.Contains(alternatives, matrix => matrix.Components.SequenceEqual(expected.Components));
        }
    }

    [Fact]
    public void AdjacentStoredComponentsKeepEveryQuaternionAndNormalizationOutcome()
    {
        var token = TestContext.Current.CancellationToken;
        var first = 0.7070170640945435f;
        var second = MathF.BitIncrement(first);
        var small = 0.011255322024226189f;
        B[] rotation = [B.FromBounds(first, second), B.Exact(small), B.Exact(-small), B.FromBounds(first, second)];
        var images = BlendDirectRigLocalAlternatives.TryPartitionComponent(Translation, rotation, Scale, token);
        Assert.NotNull(images);
        Assert.InRange(images.Count, 2, BlendDirectRigLocalAlternatives.MaximumCount);
        foreach (var x in new[] { first, second })
        foreach (var w in new[] { first, second })
        {
            B[] exact = [B.Exact(x), B.Exact(small), B.Exact(-small), B.Exact(w)];
            var expected = BlendDirectRigLocalAlternatives.Enclose(Translation, exact, Scale, out _, token);
            foreach (var matrix in expected)
            {
                Assert.Contains(images, candidate => candidate.Components.SequenceEqual(matrix.Components));
            }
        }
    }

    [Fact]
    public void BroadOrConstantInputUsesTheExistingNormalizationEnclosure()
    {
        var token = TestContext.Current.CancellationToken;
        B[] broad = [B.FromBounds(-.5, .5), B.Exact(0), B.Exact(0), B.Exact(1)];
        Assert.Null(BlendDirectRigLocalAlternatives.TryPartitionComponent(Translation, broad, Scale, token));
        Assert.Null(BlendDirectRigLocalAlternatives.TryPartitionComponent(Translation, Rotation, Scale, token));
    }

    /// <summary>A broad moving quaternion keeps the complete ordinary fallback instead of truncating its outcomes.</summary>
    [Fact]
    public void WideReciprocalDomainUsesTheUnchangedFallback()
    {
        B[] varying = [B.FromBounds(-.5, .5), B.Exact(0), B.Exact(0), B.Exact(1)];
        var token = TestContext.Current.CancellationToken;
        var alternatives = BlendDirectRigLocalAlternatives.Enclose(Translation, varying, Scale, out var full, token);
        Assert.Same(full, Assert.Single(alternatives));
        var expected = BlendOrdinaryLocalDestinationArithmetic.Enclose(Translation, varying, Scale, token);
        Assert.Equal(expected.Components, full.Components);
    }

    /// <summary>The common singleton reciprocal retains its already composed full matrix by identity.</summary>
    [Fact]
    public void SingletonReciprocalReusesThePreparedFullMatrix()
    {
        var token = TestContext.Current.CancellationToken;
        B[] identity = [B.Exact(0), B.Exact(0), B.Exact(0), B.Exact(1)];
        var alternatives = BlendDirectRigLocalAlternatives.Enclose(Translation, identity, Scale, out var full, token);
        Assert.Same(full, Assert.Single(alternatives));
        var expected = BlendOrdinaryLocalDestinationArithmetic.Enclose(Translation, identity, Scale, token);
        Assert.Equal(expected.Components, full.Components);
    }

    /// <summary>Dependency preservation narrows a completed child channel while enclosing every admitted full-parent case.</summary>
    [Fact]
    public void CompletedChannelsAvoidIndependentRootRotationLanes()
    {
        var token = TestContext.Current.CancellationToken;
        var set = BlendDirectRigDestinationFixture.Prepare();
        var evaluator = new BlendDirectRigEvaluator(set.Rigs[0], token);
        var binding = new BlendDirectRigDestinationBinding(set, 0,
            BlendInverseProfile.Qualified(BlendInverseReciprocalSchedule.Division, new string('0', 64)), token);
        var identity = BlendMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var root = BlendMatrixEnvelope.FromAffine(BlendOrdinaryLocalDestinationArithmetic.Enclose(Translation, Rotation, Scale, token));
        var alternatives = BlendDirectRigLocalAlternatives.Enclose(Translation, Rotation, Scale, out _, token);
        var coarse = BlendDirectRigLocalWindow.FromQualifiedMatrices(evaluator, 0, 0, 1, [identity, root], token);
        var plain = binding.Enclose(coarse, token);
        var retained = binding.Enclose(coarse.WithAlternatives([new[] { identity }, alternatives], token), token);
        Assert.True(Width(retained.Palette.Channels[0], 13) < Width(plain.Palette.Channels[0], 13) * .5);
        foreach (var alternative in alternatives)
        {
            var single = binding.Enclose(BlendDirectRigLocalWindow.FromQualifiedMatrices(evaluator, 0, 0, 1,
                [identity, alternative], token), token);
            for (var joint = 0; joint < 2; joint++)
            {
                Contains(retained.Palette.Channels[joint], single.Palette.Channels[joint]);
            }
        }
    }

    /// <summary>Too many parent/local combinations retain their full hull, including the extreme combinations.</summary>
    [Fact]
    public void ParentAlternativeCapDoesNotDropAnyBranch()
    {
        var token = TestContext.Current.CancellationToken;
        var set = BlendDirectRigDestinationFixture.Prepare();
        var evaluator = new BlendDirectRigEvaluator(set.Rigs[0], token);
        var binding = new BlendDirectRigDestinationBinding(set, 0, token);
        var roots = Enumerable.Range(1, BlendDirectRigLocalAlternatives.MaximumCount)
            .Select(value => BlendMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(value, 1, 1))).ToArray();
        BlendMatrixEnvelope[] children = [BlendMatrixEnvelope.FromMatrix(Matrix4x4.Identity),
            BlendMatrixEnvelope.FromMatrix(Matrix4x4.CreateTranslation(1, 0, 0))];
        var rootLanes = roots[0].Components.ToArray();
        rootLanes[0] = B.FromBounds(1, roots.Length);
        var childLanes = children[0].Components.ToArray();
        childLanes[12] = B.FromBounds(0, 1);
        var local = BlendDirectRigLocalWindow.FromQualifiedMatrices(evaluator, 0, 0, 1,
            [new(childLanes), new(rootLanes)], token).WithAlternatives([children, roots], token);
        var result = binding.Enclose(local, token);
        Assert.InRange(0d, result.Palette.Channels[0].Components[12].Low, result.Palette.Channels[0].Components[12].High);
        Assert.InRange((double)roots.Length, result.Palette.Channels[0].Components[12].Low, result.Palette.Channels[0].Components[12].High);
    }

    /// <summary>Cancellation remains authoritative before either alternative construction or publication.</summary>
    [Fact]
    public void AlternativeConstructionRetainsCallerCancellation()
    {
        var canceled = new CancellationToken(true);
        Assert.Equal(canceled, Assert.Throws<OperationCanceledException>(() =>
            BlendDirectRigLocalAlternatives.Enclose(Translation, Rotation, Scale, out _, canceled)).CancellationToken);
        var set = BlendDirectRigDestinationFixture.Prepare();
        var evaluator = new BlendDirectRigEvaluator(set.Rigs[0], TestContext.Current.CancellationToken);
        var local = BlendDirectRigLocalBounds.EncloseRest(evaluator, TestContext.Current.CancellationToken);
        Assert.Equal(canceled, Assert.Throws<OperationCanceledException>(() =>
            local.WithAlternatives(local.Alternatives!, canceled)).CancellationToken);
    }

    private static double Width(BlendMatrixEnvelope matrix, int lane) => matrix.Components[lane].High - matrix.Components[lane].Low;

    private static void Contains(BlendMatrixEnvelope outer, BlendMatrixEnvelope inner)
    {
        for (var lane = 0; lane < 16; lane++)
        {
            Assert.InRange(inner.Components[lane].Low, outer.Components[lane].Low, outer.Components[lane].High);
            Assert.InRange(inner.Components[lane].High, outer.Components[lane].Low, outer.Components[lane].High);
        }
    }
}
