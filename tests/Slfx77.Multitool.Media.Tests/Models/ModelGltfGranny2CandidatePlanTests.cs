// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks source-bound candidate planning and immutable bounded refinement without implying source qualification.</summary>
public sealed class ModelGltfGranny2CandidatePlanTests
{
    private static readonly float[] SourceTimes = [0, 1];
    private static readonly float[] SourceTranslations = [1, 2, 3, 3, 4, 5];
    private static readonly float[] PointTime = [0];
    private static readonly float[] RawRotation = [.25f, -.5f, .75f, 1.25f];
    private static readonly float[] ConstantTranslation = [1, 2, 3];
    private static readonly float[] RepeatedTranslation = [1, 2, 3, 1, 2, 3];
    private static readonly float[] AdditionalTimes = [.75f, .25f, .25f];
    private static readonly float[] MoreTimes = [.5f];
    private static readonly float[] MergePriorTimes = [0, MathF.BitIncrement(.5f), 1];
    private static readonly float[] ExpectedMergedTimes = [0, .25f, MathF.BitIncrement(.5f), .75f, 1];

    private static readonly float[][] InvalidTimes =
        [[float.NaN], [float.PositiveInfinity], [-1], [BitConverter.Int32BitsToSingle(int.MinValue)], [1.01f]];

    private static readonly Matrix4x4[] SingletonMatrices = [Matrix4x4.CreateTranslation(0, 1, 0)];

    /// <summary>
    ///     Raw clips and ordinary singleton clips share helper planning while only the singleton retains local source
    ///     evidence.
    /// </summary>
    [Fact]
    public void PlanRetainsNativeOwnersWithoutPublishingQualifiedLocalEvidence()
    {
        var token = TestContext.Current.CancellationToken;
        var (original, candidate) = Documents(token);
        var limitations = new List<string>();
        var charged = 0;
        var plan = ModelGltfGrannySrtAnimation.Plan(candidate, new Dictionary<int, ModelGltfAffineNode>(), limitations,
            token, count => charged += count);
        Assert.Empty(limitations);
        Assert.InRange(charged, 1, 1000);
        Assert.Equal(3, plan.Tracks.Count);
        Assert.Equal(2, plan.Recipes.Count);
        Assert.Contains(0, plan.Targets);
        Assert.Contains(1, plan.Targets);
        Assert.Same(original.Animations[0], plan.SourceAnimations![0]);
        var raw = plan.Tracks[0];
        Assert.Same(original.Animations[0].MatrixTracks[0], raw.Source);
        Assert.Same(raw.Source, raw.Factors.Input.CandidateSource);
        Assert.False(raw.HasSourceEvidence);
        Assert.Throws<NotSupportedException>(() => raw.Destination);
        var singleton = plan.Tracks[1];
        Assert.Equal(ModelGltfAnimatedAffineOrigin.SingletonMatrix, singleton.Factors.Input.Origin);
        Assert.True(singleton.HasSourceEvidence);
        Assert.Same(singleton.Factors, singleton.Destination.Factors);
        Assert.NotEmpty(plan.Fidelity);
        Assert.All(plan.Fidelity,
            static row => Assert.StartsWith("animation.singleton-matrix-", row.ReasonCode, StringComparison.Ordinal));
        var channels = ModelGltfGrannySrtAnimation.Channels(candidate, 0, plan, [], token).ToArray();
        Assert.Equal(8, channels.Length);
        var child = Assert.Single(channels, static channel => channel.NodeIndex == 0);
        Assert.Equal(SceneTransformProperty.Rotation, child.Property);
        Assert.Equal(raw.Factors.Times[0], Assert.Single(child.Times));
        Assert.Equal(new float[] { 0, 0, 0, 1 }.Select(BitConverter.SingleToInt32Bits),
            child.Values.Select(BitConverter.SingleToInt32Bits));
        var identity = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
        Assert.All(raw.Factors.Children, factor => Assert.Equal(identity, factor));
        var parents = channels.Where(static channel => channel.NodeIndex == 2).ToArray();
        Assert.Equal(3, parents.Length);
        Assert.All(parents,
            channel => Assert.Equal(raw.Factors.Times, channel.Times));
        AssertFactorPlayback(raw.Factors, plan.Recipes[0], child, parents, token);
    }

    /// <summary>Compares emitted compact channels with independently expanded factor keys at endpoints and interior times.</summary>
    /// <param name="factors">The unchanged unqualified factors; their playback does not establish native source fidelity.</param>
    /// <param name="recipe">The retained child and helper rest transforms.</param>
    /// <param name="child">The emitted identity reset on the original node.</param>
    /// <param name="parents">The emitted complete helper channels.</param>
    /// <param name="token">Cancels scene preparation and pose sampling.</param>
    private static void AssertFactorPlayback(ModelGltfAnimatedAffineResult factors, ModelGltfAffineNode recipe,
        SceneTransformTrack child, IReadOnlyList<SceneTransformTrack> parents, CancellationToken token)
    {
        SceneTransformTrack[] expanded =
        [
            new(0, SceneTransformProperty.Rotation, factors.Times,
                factors.Children.SelectMany(static factor => new[]
                    { factor.Rotation.X, factor.Rotation.Y, factor.Rotation.Z, factor.Rotation.W })),
            new(1, SceneTransformProperty.Rotation, factors.Times,
                factors.Parents.SelectMany(static factor => new[]
                    { factor.Rotation.X, factor.Rotation.Y, factor.Rotation.Z, factor.Rotation.W })),
            new(1, SceneTransformProperty.Scale, factors.Times,
                factors.Parents.SelectMany(static factor => new[] { factor.Scale.X, factor.Scale.Y, factor.Scale.Z })),
            new(1, SceneTransformProperty.Translation, factors.Times,
                factors.Parents.SelectMany(static factor => new[]
                    { factor.Translation.X, factor.Translation.Y, factor.Translation.Z }))
        ];
        var compact = new[] { child }.Concat(parents).Select(channel => new SceneTransformTrack(
            channel.NodeIndex == child.NodeIndex ? 0 : 1, channel.Property,
            channel.Times, channel.Values, channel.Interpolation)).ToArray();
        SceneNode[] nodes = [new("child", recipe.Child), new("helper", recipe.Parent, [0])];
        var expectedDocument = new ModelDocument("fixture", "expanded factors", [new SceneDefinition("scene", [1])],
            nodes, [],
            animations:
            [
                new SceneAnimation("factors", [], transformTracks: expanded, durationSeconds: SourceTimes[^1])
            ]);
        var actualDocument = new ModelDocument("fixture", "compact factors", expectedDocument.Scenes,
            nodes, [],
            animations:
            [
                new SceneAnimation("factors", [], transformTracks: compact, durationSeconds: SourceTimes[^1])
            ]);
        var expectedEvaluator = ScenePoseEvaluator.CreateSourceSpace(expectedDocument, token);
        var actualEvaluator = ScenePoseEvaluator.CreateSourceSpace(actualDocument, token);
        var expectedPose = expectedEvaluator.CreateWorkspace(0, token);
        var actualPose = actualEvaluator.CreateWorkspace(0, token);
        foreach (var seconds in factors.Times.Concat(AdditionalTimes).Concat(MoreTimes).Append(float.Epsilon).Distinct()
                     .Order())
        {
            expectedEvaluator.EvaluateClip(expectedPose, 0, seconds, token);
            actualEvaluator.EvaluateClip(actualPose, 0, seconds, token);
            Assert.Equal(Matrix4x4.Identity, actualPose.LocalMatrices.Span[0]);
            Assert.Equal(expectedPose.LocalMatrices.Span[1], actualPose.LocalMatrices.Span[1]);
            Assert.Equal(expectedPose.WorldMatrices.Span[0], actualPose.WorldMatrices.Span[0]);
        }
    }

    /// <summary>
    ///     Successive native resampling retains actual input keys and unrelated tracks while leaving prior helper plans
    ///     intact.
    /// </summary>
    [Fact]
    public void RefinePreservesPriorKeysSourceIdentityAndUnchangedTopology()
    {
        var token = TestContext.Current.CancellationToken;
        var (original, candidate) = Documents(token);
        var plan = Plan(candidate, token);
        var originalKeys = plan.Tracks[0].Factors.Times.ToArray();
        var originalInputKeys = plan.Tracks[0].Factors.Input.Times.ToArray();
        var requested = AdditionalTimes.ToArray();
        var charged = 0;
        var refined =
            ModelGltfGrannySrtAnimation.Refine(plan, original, 0, requested, token, count => charged += count, plan);
        requested[0] = float.NaN;
        var firstCharge = charged;
        var second =
            ModelGltfGrannySrtAnimation.Refine(refined, original, 0, MoreTimes, token, count => charged += count, plan);
        Assert.InRange(firstCharge, 1, 1000);
        Assert.True(charged > firstCharge);
        Assert.NotSame(plan, refined);
        Assert.NotSame(refined, second);
        Assert.Same(plan.Recipes, second.Recipes);
        Assert.Same(plan.Targets, second.Targets);
        Assert.Same(plan.Fidelity, second.Fidelity);
        Assert.Same(plan.Tracks[1], second.Tracks[1]);
        Assert.Same(plan.Tracks[2], second.Tracks[2]);
        Assert.Equal(originalKeys, plan.Tracks[0].Factors.Times);
        Assert.All(originalInputKeys, seconds => Assert.Contains(seconds, refined.Tracks[0].Factors.Input.Times));
        Assert.All(refined.Tracks[0].Factors.Input.Times,
            seconds => Assert.Contains(seconds, second.Tracks[0].Factors.Input.Times));
        Assert.All(AdditionalTimes, seconds => Assert.Contains(seconds, second.Tracks[0].Factors.Input.Times));
        Assert.Contains(.5f, second.Tracks[0].Factors.Input.Times);
        Assert.Same(plan.Tracks[0].Source, second.Tracks[0].Source);
        AssertNativeSamples(second.Tracks[0].Factors.Input, token);
        var retained = Assert.IsAssignableFrom<IList<ModelGltfGrannySrtTrack>>(second.Tracks);
        Assert.Throws<NotSupportedException>(() => retained[0] = plan.Tracks[0]);
        Assert.Same(second,
            ModelGltfGrannySrtAnimation.Refine(second, original, 0, [], token, retainedAdmissionPlan: plan));
    }

    /// <summary>Repair changes varying native candidates while sharing invariant inputs, keys and factor owners exactly.</summary>
    [Fact]
    public void RefinementReusesInvariantNativeTrackBesideVaryingOriginalMotion()
    {
        var token = TestContext.Current.CancellationToken;
        var (original, candidate) = Documents(false, true, token);
        var plan = Plan(candidate, token);
        var varying = plan.Tracks[0];
        var invariant = plan.Tracks[1];
        var priorKeys = invariant.Factors.Times.ToArray();
        Assert.True(ModelGltfGrannySrtAnimation.CanRefineNativeTrack(varying, null, token));
        Assert.False(ModelGltfGrannySrtAnimation.CanRefineNativeTrack(invariant, null, token));
        var refined =
            ModelGltfGrannySrtAnimation.Refine(plan, original, 0, AdditionalTimes, token, retainedAdmissionPlan: plan);

        Assert.NotSame(plan, refined);
        Assert.NotSame(varying, refined.Tracks[0]);
        Assert.Same(invariant, refined.Tracks[1]);
        Assert.Same(plan.Tracks[2], refined.Tracks[2]);
        Assert.Same(plan.SourceAnimations, refined.SourceAnimations);
        Assert.Same(invariant.Source, original.Animations[0].MatrixTracks[1]);
        Assert.Equal(priorKeys, refined.Tracks[1].Factors.Times);
        Assert.DoesNotContain(.75f, refined.Tracks[1].Factors.Input.Times);
        Assert.All(varying.Factors.Input.Times,
            seconds => Assert.Contains(seconds, refined.Tracks[0].Factors.Input.Times));
        Assert.All(AdditionalTimes, seconds => Assert.Contains(seconds, refined.Tracks[0].Factors.Input.Times));
        AssertNativeSamples(refined.Tracks[0].Factors.Input, token);
        AssertNativeSamples(refined.Tracks[1].Factors.Input, token);
    }

    /// <summary>Varying shear resamples the affected native interval while other intervals retain unpromoted helper knots.</summary>
    [Fact]
    public void RefinementKeepsNativeSelectorKeysWithoutPromotingHelperSubdivisions()
    {
        var token = TestContext.Current.CancellationToken;
        var raw = new SceneGranny2SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(0, 3, [0, .5f, .5f, 1],
                [0, 0, 0, 1, 0, 0, 2, 0, 0, 3, 0, 0]), null,
            [
                new SceneGrannyCurve(1, 3, SourceTimes, [2, .1f, 0, 2, .6f, 0]),
                new SceneGrannyCurve(1, 3, SourceTimes, [0, 3, .2f, 0, 3, .4f]),
                new SceneGrannyCurve(1, 3, SourceTimes, [0, 0, 4, 0, 0, 4])
            ],
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, token);
        var track = new SceneMatrixTrack(0, raw);
        var rest = new SceneGranny2Frame(SceneGrannySrt.Identity, raw.Components, SceneGranny2Precision.Pc24);
        var original = new ModelDocument("granny2", "refined shear", [new SceneDefinition("scene", [0])],
            [new SceneNode("raw", rest)], [], animations:
            [new SceneAnimation("motion", [], matrixTracks: [track], durationSeconds: 1)]);
        var candidate = new ModelDocument(original.SourceFormat, original.Name, original.Scenes,
            [new SceneNode("raw", original.Nodes[0].LocalTransform)], [], animations: original.Animations);
        var plan = Plan(candidate, token);
        var prior = Assert.Single(plan.Tracks).Factors;
        var priorNativeKeys = prior.Input.Times.ToArray();
        var priorHelperKeys = prior.Times.ToArray();
        var priorNativeValues = prior.Input.Values.ToArray();
        float[] requests = [.25f, .375f, .25f];
        var synthesized = priorHelperKeys.Except(priorNativeKeys).Except(requests).ToArray();
        Assert.NotEmpty(synthesized);
        Assert.Contains(.5f, priorNativeKeys);
        Assert.Contains(MathF.BitIncrement(.5f), priorNativeKeys);

        var refined = ModelGltfGrannySrtAnimation.Refine(plan, original, 0, requests, token,
            retainedAdmissionPlan: plan);

        var replacement = Assert.Single(refined.Tracks).Factors;
        var expectedKeys = new SortedSet<float>(priorNativeKeys.Concat(requests));
        foreach (var seconds in requests)
        {
            if (priorNativeKeys.Contains(seconds))
            {
                continue;
            }

            // Independent linear lookup selects original native endpoints, not an interval split by an earlier request.
            var before = priorNativeKeys.Last(time => time < seconds);
            var after = priorNativeKeys.First(time => time > seconds);
            expectedKeys.UnionWith(priorHelperKeys.Where(time => time >= before && time <= after));
        }

        Assert.Equal(expectedKeys.Select(BitConverter.SingleToInt32Bits),
            replacement.Input.Times.Select(BitConverter.SingleToInt32Bits));
        Assert.All(priorHelperKeys.Where(static time => time <= .5f),
            seconds => Assert.Contains(seconds, replacement.Input.Times));
        var distant = synthesized.Except(expectedKeys).ToArray();
        Assert.NotEmpty(distant);
        Assert.All(distant, seconds => Assert.DoesNotContain(seconds, replacement.Input.Times));
        Assert.NotSame(prior, replacement);
        Assert.Same(prior, Assert.Single(plan.Tracks).Factors);
        Assert.Equal(priorNativeKeys, prior.Input.Times);
        Assert.Equal(priorHelperKeys, prior.Times);
        Assert.Equal(priorNativeValues, prior.Input.Values);
        Assert.Same(track, replacement.Input.CandidateSource);
        Assert.Same(plan.SourceAnimations, refined.SourceAnimations);
        Assert.Same(plan.Recipes, refined.Recipes);
        Assert.Same(plan.Targets, refined.Targets);
        Assert.Same(plan.Fidelity, refined.Fidelity);
        AssertNativeSamples(replacement.Input, token);
        AssertFreshFactorBounds(replacement);
    }

    /// <summary>A shared repair request already sampled by this varying track retains its exact factors and complete plan.</summary>
    [Fact]
    public void ExistingNativeRequestsReuseVaryingTrackWithoutReplacingFactors()
    {
        var token = TestContext.Current.CancellationToken;
        var (original, candidate) = Documents(token);
        var plan = Plan(candidate, token);
        var prior = plan.Tracks[0];
        Assert.True(ModelGltfGrannySrtAnimation.CanRefineNativeTrack(prior, null, token));
        var charged = 0;

        var result = ModelGltfGrannySrtAnimation.Refine(plan, original, 0, prior.Factors.Input.Times, token,
            count => charged += count, plan);

        Assert.Same(plan, result);
        Assert.Same(prior, result.Tracks[0]);
        Assert.Same(prior.Factors, result.Tracks[0].Factors);
        Assert.True(charged > prior.Factors.Input.Times.Count);
    }

    /// <summary>
    ///     All-invariant requests retain validation, duplicate visit charges and callback/cancellation identity without
    ///     allocation.
    /// </summary>
    [Fact]
    public void InvariantOnlyRefinementPreservesRequestsAndFailureContracts()
    {
        var token = TestContext.Current.CancellationToken;
        var (original, candidate) = Documents(true, false, token);
        var plan = Plan(candidate, token);
        var originalTrack = plan.Tracks[0];
        Assert.False(ModelGltfGrannySrtAnimation.CanRefineNativeTrack(originalTrack, null, token));
        var once = 0;
        var repeated = 0;
        Assert.Same(plan,
            ModelGltfGrannySrtAnimation.Refine(plan, original, 0, MoreTimes, token, count => once += count));
        var duplicates = Enumerable.Repeat(.5f, 64).ToArray();
        Assert.Same(plan,
            ModelGltfGrannySrtAnimation.Refine(plan, original, 0, duplicates, token, count => repeated += count));
        Assert.Equal(duplicates.Length - MoreTimes.Length, repeated - once);
        Assert.True(once > 0);
        foreach (var invalid in InvalidTimes)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                ModelGltfGrannySrtAnimation.Refine(plan, original, 0, invalid, token));
        }

        var failure = new NotSupportedException("Persistent invariant fixture allowance exhausted.");
        Assert.Same(failure, Assert.Throws<NotSupportedException>(() => ModelGltfGrannySrtAnimation.Refine(
            plan, original, 0, MoreTimes, token, _ => throw failure)));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
        var canceled = Assert.Throws<OperationCanceledException>(() => ModelGltfGrannySrtAnimation.Refine(
            plan, original, 0, MoreTimes, cancellation.Token, _ => cancellation.Cancel()));
        Assert.Equal(cancellation.Token, canceled.CancellationToken);
        Assert.Same(plan, ModelGltfGrannySrtAnimation.Refine(plan, original, 0, [], token, _ => throw failure));
        Assert.Same(originalTrack, plan.Tracks[0]);
        Assert.DoesNotContain(.5f, originalTrack.Factors.Input.Times);
        AssertNativeSamples(originalTrack.Factors.Input, token);
    }

    /// <summary>Reuse requires singleton source controls and exact stored bits in every input and both factor sequences.</summary>
    /// <param name="difference">The independently changed source or candidate component.</param>
    [Theory]
    [InlineData("controls")]
    [InlineData("input")]
    [InlineData("child")]
    [InlineData("parent")]
    public void CandidateDifferencesRemainEligibleForNativeRefinement(string difference)
    {
        var token = TestContext.Current.CancellationToken;
        var (_, candidate) = Documents(true, false, token);
        var original = Plan(candidate, token).Tracks[0];
        Assert.False(ModelGltfGrannySrtAnimation.CanRefineNativeTrack(original, null, token));
        var source = original.Source;
        var factors = original.Factors;
        var input = factors.Input;
        var children = factors.Children.ToArray();
        var parents = factors.Parents.ToArray();
        if (difference == "controls")
        {
            source = new SceneMatrixTrack(0, new SceneGranny2SrtCurve(SceneGrannySrt.Identity,
                new SceneGrannyCurve(1, 3, SourceTimes, RepeatedTranslation), null, null,
                SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, token));
            input = new ModelGltfAnimatedAffineInput(source, input.Times, input.Values, token);
        }
        else if (difference == "input")
        {
            var values = input.Values.ToArray();
            values[28] = MathF.BitIncrement(values[28]);
            input = new ModelGltfAnimatedAffineInput(source, input.Times, values, token);
        }
        else if (difference == "child")
        {
            Assert.Equal(0, BitConverter.SingleToInt32Bits(children[1].Translation.X));
            children[1] = children[1] with
            {
                Translation = new Vector3(BitConverter.Int32BitsToSingle(int.MinValue), 0, 0)
            };
        }
        else
        {
            parents[1] = parents[1] with
            {
                Scale = parents[1].Scale with { X = MathF.BitIncrement(parents[1].Scale.X) }
            };
        }

        var changed = new ModelGltfGrannySrtTrack(original.AnimationIndex, original.TrackIndex, source,
            new ModelGltfAnimatedAffineResult(input, factors.Times.ToArray(), children, parents, factors.FirstPoint,
                factors.Segments.ToArray()));
        Assert.True(ModelGltfGrannySrtAnimation.CanRefineNativeTrack(changed, null, token));
        Assert.False(ModelGltfGrannySrtAnimation.CanRefineNativeTrack(original, null, token));
    }

    /// <summary>Changed clip owners, invalid key visits and exhausted live storage cannot publish a replacement plan.</summary>
    [Fact]
    public void RefinementRejectsChangedOwnersAndInvalidOrUnboundedRequests()
    {
        var token = TestContext.Current.CancellationToken;
        var (original, candidate) = Documents(token);
        var plan = Plan(candidate, token);
        var changedClip = new SceneAnimation(original.Animations[0].Name, [],
            matrixTracks: original.Animations[0].MatrixTracks, durationSeconds: .5f);
        var changed = new ModelDocument(original.SourceFormat, original.Name, original.Scenes, original.Nodes,
            original.Meshes, animations: [changedClip, original.Animations[1]]);
        Assert.Throws<ArgumentException>(() => ModelGltfGrannySrtAnimation.Refine(plan, changed, 0, MoreTimes, token));
        foreach (var times in InvalidTimes)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                ModelGltfGrannySrtAnimation.Refine(plan, original, 0, times, token));
        }

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ModelGltfGrannySrtAnimation.Refine(plan, original, 2, MoreTimes, token));
        var excessive = new float[ModelGltfAnimatedAffineConversion.MaximumKeys + 1];
        Assert.Throws<NotSupportedException>(() =>
            ModelGltfGrannySrtAnimation.Refine(plan, original, 0, excessive, token));
        var input = plan.Tracks[0].Factors.Input;
        Assert.Throws<NotSupportedException>(() => ModelGltfAnimatedAffineConversion.Lower(input,
            ModelGltfAnimatedAffineConversion.MaximumWorkingBytes, token));
        Assert.Throws<NotSupportedException>(() => ModelGltfGranny2AnimationInput.Prepare(original.Animations[0],
            plan.Tracks[0].Source, null, ModelGltfAnimatedAffineConversion.MaximumWorkingBytes, null, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => ModelGltfAnimatedAffineConversion.Lower(input, -1, token));
        Assert.Same(input, plan.Tracks[0].Factors.Input);
    }

    /// <summary>
    ///     Persistent callbacks retain completed work on failure or cancellation and their own errors propagate
    ///     unchanged.
    /// </summary>
    [Fact]
    public void FailedPreparationAndRefinementKeepWorkChargesWithoutPartialPublication()
    {
        var token = TestContext.Current.CancellationToken;
        var (original, candidate) = Documents(token);
        var plan = Plan(candidate, token);
        var originalTrack = plan.Tracks[0];
        var refused = new NotSupportedException("Persistent fixture allowance exhausted.");
        var charges = 0;
        Assert.Same(refused, Assert.Throws<NotSupportedException>(() => ModelGltfGrannySrtAnimation.Plan(candidate,
            new Dictionary<int, ModelGltfAffineNode>(), new List<string>(), token, count =>
            {
                charges += count;
                throw refused;
            })));
        Assert.True(charges > 0);
        var priorCharge = charges;
        Assert.Same(refused, Assert.Throws<NotSupportedException>(() => ModelGltfGrannySrtAnimation.Refine(plan,
            original, 0, MoreTimes, token, count =>
            {
                charges += count;
                throw refused;
            })));
        Assert.True(charges > priorCharge);
        var visits = 0;
        var partitionFailure =
            new ArgumentOutOfRangeException("Fixture partition allowance exhausted.", innerException: null);
        Assert.Same(partitionFailure, Assert.Throws<ArgumentOutOfRangeException>(() =>
            ModelGltfGranny2AnimationInput.Prepare(
                original.Animations[0], originalTrack.Source, null, 0, count =>
                {
                    charges += count;
                    if (++visits == 2)
                    {
                        throw partitionFailure;
                    }
                }, token)));
        Assert.Equal(2, visits);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
        priorCharge = charges;
        var canceled = Assert.Throws<OperationCanceledException>(() => ModelGltfGrannySrtAnimation.Refine(plan,
            original, 0, MoreTimes, cancellation.Token, count =>
            {
                charges += count;
                cancellation.Cancel();
            }));
        Assert.Equal(cancellation.Token, canceled.CancellationToken);
        Assert.True(charges > priorCharge);
        Assert.Same(originalTrack, plan.Tracks[0]);
        Assert.DoesNotContain(.5f, originalTrack.Factors.Input.Times);
    }

    /// <summary>A small exact union fits beside large retained factor owners without reserving the maximum possible tree.</summary>
    [Fact]
    public void TinyKeyUnionBesideLargeRetainedFactorsPreservesOriginalBits()
    {
        var token = TestContext.Current.CancellationToken;
        var prior = MergePriorTimes.ToArray();
        var additional = AdditionalTimes.ToArray();
        var charged = 0;
        var keys = ModelGltfGrannySrtAnimation.MergeKeys(prior, additional,
            ModelGltfAnimatedAffineConversion.MaximumWorkingBytes - 1024L * 1024, count => charged += count, token);
        Assert.Equal(ExpectedMergedTimes.Select(BitConverter.SingleToInt32Bits),
            keys.Select(BitConverter.SingleToInt32Bits));
        Assert.Equal(prior.Length + additional.Length, charged);
        keys[0] = float.NaN;
        Assert.Equal(MergePriorTimes, prior);
        Assert.Equal(AdditionalTimes, additional);
    }

    /// <summary>Unique-key growth still refuses atomically when live retained factors leave insufficient space.</summary>
    [Fact]
    public void GrowingKeyUnionPreservesChargesAndInputsOnMemoryRefusal()
    {
        var token = TestContext.Current.CancellationToken;
        var requested = Enumerable.Range(0, 2048).Select(static index => index / 2048f).ToArray();
        var before = requested.ToArray();
        var charged = 0;
        float[]? published = null;
        var failure = Assert.Throws<NotSupportedException>(() => published = ModelGltfGrannySrtAnimation.MergeKeys(
            SourceTimes, requested, ModelGltfAnimatedAffineConversion.MaximumWorkingBytes - 128L * 1024,
            count => charged += count, token));
        Assert.Contains("128 MiB working allowance", failure.Message, StringComparison.Ordinal);
        Assert.InRange(charged, SourceTimes.Length + 1, SourceTimes.Length + requested.Length - 1);
        Assert.Null(published);
        Assert.Equal(before, requested);
    }

    /// <summary>Repeated key requests share union storage while every original visit remains charged.</summary>
    [Fact]
    public void DuplicateKeyRequestsRetainVisitChargesWithoutInflatingUnionStorage()
    {
        var token = TestContext.Current.CancellationToken;
        var requested = Enumerable.Repeat(MoreTimes[0], 2048).ToArray();
        var retainedBytes = ModelGltfAnimatedAffineConversion.MaximumWorkingBytes - 128L * 1024;
        var singleWork = 0;
        var repeatedWork = 0;
        var expected = ModelGltfGrannySrtAnimation.MergeKeys(SourceTimes, MoreTimes, retainedBytes,
            count => singleWork += count, token);
        var actual = ModelGltfGrannySrtAnimation.MergeKeys(SourceTimes, requested, retainedBytes,
            count => repeatedWork += count, token);
        Assert.Equal(expected.Select(BitConverter.SingleToInt32Bits), actual.Select(BitConverter.SingleToInt32Bits));
        Assert.Equal(requested.Length - MoreTimes.Length, repeatedWork - singleWork);
        Assert.All(requested, static seconds => Assert.Equal(MoreTimes[0], seconds));
    }

    /// <summary>Creates exact native source owners and a same-index ordinary rest candidate sharing those original clips.</summary>
    /// <param name="token">Cancels native source preparation and source structural validation.</param>
    /// <returns>The native source document and its ordinary rest candidate.</returns>
    private static (ModelDocument Original, ModelDocument Candidate) Documents(CancellationToken token)
    {
        return Documents(false, false, token);
    }

    /// <summary>Varies original native constancy while retaining exact clips in the ordinary rest candidate.</summary>
    /// <param name="invariantSource">Uses a singleton source on the first native target.</param>
    /// <param name="invariantExtra">Replaces the ordinary singleton track with a constant native track.</param>
    /// <param name="token">Cancels native source preparation and source structural validation.</param>
    /// <returns>The native source document and its ordinary rest candidate.</returns>
    private static (ModelDocument Original, ModelDocument Candidate) Documents(bool invariantSource,
        bool invariantExtra, CancellationToken token)
    {
        var raw = new SceneGranny2SrtCurve(SceneGrannySrt.Identity,
            invariantSource
                ? new SceneGrannyCurve(0, 3, PointTime, ConstantTranslation)
                : new SceneGrannyCurve(1, 3, SourceTimes, SourceTranslations),
            invariantSource ? null : new SceneGrannyCurve(0, 4, PointTime, RawRotation), null,
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, token);
        var track = new SceneMatrixTrack(0, raw);
        var singleton = invariantExtra
            ? new SceneMatrixTrack(1, new SceneGranny2SrtCurve(SceneGrannySrt.Identity,
                null, null, null, SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, token))
            : new SceneMatrixTrack(1, PointTime, SingletonMatrices, SceneMatrixInterpolation.LinearClamped);
        var rest = new SceneGranny2Frame(SceneGrannySrt.Identity, raw.Components, SceneGranny2Precision.Pc24);
        var ordinary = new SceneNode("ordinary", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One));
        var extra = invariantExtra
            ? new SceneNode("constant raw", new SceneGranny2Frame(SceneGrannySrt.Identity,
                SceneGranny2TransformComponents.None, SceneGranny2Precision.Pc24))
            : ordinary;
        var original = new ModelDocument("granny2", "candidate planning", [new SceneDefinition("scene", [0, 1])],
            [new SceneNode("raw", rest), extra], [], animations:
            [
                new SceneAnimation("duplicate", [], matrixTracks: [track, singleton], durationSeconds: 1),
                new SceneAnimation("duplicate", [], matrixTracks: [track], durationSeconds: 1)
            ]);
        SceneValidation.ValidateStructure(original, token);
        var candidate = new ModelDocument(original.SourceFormat, original.Name, original.Scenes,
            [new SceneNode("raw", original.Nodes[0].LocalTransform), ordinary], original.Meshes,
            animations: original.Animations);
        return (original, candidate);
    }

    /// <summary>Prepares a successful small candidate plan using the same entry point as GLB admission.</summary>
    /// <param name="candidate">Ordinary rest nodes with exact original clips.</param>
    /// <param name="token">Cancels factor preparation.</param>
    /// <returns>The complete candidate plan without local source claims for native tracks.</returns>
    private static ModelGltfGrannySrtPlan Plan(ModelDocument candidate, CancellationToken token)
    {
        var limitations = new List<string>();
        var result =
            ModelGltfGrannySrtAnimation.Plan(candidate, new Dictionary<int, ModelGltfAffineNode>(), limitations, token);
        Assert.Empty(limitations);
        return result;
    }

    /// <summary>
    ///     Checks complete fresh factor coverage and its unchanged chord-only allowance without claiming native
    ///     interpolation fidelity.
    /// </summary>
    /// <param name="factors">A complete replacement produced by the existing affine factorizer.</param>
    private static void AssertFreshFactorBounds(ModelGltfAnimatedAffineResult factors)
    {
        Assert.False(factors.Input.HasSourceEvidence);
        Assert.Equal(factors.Input.Times[0], factors.Times[0]);
        Assert.Equal(factors.Input.Times[^1], factors.Times[^1]);
        Assert.Equal(factors.Times.Count, factors.Children.Count);
        Assert.Equal(factors.Times.Count, factors.Parents.Count);
        Assert.Equal(factors.Times.Count - 1, factors.Segments.Count);
        Assert.InRange(factors.FirstPoint.MaximumAbsoluteFactorError, 0,
            ModelGltfAnimatedAffineConversion.MaximumNormalizedFactorError * factors.FirstPoint.ReferenceMagnitude);
        for (var index = 0; index < factors.Segments.Count; index++)
        {
            var segment = factors.Segments[index];
            Assert.Equal(factors.Times[index], segment.StartSeconds);
            Assert.Equal(factors.Times[index + 1], segment.StopSeconds);
            Assert.False(segment.HasSourceEvidence);
            Assert.InRange(segment.MaximumAbsoluteFactorError, 0,
                ModelGltfAnimatedAffineConversion.MaximumNormalizedFactorError * segment.ReferenceMagnitude);
            Assert.Equal(16, segment.ChildMatrixEnclosure.Count);
            Assert.Equal(16, segment.ParentMatrixEnclosure.Count);
        }
    }

    /// <summary>Checks that refinement resamples the original native frame at every retained input key.</summary>
    /// <param name="input">The replacement native candidate chords.</param>
    /// <param name="token">Cancels direct native evaluation.</param>
    private static void AssertNativeSamples(ModelGltfAnimatedAffineInput input, CancellationToken token)
    {
        var raw = input.CandidateSource!.Granny2Srt!;
        for (var key = 0; key < input.Times.Count; key++)
        {
            var expected = raw.SampleFrame(input.Times[key], token).ComposeWorld(Matrix4x4.Identity, token);
            for (var lane = 0; lane < 16; lane++)
            {
                Assert.Equal(BitConverter.SingleToInt32Bits(expected[lane / 4, lane % 4]),
                    BitConverter.SingleToInt32Bits(input.Values[key * 16 + lane]));
            }
        }
    }
}
