// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>
///     Exercises measured near-rigid static bind projection without invoking Blender or changing existing bind
///     analysis.
/// </summary>
public sealed class BlendBindProjectionTests
{
    /// <summary>
    ///     Float32-near identity bind scale yields an explicit rigid rest and the independently computed output-meter
    ///     error.
    /// </summary>
    [Fact]
    public void MeasuresStoredFloatBindErrorAfterPackedRoot()
    {
        var document = Fixture(units: new SceneUnits(0.25, SceneValueProvenance.Authored));
        var original = document.Skins[0].InverseBindMatrices[0];
        var actual = Assert.IsType<BlendBindProjection>(BlendBindProjectionAnalysis.TryCreate(document, 0, 2,
            TestContext.Current.CancellationToken));
        Assert.Equal(2 * ((double)original.M11 - 1) * 0.5, actual.MaximumErrorMeters, 12);
        Assert.Equal(0.001, actual.MaximumAllowedErrorMeters);
        Assert.Equal(1f, actual.RestMatrices[0][0]);
        Assert.Equal(1f, actual.RestMatrices[0][5]);
        Assert.Equal(1f, actual.RestMatrices[0][10]);
        Assert.Equal(1d, actual.JointWorldMatrices[0][0]);
        Assert.Equal(original, document.Skins[0].InverseBindMatrices[0]);
        Assert.Equal(new Vector3(2, 0, 0), document.Meshes[0].Primitives[0].Vertices[1].Position);
    }

    /// <summary>Parent scale and parent shear amplify the measured error and may reject otherwise eligible inverse binds.</summary>
    /// <param name="shear">Whether amplification comes from off-diagonal shear rather than axis scale.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MeasuresHierarchyAmplificationInsteadOfAssumingRigidWorlds(bool shear)
    {
        var parent = Matrix4x4.Identity;
        if (shear)
        {
            parent.M12 = 1000;
        }
        else
        {
            parent.M11 = 1000;
        }

        Assert.NotNull(BlendBindProjectionAnalysis.TryCreate(Fixture(), 0, 1, TestContext.Current.CancellationToken));
        Assert.Null(BlendBindProjectionAnalysis.TryCreate(Fixture(parent: parent), 0, 1,
            TestContext.Current.CancellationToken));
        if (shear)
        {
            parent.M12 = 2;
        }
        else
        {
            parent.M11 = 2;
        }

        var actual = Assert.IsType<BlendBindProjection>(BlendBindProjectionAnalysis.TryCreate(Fixture(parent: parent),
            0, 1, TestContext.Current.CancellationToken));
        Assert.Equal(parent.M11, actual.JointWorldMatrices[0][0]);
        Assert.Equal(parent.M12, actual.JointWorldMatrices[0][1]);
        Assert.True(actual.MaximumErrorMeters > 0);
    }

    /// <summary>Duplicate lanes use their exact source weights while target groups sum, round to float32 and normalize.</summary>
    [Fact]
    public void MeasuresMergedRoundedNormalizedGroupsAgainstOriginalLanes()
    {
        var first = Matrix4x4.Identity;
        first.M11 = 1.000001f;
        var influences = new SceneSkinInfluences(3,
            [0, 0, 1, 0, 0, 1, 0, 0, 1],
            [0.1f, 0.2f, 0.7f, 0.1f, 0.2f, 0.7f, 0.1f, 0.2f, 0.7f]);
        var document = Fixture([first, Matrix4x4.Identity], influences);
        var actual = Assert.IsType<BlendBindProjection>(BlendBindProjectionAnalysis.TryCreate(document, 0, 1,
            TestContext.Current.CancellationToken));
        var firstStored = (float)((double)0.1f + 0.2f);
        var total = (double)firstStored + 0.7f;
        double expected = 0;
        foreach (var vertex in document.Meshes[0].Primitives[0].Vertices)
        {
            var x = (double)vertex.Position.X;
            var source = 0.1f * (x * first.M11) + 0.2f * (x * first.M11) + 0.7f * (x + 10);
            var projected = firstStored / total * x + 0.7f / total * (x + 10);
            var sourceY = (double)0.1f * vertex.Position.Y + (double)0.2f * vertex.Position.Y +
                          (double)0.7f * vertex.Position.Y;
            var projectedY = firstStored / total * vertex.Position.Y + 0.7f / total * vertex.Position.Y;
            var dx = source - projected;
            var dy = sourceY - projectedY;
            expected = Math.Max(expected, Math.Sqrt(dx * dx + dy * dy));
        }

        Assert.Equal(expected, actual.MaximumErrorMeters, 12);
        Assert.Equal(10d, actual.JointWorldMatrices[1][12]);
        Assert.Equal(3, document.Meshes[0].Primitives[0].SkinInfluences!.InfluencesPerVertex);
        Assert.Equal(0.2f, document.Meshes[0].Primitives[0].SkinInfluences!.Weights[1]);
    }

    /// <summary>
    ///     The projection measures the lanes the package writes (<see cref="BlendSkinLaneLowering" />): an admitted signed
    ///     lane (joints 0 and 1 carry 0.5 and 0.5 + 2^-12, joint 2 carries -2^-12, summing to exactly one) is written as zero
    ///     with the positive lanes rescaled, so it no longer rejects the projection (measuring the source lanes returned no
    ///     projection, their negative weight being unmeasurable), and the error equals that of a document carrying the written
    ///     lanes outright. Control: the same lane at -2^-13, whose vertex misses one by 2^-13, is not admitted, stays in the
    ///     package as stored, and still rejects the projection.
    /// </summary>
    [Fact]
    public void MeasuresTheWrittenLanesOfAnAdmittedSignedLane()
    {
        var token = TestContext.Current.CancellationToken;
        var near = Matrix4x4.Identity;
        near.M11 = 1.000001f;
        Matrix4x4[] binds = [near, Matrix4x4.Identity, Matrix4x4.Identity];
        const float extra = 0.000244140625f;
        var document = Fixture(binds, Lanes(-extra));
        var written = BlendSkinLaneLowering.Create(document, token).Emitted(0, 0)!;
        Assert.Equal(0f, written.Weights[2]);
        Assert.All(written.Weights, static weight => Assert.True(weight >= 0));
        var actual = Assert.IsType<BlendBindProjection>(BlendBindProjectionAnalysis.TryCreate(document, 0, 1, token));
        var reference =
            Assert.IsType<BlendBindProjection>(
                BlendBindProjectionAnalysis.TryCreate(Fixture(binds, written), 0, 1, token));
        Assert.Equal(reference.MaximumErrorMeters, actual.MaximumErrorMeters);
        Assert.True(actual.MaximumErrorMeters > 0);
        Assert.Null(BlendBindProjectionAnalysis.TryCreate(Fixture(binds, Lanes(-extra / 2)), 0, 1, token));

        // <summary>Repeats three bone slots per vertex with fixed first weights and a caller-selected signed third weight.</summary>
        // <param name="signed">Third weight, paired with 0.5 and 0.500244140625 on every vertex.</param>
        static SceneSkinInfluences Lanes(float signed)
        {
            return new SceneSkinInfluences(3, [0, 1, 2, 0, 1, 2, 0, 1, 2],
                [0.5f, 0.500244140625f, signed, 0.5f, 0.500244140625f, signed, 0.5f, 0.500244140625f, signed]);
        }
    }

    /// <summary>
    ///     Exact, reflected, significantly scaled, singular and projective inverse binds do not use this approximation
    ///     path.
    /// </summary>
    [Fact]
    public void RejectsOutsideNearRigidDomain()
    {
        Matrix4x4[] rejected =
        [
            Matrix4x4.Identity, Matrix4x4.CreateScale(-1, 1, 1),
            Matrix4x4.CreateScale(1.001f), Matrix4x4.CreateScale(0)
        ];
        foreach (var bind in rejected)
        {
            Assert.Null(BlendBindProjectionAnalysis.TryCreate(Fixture([bind]), 0, 1,
                TestContext.Current.CancellationToken));
        }

        var projective = Matrix4x4.Identity;
        projective.M14 = 0.001f;
        Assert.Null(BlendBindProjectionAnalysis.TryCreate(Fixture([projective]), 0, 1,
            TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Signed, missing, zero, invalid-index and clamped groups cannot establish the stated source-versus-target
    ///     bound.
    /// </summary>
    [Fact]
    public void RejectsUnsupportedInfluences()
    {
        SceneSkinInfluences[] rejected =
        [
            new(1, [0, 0, 0], [-1, -1, -1]),
            new(1, [0, 0, 0], [0, 0, 0]),
            new(1, [1, 1, 1], [1, 1, 1]),
            new(1, [0, 0], [1, 1]),
            new(2, [0, 0, 0, 0, 0, 0], [0.7f, 0.7f, 0.7f, 0.7f, 0.7f, 0.7f])
        ];
        foreach (var influences in rejected)
        {
            Assert.Null(BlendBindProjectionAnalysis.TryCreate(Fixture(influences: influences), 0, 1,
                TestContext.Current.CancellationToken));
        }

        Assert.Null(BlendBindProjectionAnalysis.TryCreate(Fixture(omitInfluences: true), 0, 1,
            TestContext.Current.CancellationToken));
    }

    /// <summary>Morphs, explicit point welding and camera-dependent transforms retain the existing unsupported route.</summary>
    [Fact]
    public void RejectsUnmeasuredGeometryChanges()
    {
        Assert.Null(BlendBindProjectionAnalysis.TryCreate(Fixture(morph: true), 0, 1,
            TestContext.Current.CancellationToken));
        Assert.Null(BlendBindProjectionAnalysis.TryCreate(Fixture(points: true), 0, 1,
            TestContext.Current.CancellationToken));
        Assert.Null(BlendBindProjectionAnalysis.TryCreate(Fixture(presentation: new SceneNodePresentation(true)),
            0, 1, TestContext.Current.CancellationToken));
    }

    /// <summary>A second mesh node using the same skin participates in the bound even when the first mesh is within it.</summary>
    [Fact]
    public void MeasuresEveryMeshInstanceUsingSkin()
    {
        var original = Fixture();
        var first = original.Meshes[0].Primitives[0];
        var distant = new ScenePrimitive("distant", first.Vertices.Select(static vertex => vertex with
        {
            Position = vertex.Position * 1000
        }), first.Indices, skinInfluences: first.SkinInfluences);
        var nodes = original.Nodes.Append(new SceneNode("second mesh", Matrix4x4.Identity, meshIndex: 1, skinIndex: 0));
        var document = new ModelDocument("synthetic", "two placements", [new SceneDefinition("main", [0, 2, 3])], nodes,
            [original.Meshes[0], new SceneMesh("distant", [distant])], skins: original.Skins);
        Assert.NotNull(BlendBindProjectionAnalysis.TryCreate(original, 0, 1, TestContext.Current.CancellationToken));
        Assert.Null(BlendBindProjectionAnalysis.TryCreate(document, 0, 1, TestContext.Current.CancellationToken));
    }

    /// <summary>Hierarchy composition handles a deep chain iteratively and preserves the exact typed child-world translation.</summary>
    [Fact]
    public void ComposesDeepHierarchyWithoutRecursiveStack()
    {
        var template = Fixture();
        const int depth = 2048;
        var nodes = new List<SceneNode>();
        for (var index = 0; index < depth; index++)
        {
            nodes.Add(new SceneNode("joint", Matrix4x4.CreateTranslation(0, 0.125f, 0),
                index + 1 < depth ? [index + 1] : []));
        }

        nodes.Add(new SceneNode("mesh", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0));
        var document = new ModelDocument("synthetic", "chain", [new SceneDefinition("main", [0, depth])], nodes,
            template.Meshes, skins: [new SceneSkin("skin", [depth - 1], template.Skins[0].InverseBindMatrices)]);
        var actual = Assert.IsType<BlendBindProjection>(BlendBindProjectionAnalysis.TryCreate(document, 0, 1,
            TestContext.Current.CancellationToken));
        Assert.Equal(depth * 0.125, actual.JointWorldMatrices[0][13]);
    }

    /// <summary>Construction snapshots both nested palettes and pre-cancellation remains observable.</summary>
    [Fact]
    public void OwnsMatricesAndHonorsCancellation()
    {
        var candidate = Assert.IsType<BlendBindProjection>(BlendBindProjectionAnalysis.TryCreate(Fixture(), 0, 1,
            TestContext.Current.CancellationToken));
        var rest = candidate.RestMatrices[0].ToArray();
        var world = candidate.JointWorldMatrices[0].ToArray();
        var owned = new BlendBindProjection([rest], [world], candidate.MaximumErrorMeters,
            candidate.MaximumAllowedErrorMeters);
        rest[0] = 9;
        world[0] = 9;
        Assert.Equal(1f, owned.RestMatrices[0][0]);
        Assert.Equal(1d, owned.JointWorldMatrices[0][0]);
        Assert.Throws<NotSupportedException>(() => ((IList<float>)owned.RestMatrices[0])[0] = 9);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        var failure = Assert.Throws<OperationCanceledException>(() =>
            BlendBindProjectionAnalysis.TryCreate(Fixture(), 0, 1, canceled.Token));
        Assert.Equal(canceled.Token, failure.CancellationToken);
    }

    /// <summary>
    ///     Builds one small indexed skinned triangle with explicit joint placements and optional unsupported source
    ///     features.
    /// </summary>
    /// <param name="binds">The exact inverse-bind palette; null supplies one slightly non-unit float32 X axis.</param>
    /// <param name="influences">Complete source lanes, or the one-joint normalized default.</param>
    /// <param name="parent">An optional exact common parent transform.</param>
    /// <param name="units">Optional physical output-unit declaration.</param>
    /// <param name="omitInfluences">Whether the mesh deliberately omits required bindings.</param>
    /// <param name="morph">Whether the primitive carries unmeasured relative target positions.</param>
    /// <param name="points">Whether source point identities would introduce welding semantics.</param>
    /// <param name="presentation">Optional dynamic parent presentation.</param>
    /// <returns>The immutable fixture without file, decoder or renderer dependencies.</returns>
    private static ModelDocument Fixture(Matrix4x4[]? binds = null, SceneSkinInfluences? influences = null,
        Matrix4x4? parent = null, SceneUnits? units = null, bool omitInfluences = false, bool morph = false,
        bool points = false, SceneNodePresentation? presentation = null)
    {
        if (binds is null)
        {
            var near = Matrix4x4.Identity;
            near.M11 = 1.000001f;
            binds = [near];
        }

        var nodes = new List<SceneNode>
        {
            new("parent", parent ?? Matrix4x4.Identity, Enumerable.Range(1, binds.Length), presentation: presentation)
        };
        for (var index = 0; index < binds.Length; index++)
        {
            nodes.Add(new SceneNode("joint", Matrix4x4.CreateTranslation(index * 10, 0, 0)));
        }

        var meshNode = nodes.Count;
        nodes.Add(new SceneNode("mesh", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0));
        SceneVertex[] vertices =
        [
            new(new Vector3(1, 0, 0), Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(new Vector3(2, 0, 0), Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(new Vector3(1, 1, 0), Vector3.UnitZ, Vector4.One, Vector2.Zero)
        ];
        var primitive = new ScenePrimitive("triangle", vertices, [0, 1, 2],
                skinInfluences: omitInfluences ? null : influences ?? new SceneSkinInfluences(1, [0, 0, 0], [1, 1, 1]),
                morphTargets: morph
                    ? [new SceneMorphTarget("changed", [Vector3.UnitX, Vector3.UnitX, Vector3.UnitX])]
                    : null)
            { PointIndices = points ? new ScenePointIndices(2, [0, 1, 0]) : null };
        return new ModelDocument("synthetic", "projection", [new SceneDefinition("main", [0, meshNode])], nodes,
            [new SceneMesh("mesh", [primitive])],
            skins: [new SceneSkin("skin", Enumerable.Range(1, binds.Length), binds)], units: units);
    }
}
