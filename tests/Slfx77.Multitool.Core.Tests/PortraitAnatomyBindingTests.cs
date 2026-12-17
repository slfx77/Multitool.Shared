// SPDX-License-Identifier: 0BSD

using System.Collections;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Xunit;
using static Slfx77.Multitool.Core.Tests.ScenePoseTestScenes;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks exact posed landmarks, document identity and bounded ownership independently of format metadata.</summary>
public sealed class PortraitAnatomyBindingTests
{
    /// <summary>
    ///     Horizontal mouth corners use their paired midpoint in rest and animated poses without changing eye-derived
    ///     facing.
    /// </summary>
    [Fact]
    public void MouthCornersUseTheirMidpointAndTheExactPublishedPose()
    {
        var landmarks = Landmarks();
        landmarks[3] = new Vector3(2, 0, 1);
        landmarks[4] = new Vector3(-4, 0, 1);
        var source = Source(landmarks);
        var evaluator = new ScenePoseEvaluator(source);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        evaluator.EvaluateRest(pose, TestContext.Current.CancellationToken);
        int[] region = [6, 6];
        var binding = PortraitAnatomyBinding.FromMouthCorners(source, 1, 2, 3, 4, 5, region);
        region[0] = region[1] = 7;

        var rest = binding.MeasureFrame(pose, TestContext.Current.CancellationToken);

        Assert.Equal(new Vector3(-.5f, 1, 1), rest.Region.FaceAnchor);
        Assert.Equal(Vector3.UnitZ, rest.Facing);
        Near(Vector3.Normalize(new Vector3(1, 2, 0)), rest.Up);
        Assert.Equal([6], binding.RegionNodeIndices);
        Assert.Equal(1, pose.Version);
        evaluator.EvaluateClip(pose, 0, 1, TestContext.Current.CancellationToken);
        var animated = binding.MeasureFrame(pose, TestContext.Current.CancellationToken);
        Near(new Vector3(5, 4, -1.5f), animated.Region.FaceAnchor);
        Near(Vector3.UnitX, animated.Facing);
        Near(Vector3.Normalize(new Vector3(0, 2, -1)), animated.Up);
        evaluator.EvaluateRest(pose, TestContext.Current.CancellationToken);
        Assert.Equal(new Vector3(-.5f, 1, 1), rest.Region.FaceAnchor);
        Near(new Vector3(5, 4, -1.5f), animated.Region.FaceAnchor);
    }

    /// <summary>
    ///     The mouth-corner factory preserves exact source identity, published-pose requirements and cancellation
    ///     ownership.
    /// </summary>
    [Fact]
    public void MouthCornerBindingRetainsPoseAdmissionAndCancellation()
    {
        var source = Source();
        var binding = PortraitAnatomyBinding.FromMouthCorners(source, 1, 2, 3, 4, 5, [6]);
        var pose = new ScenePoseEvaluator(source).CreateWorkspace(0, TestContext.Current.CancellationToken);
        Assert.Throws<ArgumentNullException>(() => binding.MeasureFrame(null!, TestContext.Current.CancellationToken));
        Assert.Throws<InvalidOperationException>(() =>
            binding.MeasureFrame(pose, TestContext.Current.CancellationToken));
        Assert.False(pose.HasPose);
        var wrongSource = Assert.Throws<ArgumentException>(() => binding.MeasureFrame(RestPose(Source()),
            TestContext.Current.CancellationToken));
        Assert.Equal("pose", wrongSource.ParamName);
        pose = RestPose(source);
        var world = pose.WorldMatrices.ToArray();
        var local = pose.LocalMatrices.ToArray();
        var positions = pose.GetWorldPositions(0).ToArray();
        var version = pose.Version;
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();

        var error = Assert.Throws<OperationCanceledException>(() => binding.MeasureFrame(pose, canceled.Token));

        Assert.Equal(canceled.Token, error.CancellationToken);
        Assert.Equal(version, pose.Version);
        Assert.Equal(world, pose.WorldMatrices.ToArray());
        Assert.Equal(local, pose.LocalMatrices.ToArray());
        Assert.Equal(positions, pose.GetWorldPositions(0).ToArray());
    }

    /// <summary>Factory index failures identify the public mouth-corner names rather than the delegated lip constructor names.</summary>
    /// <param name="slot">Head, left eye, right eye, left mouth corner or right mouth corner argument position.</param>
    /// <param name="invalidIndex">A negative index or the first index outside the fixture.</param>
    [Theory]
    [InlineData(0, -1)]
    [InlineData(0, 8)]
    [InlineData(1, -1)]
    [InlineData(1, 8)]
    [InlineData(2, -1)]
    [InlineData(2, 8)]
    [InlineData(3, -1)]
    [InlineData(3, 8)]
    [InlineData(4, -1)]
    [InlineData(4, 8)]
    public void MouthCornerFactoryRejectsInvalidLandmarksWithPublicParameterNames(int slot, int invalidIndex)
    {
        var source = Source();
        int[] indices = [1, 2, 3, 4, 5];
        string[] names =
        [
            "headNodeIndex", "leftEyeNodeIndex", "rightEyeNodeIndex", "leftMouthCornerNodeIndex",
            "rightMouthCornerNodeIndex"
        ];
        indices[slot] = invalidIndex;

        var error = Assert.Throws<ArgumentOutOfRangeException>(() => PortraitAnatomyBinding.FromMouthCorners(source,
            indices[0], indices[1], indices[2], indices[3], indices[4], [6]));

        Assert.Equal(names[slot], error.ParamName);
    }

    /// <summary>Factory creation keeps existing document and region admission, and degenerate paired midpoints remain invalid.</summary>
    [Fact]
    public void MouthCornerFactoryRetainsRegionAndAnatomyRejections()
    {
        var source = Source();
        var missingSource = Assert.Throws<ArgumentNullException>(() => PortraitAnatomyBinding.FromMouthCorners(
            null!, 1, 2, 3, 4, 5, [6]));
        Assert.Equal("document", missingSource.ParamName);
        var missingRegion = Assert.Throws<ArgumentNullException>(() => PortraitAnatomyBinding.FromMouthCorners(
            source, 1, 2, 3, 4, 5, null!));
        Assert.Equal("regionNodeIndices", missingRegion.ParamName);
        Assert.Throws<ArgumentException>(() => PortraitAnatomyBinding.FromMouthCorners(source, 1, 2, 3, 4, 5, []));
        Assert.Throws<ArgumentOutOfRangeException>(() => PortraitAnatomyBinding.FromMouthCorners(source, 1, 2, 3, 4, 5,
            Enumerable.Repeat(6, source.Nodes.Count + 1).ToArray()));
        var landmarks = Landmarks();
        landmarks[3] = new Vector3(2, 2, 1);
        landmarks[4] = new Vector3(-2, 2, 1);
        var degenerate = Source(landmarks);
        var binding = PortraitAnatomyBinding.FromMouthCorners(degenerate, 1, 2, 3, 4, 5, [6]);
        Assert.Throws<InvalidDataException>(() =>
            binding.MeasureFrame(RestPose(degenerate), TestContext.Current.CancellationToken));
    }

    /// <summary>Explicit landmark indices determine the center and axes while only requested indexed geometry frames them.</summary>
    [Fact]
    public void ExactLandmarksAndExplicitRegionIgnoreLabelsDescendantsAndUnindexedVertices()
    {
        var source = Source();
        var pose = RestPose(source);
        int[] regionNodes = [6, 6];
        var binding = Binding(source, regionNodes);
        regionNodes[0] = 7;
        regionNodes[1] = 7;

        var frame = binding.MeasureFrame(pose, TestContext.Current.CancellationToken);

        Assert.Equal(new Vector3(0, 1, 1), frame.Region.FaceAnchor);
        Assert.Equal(Vector3.UnitZ, frame.Facing);
        Assert.Equal(Vector3.UnitY, frame.Up);
        Assert.Equal(new Vector3(-2, -3, -1), frame.Region.HeadAndShouldersBounds.Minimum);
        Assert.Equal(new Vector3(2, 4, 2), frame.Region.HeadAndShouldersBounds.Maximum);
        Assert.Equal([6], binding.RegionNodeIndices);
        var immutable = Assert.IsAssignableFrom<IList<int>>(binding.RegionNodeIndices);
        Assert.Throws<NotSupportedException>(() => immutable[0] = 7);
    }

    /// <summary>Animation moves the exact facial anchors and indexed geometry, and old measurements survive buffer reuse.</summary>
    [Fact]
    public void PublishedAnimationChangesLandmarksAxesAndBoundsWithoutChangingEarlierRegion()
    {
        var source = Source();
        var evaluator = new ScenePoseEvaluator(source);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        evaluator.EvaluateRest(pose, TestContext.Current.CancellationToken);
        var binding = Binding(source);
        var rest = binding.MeasureFrame(pose, TestContext.Current.CancellationToken);

        evaluator.EvaluateClip(pose, 0, 1, TestContext.Current.CancellationToken);
        var animated = binding.MeasureFrame(pose, TestContext.Current.CancellationToken);

        Near(new Vector3(5, 4, -2), animated.Region.FaceAnchor);
        Near(Vector3.UnitX, animated.Facing);
        Near(Vector3.UnitY, animated.Up);
        Near(new Vector3(3, 0, -4), animated.Region.HeadAndShouldersBounds.Minimum);
        Near(new Vector3(6, 7, 0), animated.Region.HeadAndShouldersBounds.Maximum);
        evaluator.EvaluateRest(pose, TestContext.Current.CancellationToken);
        evaluator.EvaluateClip(pose, 0, .5f, TestContext.Current.CancellationToken);
        Assert.Equal(new Vector3(0, 1, 1), rest.Region.FaceAnchor);
        Assert.Equal(new Vector3(-2, -3, -1), rest.Region.HeadAndShouldersBounds.Minimum);
        Assert.Equal(new Vector3(2, 4, 2), rest.Region.HeadAndShouldersBounds.Maximum);
        Near(new Vector3(5, 4, -2), animated.Region.FaceAnchor);
        Near(new Vector3(3, 0, -4), animated.Region.HeadAndShouldersBounds.Minimum);
        Near(new Vector3(6, 7, 0), animated.Region.HeadAndShouldersBounds.Maximum);
    }

    /// <summary>Identical labels, indices and source identities cannot substitute a replacement document's pose.</summary>
    [Fact]
    public void ReplacementDocumentRequiresItsOwnBinding()
    {
        var original = Source();
        var replacement = Source();
        var binding = Binding(original);
        var replacementPose = RestPose(replacement);

        var error = Assert.Throws<ArgumentException>(() =>
            binding.MeasureFrame(replacementPose, TestContext.Current.CancellationToken));

        Assert.Equal("pose", error.ParamName);
        Assert.Equal(new Vector3(0, 1, 1), Binding(replacement).MeasureFrame(replacementPose,
            TestContext.Current.CancellationToken).Region.FaceAnchor);
        Assert.Equal(1, replacementPose.Version);
    }

    /// <summary>Allocation alone cannot supply landmark transforms and measurement never publishes a pose.</summary>
    [Fact]
    public void MissingPublishedPoseAndNullPoseAreRejected()
    {
        var source = Source();
        var binding = Binding(source);
        var pose = new ScenePoseEvaluator(source).CreateWorkspace(0, TestContext.Current.CancellationToken);

        Assert.Throws<ArgumentNullException>(() => binding.MeasureFrame(null!, TestContext.Current.CancellationToken));
        Assert.Throws<InvalidOperationException>(() =>
            binding.MeasureFrame(pose, TestContext.Current.CancellationToken));

        Assert.False(pose.HasPose);
        Assert.Equal(0, pose.Version);
        Assert.Empty(pose.WorldMatrices.ToArray());
    }

    /// <summary>Every landmark is checked before it can index a world-matrix buffer.</summary>
    /// <param name="slot">Head, left eye, right eye, upper lip or lower lip argument position.</param>
    /// <param name="invalidIndex">A negative index or the first index outside the fixture.</param>
    [Theory]
    [InlineData(0, -1)]
    [InlineData(0, 8)]
    [InlineData(1, -1)]
    [InlineData(1, 8)]
    [InlineData(2, -1)]
    [InlineData(2, 8)]
    [InlineData(3, -1)]
    [InlineData(3, 8)]
    [InlineData(4, -1)]
    [InlineData(4, 8)]
    public void InvalidLandmarkIndexIsRejected(int slot, int invalidIndex)
    {
        var source = Source();
        int[] indices = [1, 2, 3, 4, 5];
        string[] names =
            ["headNodeIndex", "leftEyeNodeIndex", "rightEyeNodeIndex", "upperLipNodeIndex", "lowerLipNodeIndex"];
        indices[slot] = invalidIndex;

        var error = Assert.Throws<ArgumentOutOfRangeException>(() => new PortraitAnatomyBinding(source,
            indices[0], indices[1], indices[2], indices[3], indices[4], [6]));

        Assert.Equal(names[slot], error.ParamName);
    }

    /// <summary>Required inputs and both declared and actual region entry counts are admitted before retention.</summary>
    [Fact]
    public void NullEmptyInvalidAndOversizedRegionInputsAreRejected()
    {
        var source = Source();

        Assert.Throws<ArgumentNullException>(() => new PortraitAnatomyBinding(null!, 1, 2, 3, 4, 5, [6]));
        Assert.Throws<ArgumentNullException>(() => Binding(source, null!));
        Assert.Throws<ArgumentException>(() => Binding(source, []));
        Assert.Throws<ArgumentOutOfRangeException>(() => Binding(source, [-1]));
        Assert.Throws<ArgumentOutOfRangeException>(() => Binding(source, [source.Nodes.Count]));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Binding(source, Enumerable.Repeat(6, source.Nodes.Count + 1).ToArray()));
        Assert.Throws<ArgumentOutOfRangeException>(() => Binding(source,
            new MisreportedCollection(Enumerable.Repeat(6, source.Nodes.Count + 1))));
        Assert.Throws<ArgumentException>(() => Binding(source, new MisreportedCollection([])));
    }

    /// <summary>Coincident landmarks, parallel axes and non-outward facial normals cannot produce a camera frame.</summary>
    /// <param name="problem">The independently constructed invalid landmark relationship.</param>
    [Theory]
    [InlineData("coincident-eyes")]
    [InlineData("coincident-levels")]
    [InlineData("parallel-axes")]
    [InlineData("head-at-face")]
    [InlineData("inward")]
    [InlineData("tangent")]
    public void DegenerateOrNonOutwardLandmarksAreRejected(string problem)
    {
        var landmarks = Landmarks();
        switch (problem)
        {
            case "coincident-eyes": landmarks[2] = landmarks[1]; break;
            case "coincident-levels": landmarks[3] = landmarks[4] = new Vector3(0, 2, 1); break;
            case "parallel-axes":
                landmarks[1] = new Vector3(0, 3, 1);
                landmarks[2] = new Vector3(0, 1, 1);
                break;
            case "head-at-face": landmarks[0] = new Vector3(0, 1, 1); break;
            case "inward": (landmarks[1], landmarks[2]) = (landmarks[2], landmarks[1]); break;
            case "tangent": landmarks[0] = new Vector3(1, 1, 1); break;
            default: throw new ArgumentOutOfRangeException(nameof(problem));
        }

        var source = Source(landmarks);
        var pose = RestPose(source);

        Assert.Throws<InvalidDataException>(() =>
            Binding(source).MeasureFrame(pose, TestContext.Current.CancellationToken));

        Assert.Equal(1, pose.Version);
    }

    /// <summary>Landmarks do not silently add themselves or their relatives to an explicitly empty geometry selection.</summary>
    [Fact]
    public void ExplicitRegionWithoutIndexedGeometryIsRejected()
    {
        var source = Source();

        Assert.Throws<InvalidDataException>(() => Binding(source, [1]).MeasureFrame(RestPose(source),
            TestContext.Current.CancellationToken));
    }

    /// <summary>Cancellation preserves every published pose buffer and propagates the exact caller token.</summary>
    [Fact]
    public void CanceledMeasurementPreservesPublishedPose()
    {
        var source = Source();
        var pose = RestPose(source);
        var binding = Binding(source);
        var world = pose.WorldMatrices.ToArray();
        var local = pose.LocalMatrices.ToArray();
        var positions = pose.GetWorldPositions(0).ToArray();
        var version = pose.Version;
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();

        var error = Assert.Throws<OperationCanceledException>(() => binding.MeasureFrame(pose, canceled.Token));

        Assert.Equal(canceled.Token, error.CancellationToken);
        Assert.Equal(version, pose.Version);
        Assert.Equal(world, pose.WorldMatrices.ToArray());
        Assert.Equal(local, pose.LocalMatrices.ToArray());
        Assert.Equal(positions, pose.GetWorldPositions(0).ToArray());
        Assert.Equal(new Vector3(0, 1, 1), binding.MeasureFrame(pose,
            TestContext.Current.CancellationToken).Region.FaceAnchor);
    }

    /// <summary>Creates the exact explicit landmark binding used by the independent fixtures.</summary>
    /// <param name="source">The retained immutable source document.</param>
    /// <returns>A binding selecting only the rigid face-region instance.</returns>
    private static PortraitAnatomyBinding Binding(ModelDocument source)
    {
        return Binding(source, [6]);
    }

    /// <summary>Creates a binding with caller-controlled region input for ownership and admission tests.</summary>
    /// <param name="source">The retained immutable source document.</param>
    /// <param name="regionNodes">The exact region entries to copy.</param>
    /// <returns>The constructed binding, unless an input is intentionally invalid.</returns>
    private static PortraitAnatomyBinding Binding(ModelDocument source, IReadOnlyCollection<int> regionNodes)
    {
        return new PortraitAnatomyBinding(source, 1, 2, 3, 4, 5, regionNodes);
    }

    /// <summary>Supplies asymmetric lip anchors whose facial mean differs from the selected geometry's bounds center.</summary>
    /// <returns>Head, left eye, right eye, upper lip and lower lip points in exact node order.</returns>
    private static Vector3[] Landmarks()
    {
        return [Vector3.Zero, new Vector3(1, 2, 1), new Vector3(-1, 2, 1), new Vector3(0, 1, 1), new Vector3(0, -1, 1)];
    }

    /// <summary>Builds repeated labels, sibling landmarks, an excluded mesh descendant and a known animated rigid region.</summary>
    /// <param name="landmarks">Optional replacement head and facial points for invalid-relationship tests.</param>
    /// <returns>A source with a two-second half-turn and translation clip; its midpoint has exact quarter-turn geometry.</returns>
    private static ModelDocument Source(Vector3[]? landmarks = null)
    {
        landmarks ??= Landmarks();
        var nodes = new List<SceneNode>
        {
            new("same", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), [1, 2, 3, 4, 5, 6])
        };
        nodes.AddRange(landmarks.Select(point => new SceneNode("same",
            new SceneTrs(point, Quaternion.Identity, Vector3.One))));
        nodes.Add(new SceneNode("same", Matrix4x4.Identity, [7], 0));
        nodes.Add(new SceneNode("same", Matrix4x4.CreateTranslation(new Vector3(100)), meshIndex: 1));
        Vector3[] points = [new(-2, -3, -1), new(2, -3, -1), new(0, 4, 2), new(1000)];
        var mesh = new SceneMesh("same", [
            new ScenePrimitive("same", points.Select(point =>
                new SceneVertex(point, Vector3.UnitZ, Vector4.One, Vector2.Zero)), [0, 1, 2])
        ]);
        var clip = new SceneAnimation("same", [], transformTracks:
        [
            new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 2], [0, 0, 0, 8, 6, -4]),
            new SceneTransformTrack(0, SceneTransformProperty.Rotation, [0, 2], [0, 0, 0, 1, 0, 1, 0, 0])
        ]);
        return new ModelDocument("fixture", "same", [new SceneDefinition("same", [0])], nodes,
            [mesh, Triangle()], animations: [clip], sourceIdentity: "same");
    }

    /// <summary>Publishes the source's complete rest state through the real scene evaluator.</summary>
    /// <param name="source">The exact source owning all node and geometry identities.</param>
    /// <returns>A workspace with one complete published pose.</returns>
    private static ScenePoseWorkspace RestPose(ModelDocument source)
    {
        var evaluator = new ScenePoseEvaluator(source);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        evaluator.EvaluateRest(pose, TestContext.Current.CancellationToken);
        return pose;
    }

    /// <summary>Exercises the actual enumeration bound independently of a producer's reported count.</summary>
    private sealed class MisreportedCollection : IReadOnlyCollection<int>
    {
        private readonly IEnumerable<int> _entries;

        /// <summary>Retains a finite test sequence while deliberately advertising a different entry count.</summary>
        /// <param name="entries">The actual sequence visited by constructor admission.</param>
        internal MisreportedCollection(IEnumerable<int> entries)
        {
            _entries = entries;
        }

        /// <summary>Gets the deliberately inaccurate count used to challenge actual-row admission.</summary>
        public int Count => 1;

        /// <summary>Enumerates the actual rows rather than the advertised count.</summary>
        /// <returns>An enumerator over the retained finite test sequence.</returns>
        public IEnumerator<int> GetEnumerator()
        {
            return _entries.GetEnumerator();
        }

        /// <summary>Provides the nongeneric collection enumeration contract.</summary>
        /// <returns>The same actual test-row enumerator.</returns>
        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }
}
