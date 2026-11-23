// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks complete native clip retries, exact package candidates and persistent refinement failures.</summary>
public sealed class BlendNativeHierarchyRefinementTests
{
    private const int MaximumWork = 1_048_576;
    private static readonly int[] RootNode = [0];
    private static readonly int?[] AttemptIndices = [null, 0, 0, 1, 2, 3];
    private static readonly int?[] AliasedAttemptIndices = [null, 0, 1, 1, null, 0, 1];
    private static readonly float[] SourceTimes = [0, 2];
    private static readonly float[] SourceRotations = [0, 0, 0, 1, 0, 0, 1, 0];
    private static readonly float[] FirstRefinement = [.75f];
    private static readonly float[] LaterRefinement = [.25f];

    /// <summary>Failed sibling intervals share one native resampling pass instead of repeatedly restarting after each point.</summary>
    [Fact]
    [SuppressMessage("Sonar", "S1244",
        Justification = "Exact stored Float32 endpoints identify singleton probes and the two missing dyadic keys.")]
    public void FailedSiblingPointsAreResampledInOneBatch()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document();
        var (owner, _, preparation) = Prepare(source);
        var curve = Assert.Single(BlendAnimationCurves.Enumerate(source.Animations[0]));
        var original = preparation.GetGranny2(curve, token);
        Assert.DoesNotContain(.25f, original.Samples.Times);
        Assert.DoesNotContain(.75f, original.Samples.Times);
        var attempts = 0;
        var probes = new HashSet<float>();
        var result = owner.AnalyzeRefined((index, first, last, _) =>
        {
            if (index is null || attempts > 1)
            {
                return true;
            }

            if (!first.Equals(last))
            {
                return false;
            }

            if (first.Equals(.25f) || first.Equals(.75f))
            {
                probes.Add(first);
                return false;
            }

            return true;
        }, index =>
        {
            if (index == 0)
            {
                attempts++;
            }
        }, token);
        Assert.Equal(2, attempts);
        Assert.Equal(2, probes.Count);
        Assert.Equal(1, preparation.NativeRevision);
        Assert.Equal(2, result.AcceptedWindowCount);
        var final = preparation.GetGranny2(curve, token);
        Assert.Contains(.25f, final.Samples.Times);
        Assert.Contains(.75f, final.Samples.Times);
        result.RequireCurrentPreparation(preparation);
    }

    /// <summary>
    ///     Native-key retries reuse one complete source proof while rebuilding destination evidence and smaller source
    ///     windows.
    /// </summary>
    [Fact]
    [SuppressMessage("Sonar", "S1244",
        Justification = "Exact dyadic endpoints identify the whole clip and the missing source sample being refined.")]
    public void NativeRefinementRetainsOnlyWholePhaseSourceEnclosure()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document();
        var (owner, evaluator, preparation) = Prepare(source);
        var curve = Assert.Single(BlendAnimationCurves.Enumerate(source.Animations[0]));
        Assert.DoesNotContain(.75f, preparation.GetGranny2(curve, token).Samples.Times);
        var attempts = 0;
        var wholeWindows = new List<BlendNativeHierarchyWindow>();
        var probes = new List<BlendNativeHierarchyWindow>();
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(pose, 0, .75f, token);

        var result = owner.AnalyzeRefined((index, first, last, window) =>
        {
            CheckSource(evaluator, window);
            if (index is null)
            {
                return true;
            }

            if (first == 0 && last == 1)
            {
                wholeWindows.Add(window);
                return false;
            }

            if (first == .5f && last == 1)
            {
                return false;
            }

            if (first == .75f && last == .75f)
            {
                probes.Add(window);
                if (attempts == 1)
                {
                    Assert.True(Outside(window.Hierarchy[0].DestinationRuntimeWorld, pose.WorldMatrices.Span[0]));
                    return false;
                }

                Contains(window.Hierarchy[0].DestinationRuntimeWorld, pose.WorldMatrices.Span[0]);
            }

            return true;
        }, index =>
        {
            if (index == 0)
            {
                attempts++;
            }
        }, token);

        Assert.Equal(2, attempts);
        Assert.Equal(2, wholeWindows.Count);
        Assert.Same(wholeWindows[0].SourcePose, wholeWindows[1].SourcePose);
        Assert.NotSame(wholeWindows[0].Hierarchy, wholeWindows[1].Hierarchy);
        Assert.Equal(2, probes.Count);
        Assert.NotSame(probes[0].SourcePose, probes[1].SourcePose);
        Assert.NotSame(probes[0].Hierarchy, probes[1].Hierarchy);
        Assert.Equal(1, preparation.NativeRevision);
        Assert.Equal(3, result.AcceptedWindowCount);
        Assert.Contains(.75f, preparation.GetGranny2(curve, token).Samples.Times);
        result.RequireCurrentPreparation(preparation);

        // A later analysis on the same owner starts with no retained phase entry.
        owner.AnalyzeRefined((index, _, _, window) =>
        {
            if (index == 0)
            {
                Assert.NotSame(wholeWindows[0].SourcePose, window.SourcePose);
            }

            return true;
        }, static _ => { }, token);
    }

    /// <summary>Useful native keys are applied before an expensive sibling can consume the remaining scene allowance.</summary>
    [Fact]
    [SuppressMessage("Sonar", "S1244",
        Justification =
            "Exact dyadic endpoints select the missing key and the sibling whose callback charges actual work.")]
    public void PendingNativeKeyRestartsBeforeExpensiveSiblingTraversalExhaustsWork()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document();
        var (owner, evaluator, preparation) = Prepare(source);
        var curve = Assert.Single(BlendAnimationCurves.Enumerate(source.Animations[0]));
        var original = preparation.GetGranny2(curve, token);
        Assert.DoesNotContain(.375f, original.Samples.Times);
        var attempts = 0;
        var expensiveWindows = 0;
        var discardedWindows = 0;
        long workBeforeRetry = 0;
        var covering = new Dictionary<int, List<BlendNativeHierarchyWindow>>();

        var result = owner.AnalyzeRefined((index, first, last, window) =>
        {
            if (index == 0 && attempts == 1)
            {
                if (first == .375f && last == .375f)
                {
                    return false;
                }

                if (first != last)
                {
                    if (first >= .5f)
                    {
                        // Without a bounded deferral, the same sibling keeps subdividing until this charge refuses.
                        owner.ChargeWork(65_536);
                        expensiveWindows++;
                    }

                    if (first != 0 || last != .25f)
                    {
                        return false;
                    }
                }
            }
            else if (index == 0 && (double)last - first > .125)
            {
                return false;
            }

            if (index is null || first != last)
            {
                covering[index ?? -1].Add(window);
            }

            return true;
        }, index =>
        {
            if (index == 0)
            {
                attempts++;
                if (attempts == 2)
                {
                    discardedWindows = covering[0].Count;
                    workBeforeRetry = owner.WorkItems;
                    Assert.Equal(1, preparation.NativeRevision);
                    Assert.Contains(.375f, preparation.GetGranny2(curve, token).Samples.Times);
                }
            }

            covering[index ?? -1] = [];
        }, token);

        Assert.Equal(2, attempts);
        Assert.Equal(1, expensiveWindows);
        Assert.Equal(1, discardedWindows);
        Assert.InRange(workBeforeRetry, 65_536, MaximumWork - 1);
        Assert.InRange(owner.WorkItems, workBeforeRetry + 1, MaximumWork - 1);
        Assert.Equal(1, result.NativeRevision);
        Assert.Equal(2, result.PhaseCount);
        Assert.Equal(13, result.AcceptedWindowCount);
        var finalWindows = covering[0].OrderBy(static window => window.SourcePose.StartSeconds).ToArray();
        Assert.Equal(12, finalWindows.Length);
        Assert.Equal(0, finalWindows[0].SourcePose.StartSeconds);
        Assert.Equal(1, finalWindows[^1].SourcePose.StopSeconds);
        for (var index = 1; index < finalWindows.Length; index++)
        {
            Assert.Equal(finalWindows[index - 1].SourcePose.StopSeconds, finalWindows[index].SourcePose.StartSeconds);
        }

        var maxima = new double[source.Nodes.Count];
        foreach (var window in covering.Values.SelectMany(static windows => windows))
        {
            Include(maxima, window);
        }

        Assert.Equal(maxima, result.MaximumAbsoluteComponentErrors);

        var refined = preparation.GetGranny2(curve, token);
        Assert.NotSame(original, refined);
        Assert.All(original.Samples.Times, seconds => Assert.Contains(seconds, refined.Samples.Times));
        var emitted = BlendAnimationCurves.LowerNative(curve, token, preparation);
        Assert.Same(refined.Destination.Times, emitted.Times);
        Assert.Same(refined.Destination.Values, emitted.Values);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(pose, 0, .375f, token);
        Contains(refined.Destination.Enclose(.375f, .375f, token), pose.WorldMatrices.Span[0]);
        result.RequireCurrentPreparation(preparation);
    }

    /// <summary>A large collection of cheap sibling failures restarts at sixty-four keys without waiting for all siblings.</summary>
    [Fact]
    [SuppressMessage("Sonar", "S1244",
        Justification =
            "Exact dyadic singleton keys distinguish internal subdivision points from failed leaf midpoints.")]
    public void PendingNativeKeysRestartAtBoundedSiblingBatch()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document();
        var (owner, _, preparation) = Prepare(source);
        var curve = Assert.Single(BlendAnimationCurves.Enumerate(source.Animations[0]));
        var original = preparation.GetGranny2(curve, token);
        var attempts = 0;
        var requested = new List<float>();
        long firstRequestedAtWork = 0;
        long lastRequestedAtWork = 0;
        var result = owner.AnalyzeRefined((index, first, last, _) =>
        {
            if (index is null || attempts > 1)
            {
                return true;
            }

            if (first != last)
            {
                return false;
            }

            if (((int)(first * 256) & 1) == 0)
            {
                return true;
            }

            if (requested.Count == 0)
            {
                firstRequestedAtWork = owner.WorkItems;
            }

            requested.Add(first);
            lastRequestedAtWork = owner.WorkItems;
            return false;
        }, index =>
        {
            if (index == 0)
            {
                attempts++;
            }
        }, token);

        Assert.Equal(2, attempts);
        Assert.Equal(64, requested.Count);
        Assert.InRange(lastRequestedAtWork - firstRequestedAtWork, 1, 16_383);
        Assert.Equal(Enumerable.Range(0, 64).Select(static index => (2 * index + 1) / 256f), requested);
        Assert.Equal(1, result.NativeRevision);
        Assert.Equal(2, result.PhaseCount);
        Assert.Equal(2, result.AcceptedWindowCount);
        var refined = preparation.GetGranny2(curve, token);
        Assert.Equal(original.Samples.Times.Count + 64, refined.Samples.Times.Count);
        Assert.All(requested, seconds => Assert.Contains(seconds, refined.Samples.Times));
        Assert.DoesNotContain(129f / 256f, refined.Samples.Times);
        var emitted = BlendAnimationCurves.LowerNative(curve, token, preparation);
        Assert.Same(refined.Destination.Times, emitted.Times);
        Assert.Same(refined.Destination.Values, emitted.Values);
        result.RequireCurrentPreparation(preparation);
    }

    /// <summary>A failed interior native sample restarts its complete original clip and discards provisional covering windows.</summary>
    [Fact]
    [SuppressMessage("Sonar", "S1244",
        Justification =
            "Exact stored Float32 keys identify singleton probes and the deterministic dyadic subdivision windows.")]
    public void NativeRefinementRestartsCompleteClipAndRetainsExactPackageKeys()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document(true);
        var (owner, evaluator, preparation) = Prepare(source);
        var curve = Assert.Single(BlendAnimationCurves.Enumerate(source.Animations[0]));
        var original = preparation.GetGranny2(curve, token);
        Assert.DoesNotContain(.75f, original.Samples.Times);
        var attempts = new List<int?>();
        var covering = new Dictionary<int, List<BlendNativeHierarchyWindow>>();
        var clipAttempt = 0;
        var discarded = new double[source.Nodes.Count];
        var originalTrack = curve.MatrixTrack;
        var raw = originalTrack!.Granny2Srt!;
        var originalControls = raw.Rotation!.ControlPoints.ToArray();
        var failedProbe = false;

        var result = owner.AnalyzeRefined((index, first, last, window) =>
        {
            CheckSource(evaluator, window);
            if (index == 0)
            {
                if (clipAttempt == 1)
                {
                    if (first == .75f && last == .75f)
                    {
                        failedProbe = true;
                        var pose = evaluator.CreateWorkspace(0, token);
                        evaluator.EvaluateClip(pose, 0, .75f, token);
                        var before = original.Destination.Enclose(.75f, .75f, token);
                        Assert.True(Outside(before, pose.WorldMatrices.Span[0]));
                        return false;
                    }

                    if (first != last && (first != 0 || last != .5f))
                    {
                        return false;
                    }
                }
                else if ((double)last - first > .125)
                {
                    return false;
                }
            }
            else if (index == 2 && (double)last - first > .125)
            {
                return false;
            }

            // Singleton midpoint probes are diagnostics, not covering windows or aggregate evidence.
            if (first != last || index is null || source.Animations[index.Value].DurationSeconds == 0)
            {
                covering[index ?? -1].Add(window);
                if (index == 0 && clipAttempt == 1)
                {
                    Include(discarded, window);
                }
            }

            return true;
        }, index =>
        {
            attempts.Add(index);
            covering[index ?? -1] = [];
            if (index == 0)
            {
                clipAttempt++;
            }
        }, token);

        Assert.True(failedProbe);
        Assert.Equal(AttemptIndices, attempts);
        Assert.Equal(2, clipAttempt);
        Assert.Equal(5, result.PhaseCount);
        Assert.Equal(covering.Values.Sum(static windows => windows.Count), result.AcceptedWindowCount);
        Assert.Equal(10, covering[0].Count);
        var finalClip = covering[0].OrderBy(static window => window.SourcePose.StartSeconds).ToArray();
        Assert.Equal(0, finalClip[0].SourcePose.StartSeconds);
        Assert.Equal(1, finalClip[^1].SourcePose.StopSeconds);
        for (var index = 1; index < finalClip.Length; index++)
        {
            Assert.Equal(finalClip[index - 1].SourcePose.StopSeconds, finalClip[index].SourcePose.StartSeconds);
        }

        var maxima = new double[source.Nodes.Count];
        foreach (var window in covering.Values.SelectMany(static windows => windows))
        {
            Include(maxima, window);
        }

        Assert.Equal(maxima, result.MaximumAbsoluteComponentErrors);
        Assert.Contains(Enumerable.Range(0, discarded.Length), node => discarded[node] > maxima[node]);
        Assert.All(source.Animations, static clip => Assert.Equal("same", clip.Name));
        Assert.Equal(Assert.Single(covering[-1]).SourcePose.WorldMatrices[1].Components,
            Assert.Single(covering[1]).SourcePose.WorldMatrices[1].Components);
        Assert.Equal(0, Assert.Single(covering[3]).SourcePose.StopSeconds);

        var refined = preparation.GetGranny2(curve, token);
        Assert.NotSame(original, refined);
        Assert.Contains(.75f, refined.Samples.Times);
        Assert.All(original.Samples.Times, seconds => Assert.Contains(seconds, refined.Samples.Times));
        Assert.Same(source.Animations[0], refined.Samples.Clip);
        Assert.Same(originalTrack, refined.Samples.Track);
        Assert.Equal(originalControls, raw.Rotation.ControlPoints);
        Assert.Equal(SourceTimes, raw.Rotation.Times);
        var native = BlendAnimationCurves.LowerNative(curve, token, preparation);
        Assert.Same(refined.Destination.Times, native.Times);
        Assert.Same(refined.Destination.Values, native.Values);
        var sample = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(sample, 0, .75f, token);
        Contains(refined.Destination.Enclose(.75f, .75f, token), sample.WorldMatrices.Span[0]);

        var differentClock = Assert.Single(BlendAnimationCurves.Enumerate(source.Animations[2]));
        var separate = preparation.GetGranny2(differentClock, token);
        Assert.Same(originalTrack, separate.Samples.Track);
        Assert.Same(source.Animations[2], separate.Samples.Clip);
        Assert.DoesNotContain(.75f, separate.Samples.Times);
        Assert.NotEqual(refined.Samples.Values[0], separate.Samples.Values[0]);
        Assert.Equal(preparation.NativeRevision, result.NativeRevision);
        result.RequireCurrentPreparation(preparation);
    }

    /// <summary>
    ///     Refining a later alias of an original clip rebuilds earlier evidence against the same final retained
    ///     candidate.
    /// </summary>
    [Fact]
    [SuppressMessage("Sonar", "S1244",
        Justification =
            "Exact stored Float32 endpoints identify singleton probes and the missing .75-second native key.")]
    public void LaterAliasedClipRefinementRebuildsTheCompletePhaseAggregate()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document(duplicateReference: true);
        var originalClip = source.Animations[0];
        Assert.Same(originalClip, source.Animations[1]);
        var (owner, evaluator, preparation) = Prepare(source);
        var firstCurve = Assert.Single(BlendAnimationCurves.Enumerate(originalClip));
        var secondCurve = Assert.Single(BlendAnimationCurves.Enumerate(source.Animations[1]));
        var original = preparation.GetGranny2(firstCurve, token);
        Assert.Same(original, preparation.GetGranny2(secondCurve, token));
        Assert.DoesNotContain(.75f, original.Samples.Times);
        var attempts = new List<int?>();
        var firstClipRevisions = new List<long>();
        var covering = new Dictionary<int, List<BlendNativeHierarchyWindow>>();
        var discarded = new double[source.Nodes.Count];
        var failedProbe = false;

        var result = owner.AnalyzeRefined((index, first, last, window) =>
        {
            Assert.Equal(index, window.SourcePose.AnimationIndex);
            CheckSource(evaluator, window);
            if (index == 1 && preparation.NativeRevision == 0)
            {
                if (first.Equals(.75f) && last.Equals(.75f))
                {
                    failedProbe = true;
                    return false;
                }

                if (!first.Equals(last) && (!first.Equals(0f) || !last.Equals(.5f)))
                {
                    return false;
                }
            }
            else if (index is not null && preparation.NativeRevision != 0 && (double)last - first > .125)
            {
                return false;
            }

            if (index is null || !first.Equals(last))
            {
                covering[index ?? -1].Add(window);
                if (index == 0 && preparation.NativeRevision == 0)
                {
                    Include(discarded, window);
                }
            }

            return true;
        }, index =>
        {
            attempts.Add(index);
            covering[index ?? -1] = [];
            if (index == 0)
            {
                firstClipRevisions.Add(preparation.NativeRevision);
            }
        }, token);

        Assert.True(failedProbe);
        Assert.Equal(AliasedAttemptIndices, attempts);
        Assert.Collection(firstClipRevisions, revision => Assert.Equal(0, revision),
            revision => Assert.Equal(1, revision));
        Assert.Equal(3, result.PhaseCount);
        Assert.Single(covering[-1]);
        Assert.Equal(10, covering[0].Count);
        Assert.Equal(10, covering[1].Count);
        Assert.Equal(21, result.AcceptedWindowCount);
        var maxima = new double[source.Nodes.Count];
        foreach (var window in covering.Values.SelectMany(static windows => windows))
        {
            Include(maxima, window);
        }

        Assert.Equal(maxima, result.MaximumAbsoluteComponentErrors);
        Assert.Contains(Enumerable.Range(0, discarded.Length), node => discarded[node] > maxima[node]);
        var final = preparation.GetGranny2(firstCurve, token);
        Assert.NotSame(original, final);
        Assert.Same(final, preparation.GetGranny2(secondCurve, token));
        Assert.Contains(.75f, final.Samples.Times);
        Assert.Same(originalClip, source.Animations[0]);
        Assert.Same(originalClip, source.Animations[1]);
        Assert.Equal(1, result.NativeRevision);
        result.RequireCurrentPreparation(preparation);
    }

    /// <summary>A result is tied to its exact candidate owner and becomes stale only after successful key refinement.</summary>
    [Fact]
    public void CompletedResultRejectsForeignAndLaterRefinedPreparation()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document();
        var (owner, _, preparation) = Prepare(source);
        var curve = Assert.Single(BlendAnimationCurves.Enumerate(source.Animations[0]));
        var result = owner.AnalyzeRefined(static (_, _, _, _) => true, static _ => { }, token);
        Assert.Equal(preparation.NativeRevision, result.NativeRevision);
        result.RequireCurrentPreparation(preparation);
        Assert.Throws<ArgumentException>(() => result.RequireCurrentPreparation(new BlendGrannySrtPreparation()));

        var original = preparation.GetGranny2(curve, token);
        Assert.Same(original, preparation.RefineGranny2(curve, original.Samples.Times, token));
        result.RequireCurrentPreparation(preparation);
        var refined = preparation.RefineGranny2(curve, FirstRefinement, token);
        Assert.Contains(.75f, refined.Samples.Times);
        Assert.True(preparation.NativeRevision > result.NativeRevision);
        Assert.Throws<InvalidOperationException>(() => result.RequireCurrentPreparation(preparation));
        var current = owner.AnalyzeRefined(static (_, _, _, _) => true, static _ => { }, token);
        current.RequireCurrentPreparation(preparation);
        preparation.RefineGranny2(curve, LaterRefinement, token);
        Assert.Throws<InvalidOperationException>(() => current.RequireCurrentPreparation(preparation));
    }

    /// <summary>Rejecting the same exact source key after a retry refuses without endlessly replacing identical controls.</summary>
    [Fact]
    [SuppressMessage("Sonar", "S1244",
        Justification = "Identical stored Float32 endpoints define an exact singleton probe.")]
    public void ExistingNativeKeyRefusalStopsAfterOneCompleteRetry()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document();
        var (owner, _, preparation) = Prepare(source);
        var curve = Assert.Single(BlendAnimationCurves.Enumerate(source.Animations[0]));
        var attempts = 0;
        var singletonCalls = 0;
        BlendNativeHierarchyResult? published = null;
        var failure = Assert.Throws<NotSupportedException>(() => published = owner.AnalyzeRefined(
            (index, first, last, _) =>
            {
                if (index is null)
                {
                    return true;
                }

                if (first == last)
                {
                    singletonCalls++;
                    Assert.Equal(.5f, first);
                }

                return false;
            }, index =>
            {
                if (index == 0)
                {
                    attempts++;
                }
            }, token));

        Assert.Null(published);
        Assert.Equal(2, attempts);
        Assert.Equal(2, singletonCalls);
        Assert.Equal(1, preparation.NativeRevision);
        Assert.Contains(.5f, preparation.GetGranny2(curve, token).Samples.Times);
        Assert.Equal(0, Assert.IsType<int>(failure.Data[BlendNativeHierarchyPreparation.RefinementPhaseDataKey]));
        Assert.Equal(BitConverter.SingleToInt32Bits(.5f),
            Assert.IsType<int>(failure.Data[BlendNativeHierarchyPreparation.RefinementTimeBitsDataKey]));
        Assert.True(owner.WorkItems > 0);
    }

    /// <summary>True rest and an absent-track phase cannot fabricate native controls to satisfy an independent refusal.</summary>
    /// <param name="rejectRest">Selects the independent rest phase instead of the later absent-track clip.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RestAndAbsentTrackRefusalsCannotInventNativeCandidates(bool rejectRest)
    {
        var token = TestContext.Current.CancellationToken;
        var (owner, _, preparation) = Prepare(Document(true));
        var attempts = new List<int?>();
        BlendNativeHierarchyResult? published = null;
        Assert.Throws<NotSupportedException>(() => published = owner.AnalyzeRefined(
            (index, _, _, _) => rejectRest ? index is not null : index != 1, attempts.Add, token));
        Assert.Null(published);
        Assert.Equal(0, preparation.NativeRevision);
        Assert.Equal(rejectRest ? 1 : 3, attempts.Count);
        Assert.Equal(rejectRest ? null : 1, attempts[^1]);
    }

    /// <summary>Caller exceptions at a diagnostic probe retain identity and cannot become native refinement requests.</summary>
    /// <param name="failureKind">An ordinary, arithmetic or unsupported-policy callback failure.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [SuppressMessage("Sonar", "S1244",
        Justification = "Identical stored Float32 endpoints define the exact singleton where the caller must fail.")]
    public void CallbackFailuresPublishNothingAndPreserveSpentWork(int failureKind)
    {
        var token = TestContext.Current.CancellationToken;
        var (owner, _, preparation) = Prepare(Document());
        Exception failure = failureKind switch
        {
            0 => new InvalidDataException("Independent evidence is unavailable."),
            1 => new ArithmeticException("The caller's arithmetic failed."),
            _ => new NotSupportedException("The caller's policy refused.")
        };
        var attempts = 0;
        BlendNativeHierarchyResult? published = null;
        Assert.Same(failure, Record.Exception(() => published = owner.AnalyzeRefined((index, first, last, _) =>
        {
            if (index is null)
            {
                return true;
            }

            return first == last ? throw failure : false;
        }, index =>
        {
            if (index == 0)
            {
                attempts++;
            }
        }, token)));
        Assert.Null(published);
        Assert.Equal(1, attempts);
        Assert.Equal(0, preparation.NativeRevision);
        var failedWork = owner.WorkItems;
        Assert.True(failedWork > 0);
        published = owner.AnalyzeRefined(static (_, _, _, _) => true, static _ => { }, token);
        Assert.Equal(2, published.PhaseCount);
        Assert.True(owner.WorkItems > failedWork);
    }

    /// <summary>Cancellation in either caller hook prevents publication and does not disable subsequent analysis.</summary>
    /// <param name="cancelAtBegin">Cancels at phase initialization instead of the first native callback.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CancellationInCallerHooksPublishesNothing(bool cancelAtBegin)
    {
        var token = TestContext.Current.CancellationToken;
        var (owner, _, preparation) = Prepare(Document());
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
        BlendNativeHierarchyResult? published = null;
        var exception = Assert.Throws<OperationCanceledException>(() => published = owner.AnalyzeRefined(
            (index, _, _, _) =>
            {
                if (!cancelAtBegin && index == 0)
                {
                    cancellation.Cancel();
                }

                return true;
            }, index =>
            {
                if (cancelAtBegin && index == 0)
                {
                    cancellation.Cancel();
                }
            }, cancellation.Token));
        Assert.Equal(cancellation.Token, exception.CancellationToken);
        Assert.Null(published);
        Assert.Equal(0, preparation.NativeRevision);
        var canceledWork = owner.WorkItems;
        published = owner.AnalyzeRefined(static (_, _, _, _) => true, static _ => { }, token);
        Assert.Equal(2, published.PhaseCount);
        Assert.True(owner.WorkItems > canceledWork);
    }

    /// <summary>A failed phase-reset hook propagates unchanged and leaves its persistent owner usable.</summary>
    [Fact]
    public void BeginPhaseFailureDoesNotPublishOrRetry()
    {
        var token = TestContext.Current.CancellationToken;
        var (owner, _, preparation) = Prepare(Document());
        var failure = new InvalidDataException("Cannot reset provisional caller evidence.");
        var attempts = 0;
        BlendNativeHierarchyResult? published = null;
        Assert.Same(failure, Record.Exception(() => published = owner.AnalyzeRefined(
            static (_, _, _, _) => true, index =>
            {
                attempts++;
                if (index == 0)
                {
                    throw failure;
                }
            }, token)));
        Assert.Null(published);
        Assert.Equal(2, attempts);
        Assert.Equal(0, preparation.NativeRevision);
        var failedWork = owner.WorkItems;
        published = owner.AnalyzeRefined(static (_, _, _, _) => true, static _ => { }, token);
        Assert.Equal(2, published.PhaseCount);
        Assert.True(owner.WorkItems > failedWork);
    }

    /// <summary>A shared work refusal during native refinement is terminal and cannot be reset by a fresh analysis call.</summary>
    [Fact]
    [SuppressMessage("Sonar", "S1244",
        Justification =
            "Identical stored Float32 endpoints identify the exact singleton where the persistent work budget is exhausted.")]
    public void NativeRefinementWorkFailureRetainsCandidateAndExhaustedBudget()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document();
        var (owner, _, preparation) = Prepare(source);
        var curve = Assert.Single(BlendAnimationCurves.Enumerate(source.Animations[0]));
        var original = preparation.GetGranny2(curve, token);
        var attempts = 0;
        BlendNativeHierarchyResult? published = null;
        var failure = Assert.Throws<NotSupportedException>(() => published = owner.AnalyzeRefined(
            (index, first, last, _) =>
            {
                if (index is null)
                {
                    return true;
                }

                if (first == last)
                {
                    owner.ChargeWork(checked((int)(MaximumWork - owner.WorkItems)));
                }

                return false;
            }, index =>
            {
                if (index == 0)
                {
                    attempts++;
                }
            }, token));

        Assert.True(SceneBoundResourceFailure.IsResourceFailure(failure));
        Assert.Null(published);
        Assert.Equal(1, attempts);
        Assert.Equal(MaximumWork, owner.WorkItems);
        Assert.Equal(0, preparation.NativeRevision);
        Assert.Same(original, preparation.GetGranny2(curve, token));
        Assert.Throws<NotSupportedException>(() => published = owner.AnalyzeRefined(
            static (_, _, _, _) => true, static _ => { }, token));
        Assert.Null(published);
        Assert.Equal(MaximumWork, owner.WorkItems);
    }

    /// <summary>Creates one persistent coordinator and an independently reusable source evaluator.</summary>
    /// <param name="source">The original immutable clip and hierarchy owner.</param>
    /// <returns>The coordinator, evaluator and exact package preparation cache.</returns>
    private static (BlendNativeHierarchyPreparation Owner, ScenePoseEvaluator Evaluator, BlendGrannySrtPreparation
        Preparation)
        Prepare(ModelDocument source)
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(source, token);
        var layout = BlendNativeHierarchyLayout.Create(source, RootNode, token);
        var preparation = new BlendGrannySrtPreparation();
        return (BlendNativeHierarchyPreparation.Create(evaluator, layout, preparation, 1, token), evaluator,
            preparation);
    }

    /// <summary>
    ///     Creates a nonlinear native rotation with a real descendant and optionally distinct duplicate-named clip
    ///     contexts.
    /// </summary>
    /// <param name="includeOtherClips">Adds absent-track, different-clock and zero-duration original clips.</param>
    /// <param name="duplicateReference">Uses the exact active clip twice at distinct original indices instead of other clips.</param>
    /// <returns>A source-only hierarchy whose native matrix interpolation differs at interior times.</returns>
    private static ModelDocument Document(bool includeOtherClips = false, bool duplicateReference = false)
    {
        var token = TestContext.Current.CancellationToken;
        var native = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, null,
            new SceneGrannyCurve(1, 4, SourceTimes, SourceRotations), null,
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, token);
        var track = new SceneMatrixTrack(0, native);
        var active = new SceneAnimation("same", [], matrixTracks: [track], durationSeconds: 1);
        SceneAnimation[] clips = includeOtherClips
            ?
            [
                active,
                new SceneAnimation("same", [], durationSeconds: 1, events: [new SceneAnimationEvent(0, "marker")]),
                new SceneAnimation("same", [], matrixTracks: [track], durationSeconds: 1,
                    clock: new SceneAnimationClock(1, 1, 0, 2, SceneAnimationCycle.Clamp)),
                new SceneAnimation("same", [], matrixTracks: [track], durationSeconds: 0)
            ]
            : [active];
        if (duplicateReference)
        {
            clips = [active, active];
        }

        return new ModelDocument("fixture", "native clip refinement", [new SceneDefinition("scene", [0])],
        [
            new SceneNode("same", new SceneGranny2Frame(SceneGrannySrt.Identity,
                SceneGranny2TransformComponents.None, SceneGranny2Precision.Pc24), [1]),
            new SceneNode("same", new SceneTrs(new Vector3(3, 5, 7), Quaternion.Identity, Vector3.One))
        ], [], animations: clips);
    }

    /// <summary>Checks source endpoints and midpoint against original evaluation and destination comparison references.</summary>
    /// <param name="evaluator">The unchanged source evaluator.</param>
    /// <param name="window">The callback's complete hierarchy comparison.</param>
    private static void CheckSource(ScenePoseEvaluator evaluator, BlendNativeHierarchyWindow window)
    {
        var token = TestContext.Current.CancellationToken;
        Assert.Same(evaluator.Document, window.SourcePose.Document);
        var pose = evaluator.CreateWorkspace(0, token);
        for (var sample = 0; sample <= 2; sample++)
        {
            var first = window.SourcePose.StartSeconds;
            var last = window.SourcePose.StopSeconds;
            var seconds = (float)(first + ((double)last - first) * sample / 2);
            if (window.SourcePose.AnimationIndex is { } clip)
            {
                evaluator.EvaluateClip(pose, clip, seconds, token);
            }
            else
            {
                evaluator.EvaluateRest(pose, token);
            }

            for (var node = 0; node < evaluator.Document.Nodes.Count; node++)
            {
                Contains(window.SourcePose.LocalMatrices[node], pose.LocalMatrices.Span[node]);
                Contains(window.SourcePose.WorldMatrices[node], pose.WorldMatrices.Span[node]);
                Contains(window.Hierarchy[node].ReferenceWorld, pose.WorldMatrices.Span[node]);
            }
        }
    }

    /// <summary>Accumulates independently accepted covering-window maxima in original-node order.</summary>
    /// <param name="maxima">The caller-owned provisional aggregate.</param>
    /// <param name="window">One accepted covering window.</param>
    private static void Include(double[] maxima, BlendNativeHierarchyWindow window)
    {
        for (var node = 0; node < maxima.Length; node++)
        {
            maxima[node] = Math.Max(maxima[node], window.Hierarchy[node].MaximumAbsoluteComponentError);
        }
    }

    /// <summary>Finds an actual source lane excluded by the initial destination-only candidate.</summary>
    /// <param name="bounds">The independently prepared destination bounds.</param>
    /// <param name="actual">The original source matrix at the same stored time.</param>
    /// <returns>Whether at least one original matrix lane falls outside the destination image.</returns>
    private static bool Outside(SceneAffineMatrixEnvelope bounds, Matrix4x4 actual)
    {
        for (var lane = 0; lane < 16; lane++)
        {
            var component = bounds.Components[lane];
            if (actual[lane / 4, lane % 4] < component.Low || actual[lane / 4, lane % 4] > component.High)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Checks every actual stored matrix lane against its independently constructed enclosure.</summary>
    /// <param name="bounds">A complete source, reference or destination enclosure.</param>
    /// <param name="actual">The exact original source matrix.</param>
    private static void Contains(SceneAffineMatrixEnvelope bounds, Matrix4x4 actual)
    {
        for (var lane = 0; lane < 16; lane++)
        {
            var component = bounds.Components[lane];
            Assert.InRange(actual[lane / 4, lane % 4], component.Low, component.High);
        }
    }
}
