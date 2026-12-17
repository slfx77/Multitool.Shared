// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks complete stored native-chain images, exact boundary ownership, and optional work admission.</summary>
public sealed class SceneGranny2HierarchyImagesTests
{
    private static readonly int[] TargetJoint = [0];

    /// <summary>All final-frame combinations survive complete native composition before the palette image is narrowed.</summary>
    [Fact]
    public void CompleteTwoNodeChainContainsEveryActualTupleAndNarrows()
    {
        var pose = Create(SceneGranny2Precision.Pc53, (SceneGranny2TransformComponents)7);
        var original = pose.SkinMatrices[1][0];
        var calls = new List<int>();
        var result = SceneGranny2HierarchyImages.TryContract(pose, 1, 0, work =>
            {
                calls.Add(work);
                return true;
            },
            TestContext.Current.CancellationToken);
        Assert.Equal(48, Assert.Single(calls));
        Assert.NotSame(original, result);
        Assert.Contains(Enumerable.Range(0, 16), lane => result.Components[lane].Low > original.Components[lane].Low ||
                                                         result.Components[lane].High < original.Components[lane].High);
        var count = 0;
        foreach (var actual in ActualPalettes(pose))
        {
            AssertContains(actual, result);
            count++;
        }

        Assert.Equal(16, count);
        AssertSubset(original, result);
        Assert.Same(original, pose.SkinMatrices[1][0]);
    }

    /// <summary>
    ///     A tight Pc24 SSE image retains its owner only when independent complete tuple enumeration proves no narrower
    ///     hull.
    /// </summary>
    [Fact]
    public void TightSseChainRetainsOriginalWithoutOmittingAnyTuple()
    {
        var pose = Create(SceneGranny2Precision.Pc24, (SceneGranny2TransformComponents)3);
        var original = pose.SkinMatrices[1][0];
        var calls = new List<int>();
        var result = SceneGranny2HierarchyImages.TryContract(pose, 1, 0, work =>
            {
                calls.Add(work);
                return true;
            },
            TestContext.Current.CancellationToken);
        Assert.Equal(48, Assert.Single(calls));
        Assert.Same(original, result);
        var low = Enumerable.Repeat(double.PositiveInfinity, 16).ToArray();
        var high = Enumerable.Repeat(double.NegativeInfinity, 16).ToArray();
        var count = 0;
        foreach (var actual in ActualPalettes(pose))
        {
            AssertContains(actual, original);
            var exact = SceneAffineMatrixEnvelope.FromMatrix(actual);
            for (var lane = 0; lane < 16; lane++)
            {
                low[lane] = Math.Min(low[lane], exact.Components[lane].Low);
                high[lane] = Math.Max(high[lane], exact.Components[lane].High);
            }

            count++;
        }

        Assert.Equal(16, count);
        for (var lane = 0; lane < 16; lane++)
        {
            Assert.Equal(original.Components[lane].Low, low[lane]);
            Assert.Equal(original.Components[lane].High, high[lane]);
        }
    }

    /// <summary>
    ///     Identity-bind skins skip inverse products while native zero, translation, rotation, and scale dispatch stay
    ///     applicable.
    /// </summary>
    [Fact]
    public void JointLocalIdentityRetainsNativeFlagsWithoutInventingAnInverseBind()
    {
        foreach (var flags in new[]
                 {
                     SceneGranny2TransformComponents.None, SceneGranny2TransformComponents.Translation,
                     SceneGranny2TransformComponents.Rotation, SceneGranny2TransformComponents.ScaleShear
                 })
        {
            var pose = Create(SceneGranny2Precision.Pc24, flags, SceneSkinBindMode.JointLocalIdentity);
            Assert.Empty(pose.Document.Skins[1].InverseBindMatrices);
            var result =
                SceneGranny2HierarchyImages.TryContract(pose, 1, 0, _ => true, TestContext.Current.CancellationToken);
            foreach (var actual in ActualPalettes(pose))
            {
                AssertContains(actual, result);
            }

            AssertSubset(pose.SkinMatrices[1][0], result);
        }
    }

    /// <summary>
    ///     An exact rigid palette world is as usable a boundary as an ordinary exact world; varying boundaries are
    ///     refused.
    /// </summary>
    /// <param name="rigid">Selects an actual rigid-skin boundary instead of an ordinary parent.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExactBoundariesAreAcceptedAndNonsingletonBoundariesRetainOriginal(bool rigid)
    {
        var pose = Create(SceneGranny2Precision.Pc53, (SceneGranny2TransformComponents)3, rigid: rigid);
        var admitted =
            SceneGranny2HierarchyImages.TryContract(pose, 1, 0, _ => true, TestContext.Current.CancellationToken);
        foreach (var actual in ActualPalettes(pose))
        {
            AssertContains(actual, admitted);
        }

        var worlds = pose.WorldMatrices.ToArray();
        var boundary = worlds[1].Components.ToArray();
        boundary[12] = Bound.FromBounds(boundary[12].Low - 1, boundary[12].High + 1);
        worlds[1] = new SceneAffineMatrixEnvelope(boundary);
        var unsupported = Copy(pose, worlds: worlds);
        var charges = 0;
        Assert.Same(unsupported.SkinMatrices[1][0], SceneGranny2HierarchyImages.TryContract(unsupported, 1, 0,
            _ =>
            {
                charges++;
                return true;
            }, TestContext.Current.CancellationToken));
        Assert.Equal(0, charges);
    }

    /// <summary>Over-budget and nonstored optional frame domains cannot consume work or replace completed palette evidence.</summary>
    [Fact]
    public void TupleCapAndNonstoredLanesRetainOriginalWithoutCharging()
    {
        var overCap = Create(SceneGranny2Precision.Pc24, (SceneGranny2TransformComponents)3, quaternionValues: 33);
        var ordinary = Create(SceneGranny2Precision.Pc24, (SceneGranny2TransformComponents)3);
        var frames = ordinary.NativeFrames.ToArray();
        var lanes = frames[2]!.Lanes.ToArray();
        lanes[3] = Bound.Exact(Math.BitIncrement(lanes[3].Low));
        frames[2] = new SceneGranny2FrameBounds(lanes, frames[2]!.Components, frames[2]!.Precision);
        foreach (var pose in new[] { overCap, Copy(ordinary, frames) })
        {
            var charges = 0;
            Assert.Same(pose.SkinMatrices[1][0], SceneGranny2HierarchyImages.TryContract(pose, 1, 0,
                _ =>
                {
                    charges++;
                    return true;
                }, TestContext.Current.CancellationToken));
            Assert.Equal(0, charges);
        }

        Assert.Equal(256, SceneTrsNormalizedRotationMatrixImages.MaximumTuples);
    }

    /// <summary>A refused caller budget retains the original owner, and caller exceptions cannot become arithmetic fallback.</summary>
    [Fact]
    public void WorkAdmissionIsOnceAndItsFailuresPropagate()
    {
        var pose = Create(SceneGranny2Precision.Pc24, (SceneGranny2TransformComponents)3);
        var charges = new List<int>();
        Assert.Same(pose.SkinMatrices[1][0], SceneGranny2HierarchyImages.TryContract(pose, 1, 0,
            work =>
            {
                charges.Add(work);
                return false;
            }, TestContext.Current.CancellationToken));
        Assert.Equal(48, Assert.Single(charges));
        var refusal = new NotSupportedException("The caller's persistent work budget refused admission.");
        Assert.Same(refusal, Assert.Throws<NotSupportedException>(() => SceneGranny2HierarchyImages.TryContract(
            pose, 1, 0, _ => throw refusal, TestContext.Current.CancellationToken)));
    }

    /// <summary>Cancellation before admission or immediately after charging never publishes a replacement palette.</summary>
    [Fact]
    public void CancellationBeforeAndAfterAdmissionLeavesOwnersUntouched()
    {
        var pose = Create(SceneGranny2Precision.Pc24, (SceneGranny2TransformComponents)3);
        var original = pose.SkinMatrices[1][0];
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Equal(canceled.Token, Assert.Throws<OperationCanceledException>(() =>
            SceneGranny2HierarchyImages.TryContract(pose, 1, 0,
                _ => throw new InvalidOperationException("Unexpected admission."),
                canceled.Token)).CancellationToken);
        using var during = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        Assert.Equal(during.Token, Assert.Throws<OperationCanceledException>(() =>
            SceneGranny2HierarchyImages.TryContract(pose, 1, 0, _ =>
                {
                    during.Cancel();
                    return true;
                },
                during.Token)).CancellationToken);
        Assert.Same(original, pose.SkinMatrices[1][0]);
    }

    /// <summary>One unsupported later native tuple discards the complete optional image, including earlier successful tuples.</summary>
    [Fact]
    public void FailedNativeTupleRetainsTheWholeOriginalPalette()
    {
        var original = Create(SceneGranny2Precision.Pc53, SceneGranny2TransformComponents.Translation);
        var frames = original.NativeFrames.ToArray();
        var local = new SceneGranny2Frame(new SceneGrannySrt(Vector3.UnitX, Quaternion.Identity, Matrix4x4.Identity),
            SceneGranny2TransformComponents.Translation, SceneGranny2Precision.Pc53);
        var lanes = SceneGranny2FrameBounds.FromFrame(local, TestContext.Current.CancellationToken).Lanes.ToArray();
        lanes[0] = Bound.FromBounds(1, MathF.BitIncrement(1));
        frames[3] = new SceneGranny2FrameBounds(lanes, local.Components, local.Precision);
        var seed = Matrix4x4.CreateScale(float.MaxValue, 1, 1);
        var worlds = original.WorldMatrices.ToArray();
        worlds[2] = SceneAffineMatrixEnvelope.FromMatrix(seed);
        var pose = Copy(original, frames, worlds);
        Assert.True(float.IsFinite(local.ComposeWorld(seed, TestContext.Current.CancellationToken).M41));
        var invalid = new SceneGranny2Frame(new SceneGrannySrt(new Vector3(MathF.BitIncrement(1), 0, 0),
            local.Transform.Rotation, local.Transform.ScaleShear), local.Components, local.Precision);
        Assert.Throws<ArithmeticException>(() => invalid.ComposeWorld(seed, TestContext.Current.CancellationToken));
        Assert.Same(pose.SkinMatrices[1][0], SceneGranny2HierarchyImages.TryContract(pose, 1, 0,
            _ => true, TestContext.Current.CancellationToken));
    }

    /// <summary>The explicit API replaces only changed palette owners and shares all untouched immutable source evidence.</summary>
    [Fact]
    public void LazyRefinementCopiesOnlyChangedPaletteOwnership()
    {
        var original = Create(SceneGranny2Precision.Pc53, (SceneGranny2TransformComponents)7);
        var originalPalette = original.SkinMatrices[1];
        var originalComponents = originalPalette[0].Components.ToArray();
        var charges = new List<int>();
        var result = SceneSourcePoseBounds.RefineNativePalette(original, 1, TargetJoint, 48, charges.Add,
            TestContext.Current.CancellationToken);
        Assert.Equal(48, Assert.Single(charges));
        Assert.NotSame(original, result);
        Assert.Same(original.Document, result.Document);
        Assert.Same(original.LocalMatrices, result.LocalMatrices);
        Assert.Same(original.WorldMatrices, result.WorldMatrices);
        Assert.Same(original.NativeFrames, result.NativeFrames);
        Assert.Equal(original.AnimationIndex, result.AnimationIndex);
        Assert.Equal(original.StartSeconds, result.StartSeconds);
        Assert.Equal(original.StopSeconds, result.StopSeconds);
        Assert.NotSame(original.SkinMatrices, result.SkinMatrices);
        Assert.Same(original.SkinMatrices[0], result.SkinMatrices[0]);
        Assert.NotSame(originalPalette, result.SkinMatrices[1]);
        Assert.Same(originalPalette, original.SkinMatrices[1]);
        Assert.Equal(originalComponents, originalPalette[0].Components);
        for (var node = 0; node < original.Document.Nodes.Count; node++)
        {
            Assert.Equal(original.GetParentIndex(node), result.GetParentIndex(node));
        }

        foreach (var actual in ActualPalettes(original))
        {
            AssertContains(actual, result.SkinMatrices[1][0]);
        }

        Assert.Throws<NotSupportedException>(() =>
            Assert.IsAssignableFrom<IList<SceneAffineMatrixEnvelope>>(result.SkinMatrices[1])[0] = originalPalette[0]);
    }

    /// <summary>
    ///     Zero, insufficient and unnecessary work return the original pose without charges, while invalid limits remain
    ///     errors.
    /// </summary>
    [Fact]
    public void LazyRefinementRetainsNoOpOwnersAndValidatesWorkLimits()
    {
        var original = Create(SceneGranny2Precision.Pc53, (SceneGranny2TransformComponents)7);
        var charges = new List<int>();
        foreach (var limit in new[] { 0, 47 })
        {
            Assert.Same(original, SceneSourcePoseBounds.RefineNativePalette(original, 1, TargetJoint, limit,
                charges.Add,
                TestContext.Current.CancellationToken));
        }

        var exact = new SceneSourcePoseEnclosure(original.Document, original.AnimationIndex, 0, 0,
            original.LocalMatrices.ToArray(), original.WorldMatrices.ToArray(), original.SkinMatrices.ToArray(),
            original.NativeFrames.ToArray(), new[] { -1, 0, 1, 2 });
        Assert.Same(exact, SceneSourcePoseBounds.RefineNativePalette(exact, 1, TargetJoint, 48, charges.Add,
            TestContext.Current.CancellationToken));
        Assert.Empty(charges);
        foreach (var limit in new[] { -1, SceneSourcePoseBounds.MaximumWorkItems + 1 })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => SceneSourcePoseBounds.RefineNativePalette(original,
                1, TargetJoint, limit, charges.Add, TestContext.Current.CancellationToken));
        }
    }

    /// <summary>The lazy API propagates admission failure and cancellation without publishing or mutating a partial pose.</summary>
    [Fact]
    public void LazyRefinementFailureAndCancellationPreserveOriginalOwners()
    {
        var original = Create(SceneGranny2Precision.Pc24, (SceneGranny2TransformComponents)3);
        var palette = original.SkinMatrices[1];
        var failure = new NotSupportedException("Persistent work admission failed.");
        Assert.Same(failure, Assert.Throws<NotSupportedException>(() => SceneSourcePoseBounds.RefineNativePalette(
            original,
            1, TargetJoint, 48, _ => throw failure, TestContext.Current.CancellationToken)));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        SceneSourcePoseEnclosure? published = null;
        Assert.Equal(cancellation.Token, Assert.Throws<OperationCanceledException>(() => published =
            SceneSourcePoseBounds.RefineNativePalette(original, 1, TargetJoint, 48, _ => cancellation.Cancel(),
                cancellation.Token)).CancellationToken);
        Assert.Null(published);
        Assert.Equal(cancellation.Token, Assert.Throws<OperationCanceledException>(() =>
            SceneSourcePoseBounds.RefineNativePalette(original, 1, TargetJoint, 0,
                cancellationToken: cancellation.Token)).CancellationToken);
        Assert.Same(palette, original.SkinMatrices[1]);
    }

    /// <summary>Repeated slots refine one selected joint once and leave a separate loose joint completely untouched.</summary>
    [Fact]
    public void TargetedRefinementDeduplicatesSlotsAndSharesUnselectedJoint()
    {
        var original = Create(SceneGranny2Precision.Pc53, (SceneGranny2TransformComponents)7, includeParentJoint: true);
        var untouched = original.SkinMatrices[1][1];
        Assert.Contains(untouched.Components, static lane => lane.Low < lane.High);
        int[] selected = [0, 0, 0, 0];
        var selectionBefore = selected.ToArray();
        var originalPalette = original.SkinMatrices[1];
        var charges = new List<int>();
        var result = SceneSourcePoseBounds.RefineNativePalette(original, 1, selected, 1024, charges.Add,
            TestContext.Current.CancellationToken);
        Assert.Equal(48, Assert.Single(charges));
        Assert.NotSame(original, result);
        Assert.NotSame(originalPalette[0], result.SkinMatrices[1][0]);
        Assert.Same(untouched, result.SkinMatrices[1][1]);
        Assert.Same(original.SkinMatrices[0], result.SkinMatrices[0]);
        Assert.Same(originalPalette, original.SkinMatrices[1]);
        Assert.Equal(selectionBefore, selected);
        foreach (var actual in ActualPalettes(original))
        {
            AssertContains(actual, result.SkinMatrices[1][0]);
        }
    }

    /// <summary>Every requested identity is validated before zero-budget or exact-time no-ops and before any charge.</summary>
    [Fact]
    public void InvalidTargetRequestsCannotChargeOrChangeOriginalOwners()
    {
        var original = Create(SceneGranny2Precision.Pc53, (SceneGranny2TransformComponents)7);
        var palette = original.SkinMatrices[1];
        var exact = new SceneSourcePoseEnclosure(original.Document, original.AnimationIndex, 0, 0,
            original.LocalMatrices.ToArray(), original.WorldMatrices.ToArray(), original.SkinMatrices.ToArray(),
            original.NativeFrames.ToArray(), new[] { -1, 0, 1, 2 });
        var charges = new List<int>();
        int[][] invalidRequests = [[-1], [0, 2], [0, 0, 0, 0, 0]];
        foreach (var pose in new[] { original, exact })
        foreach (var limit in new[] { 0, 48 })
        {
            foreach (var indices in invalidRequests)
            {
                Assert.Throws<ArgumentOutOfRangeException>(() => SceneSourcePoseBounds.RefineNativePalette(pose,
                    1, indices, limit, charges.Add, TestContext.Current.CancellationToken));
            }

            foreach (var skin in new[] { -1, pose.Document.Skins.Count })
            {
                Assert.Throws<ArgumentOutOfRangeException>(() => SceneSourcePoseBounds.RefineNativePalette(pose,
                    skin, TargetJoint, limit, charges.Add, TestContext.Current.CancellationToken));
            }

            Assert.Throws<ArgumentNullException>(() => SceneSourcePoseBounds.RefineNativePalette(pose,
                1, null!, limit, charges.Add, TestContext.Current.CancellationToken));
            Assert.Same(pose, SceneSourcePoseBounds.RefineNativePalette(pose, 1, Array.Empty<int>(), limit,
                charges.Add, TestContext.Current.CancellationToken));
        }

        Assert.Empty(charges);
        Assert.Same(palette, original.SkinMatrices[1]);
        Assert.Same(palette, exact.SkinMatrices[1]);
    }

    /// <summary>Creates already completed native bounds for two joints below an exact ordinary or rigid boundary.</summary>
    /// <param name="precision">Native matrix policy.</param>
    /// <param name="flags">Current component dispatch flags.</param>
    /// <param name="bindMode">Whether the target uses its authored inverse bind.</param>
    /// <param name="rigid">Makes the exact boundary a rigid palette attachment.</param>
    /// <param name="quaternionValues">Complete consecutive stored x-rotation values per native node.</param>
    /// <param name="includeParentJoint">Adds a separate loose target-palette entry for selection-isolation checks.</param>
    /// <returns>A synthetic completed pose with immutable original evidence and unchanged indices.</returns>
    private static SceneSourcePoseEnclosure Create(SceneGranny2Precision precision,
        SceneGranny2TransformComponents flags,
        SceneSkinBindMode bindMode = SceneSkinBindMode.InverseBind, bool rigid = false, int quaternionValues = 2,
        bool includeParentJoint = false)
    {
        var token = TestContext.Current.CancellationToken;
        var seed = Matrix4x4.CreateTranslation(2, 3, 4);
        var rotation =
            SceneGranny2PoseMath.NormalizeAccumulatedRotation(new Quaternion(.2f, .3f, .1f, .9f), precision, token);
        var parent = new SceneGranny2Frame(new SceneGrannySrt(new Vector3(1, -2, 3), rotation, Matrix4x4.Identity),
            flags, precision);
        var leaf = new SceneGranny2Frame(new SceneGrannySrt(new Vector3(-2, 1, .5f), rotation, Matrix4x4.Identity),
            flags, precision);
        SceneGranny2FrameBounds?[] frames =
            [null, null, Range(parent, quaternionValues), Range(leaf, quaternionValues)];
        var inverseBind = Matrix4x4.CreateScale(.5f, 2, 1) * Matrix4x4.CreateTranslation(-1, 2, -3);
        int[] targetJoints = includeParentJoint ? [3, 2] : [3];
        Matrix4x4[] targetBinds = includeParentJoint ? [inverseBind, inverseBind] : [inverseBind];
        if (bindMode == SceneSkinBindMode.JointLocalIdentity)
        {
            targetBinds = [];
        }

        var skins = new[]
        {
            new SceneSkin("boundary", [0], [Matrix4x4.Identity]),
            new SceneSkin("target", targetJoints, targetBinds) { BindMode = bindMode }
        };
        var document = new ModelDocument("synthetic", "final native chain", [new SceneDefinition("scene", [0])],
        [
            new SceneNode("driver", seed, [1]), new SceneNode("boundary", Matrix4x4.Identity, [2])
                { RigidSkinBinding = rigid ? new SceneRigidSkinBinding(0, 0) : null },
            new SceneNode("parent", parent, [3]), new SceneNode("joint", leaf)
        ], [], skins: skins);
        SceneAffineMatrixEnvelope[] locals =
        [
            SceneAffineMatrixEnvelope.FromMatrix(seed),
            SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity),
            SceneGranny2TransformBounds.BuildLocalComposite(frames[2]!, token),
            SceneGranny2TransformBounds.BuildLocalComposite(frames[3]!, token)
        ];
        var worlds = new SceneAffineMatrixEnvelope[4];
        worlds[0] = worlds[1] = SceneAffineMatrixEnvelope.FromMatrix(seed);
        worlds[2] = SceneGranny2TransformBounds.ComposeWorld(frames[2]!, worlds[1], token);
        worlds[3] = SceneGranny2TransformBounds.ComposeWorld(frames[3]!, worlds[2], token);
        var palette = bindMode == SceneSkinBindMode.JointLocalIdentity
            ? worlds[3]
            : SceneGranny2TransformBounds.ComposeSkinMatrix(inverseBind, worlds[3], flags, precision, token);
        SceneAffineMatrixEnvelope[] targetPalette = [palette];
        if (includeParentJoint)
        {
            var parentPalette = bindMode == SceneSkinBindMode.JointLocalIdentity
                ? worlds[2]
                : SceneGranny2TransformBounds.ComposeSkinMatrix(inverseBind, worlds[2], flags, precision, token);
            targetPalette = [palette, parentPalette];
        }

        return new SceneSourcePoseEnclosure(document, null, 0, 1, locals, worlds, [[worlds[0]], targetPalette], frames,
            new[] { -1, 0, 1, 2 });
    }

    /// <summary>Retains two final translation values and a small final quaternion lattice without invoking a curve sampler.</summary>
    /// <param name="frame">One finite finalized frame.</param>
    /// <param name="quaternionValues">Consecutive stored rotation-x count.</param>
    /// <returns>Complete numeric final-frame ranges.</returns>
    private static SceneGranny2FrameBounds Range(SceneGranny2Frame frame, int quaternionValues)
    {
        var lanes = SceneGranny2FrameBounds.FromFrame(frame, TestContext.Current.CancellationToken).Lanes.ToArray();
        lanes[0] = Bound.FromBounds(frame.Transform.Translation.X, MathF.BitIncrement(frame.Transform.Translation.X));
        var bits = BitConverter.SingleToInt32Bits(frame.Transform.Rotation.X);
        lanes[3] = Bound.FromBounds(frame.Transform.Rotation.X,
            BitConverter.Int32BitsToSingle(bits + quaternionValues - 1));
        return new SceneGranny2FrameBounds(lanes, frame.Components, frame.Precision);
    }

    /// <summary>Copies one fixture owner while replacing only the optional evidence under test.</summary>
    /// <param name="source">Original immutable fixture.</param>
    /// <param name="frames">Optional altered frame evidence.</param>
    /// <param name="worlds">Optional altered boundary evidence.</param>
    /// <returns>A distinct pose retaining original palette owners.</returns>
    private static SceneSourcePoseEnclosure Copy(SceneSourcePoseEnclosure source,
        SceneGranny2FrameBounds?[]? frames = null,
        SceneAffineMatrixEnvelope[]? worlds = null)
    {
        return new SceneSourcePoseEnclosure(source.Document, source.AnimationIndex, source.StartSeconds,
            source.StopSeconds, source.LocalMatrices.ToArray(), worlds ?? source.WorldMatrices.ToArray(),
            source.SkinMatrices.ToArray(),
            frames ?? source.NativeFrames.ToArray(), new[] { -1, 0, 1, 2 });
    }

    /// <summary>Executes all sixteen explicitly chosen final-frame combinations through the actual native kernels.</summary>
    /// <param name="pose">The two-node fixture with unchanged dispatch and bind policy.</param>
    /// <returns>Actual stored palette results, with no intermediate component hulling.</returns>
    private static IEnumerable<Matrix4x4> ActualPalettes(SceneSourcePoseEnclosure pose)
    {
        var token = TestContext.Current.CancellationToken;
        foreach (var parentTranslation in new[] { false, true })
        foreach (var parentRotation in new[] { false, true })
        foreach (var leafTranslation in new[] { false, true })
        foreach (var leafRotation in new[] { false, true })
        {
            var parent = Frame(pose.NativeFrames[2]!, parentTranslation, parentRotation);
            var leaf = Frame(pose.NativeFrames[3]!, leafTranslation, leafRotation);
            var world = leaf.ComposeWorld(parent.ComposeWorld(pose.Document.Nodes[0].LocalTransform, token), token);
            yield return pose.Document.Skins[1].BindMode == SceneSkinBindMode.JointLocalIdentity
                ? world
                : leaf.ComposeSkinMatrix(pose.Document.Skins[1].InverseBindMatrices[0], world, token);
        }
    }

    /// <summary>Restores one independently selected tuple of the fixture's final stored frame components.</summary>
    /// <param name="range">Original finalized bounds.</param>
    /// <param name="highTranslation">Selects the second translation.</param>
    /// <param name="highRotation">Selects the second rotation.</param>
    /// <returns>The actual native frame.</returns>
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

    /// <summary>Checks every actual native output lane against the completed narrowed image.</summary>
    /// <param name="actual">Independently executed matrix.</param>
    /// <param name="image">The complete palette enclosure.</param>
    private static void AssertContains(Matrix4x4 actual, SceneAffineMatrixEnvelope image)
    {
        var exact = SceneAffineMatrixEnvelope.FromMatrix(actual);
        for (var lane = 0; lane < 16; lane++)
        {
            Assert.InRange(exact.Components[lane].Low, image.Components[lane].Low, image.Components[lane].High);
        }
    }

    /// <summary>Ensures optional evidence only contracts the already completed original image.</summary>
    /// <param name="original">Original whole-window palette evidence.</param>
    /// <param name="candidate">Returned optional image.</param>
    private static void AssertSubset(SceneAffineMatrixEnvelope original, SceneAffineMatrixEnvelope candidate)
    {
        for (var lane = 0; lane < 16; lane++)
        {
            Assert.True(candidate.Components[lane].Low >= original.Components[lane].Low);
            Assert.True(candidate.Components[lane].High <= original.Components[lane].High);
        }
    }
}
