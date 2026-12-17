// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks source immutability, exact domains, measured lowering, and explicit unsupported geometry.</summary>
public sealed class ModelGltfGeometryTests
{
    private static readonly SceneElementRef Target = new(SceneElementKind.Primitive, 7, 3);
    private static readonly float[] MergedDuplicateWeights = [1f, 0f];

    /// <summary>Lowering preserves duplicate positions, index winding, UV sets, tangents, colors, and eight influence slots.</summary>
    [Fact]
    public void ExactDomainsAndAllInfluencesRemainInOriginalOrder()
    {
        var vertices = Vertices();
        vertices[2] = vertices[2] with { Position = vertices[0].Position };
        var skin = new SceneSkinInfluences(8, Enumerable.Range(0, 24).Select(index => index % 8),
            Enumerable.Repeat(0.125f, 24));
        var tangents = new SceneTangents(Enumerable.Repeat(new Vector4(1, 0, 0, -1), 3));
        var uv1 = new SceneTextureCoordinates([new Vector2(-2, 3), new Vector2(4, 5), new Vector2(6, -7)],
            TestContext.Current.CancellationToken);
        var source = new ScenePrimitive("same position", vertices, [2, 0, 1], 2,
            skinInfluences: skin, tangents: tangents, additionalTextureCoordinates: [uv1]);

        var result = ModelGltfGeometry.Apply(source, Target, 1, TestContext.Current.CancellationToken);

        Assert.NotSame(source, result.Primitive);
        Assert.Equal(source.Vertices, result.Primitive.Vertices);
        Assert.Equal([2, 0, 1], result.Primitive.Indices);
        Assert.Equal(2, result.Primitive.MaterialIndex);
        Assert.Same(skin, result.Primitive.SkinInfluences);
        Assert.Equal(8, result.Primitive.SkinInfluences!.InfluencesPerVertex);
        Assert.Same(tangents, result.Primitive.Tangents);
        Assert.Same(uv1, Assert.Single(result.Primitive.AdditionalTextureCoordinates));
        Assert.All(result.Fidelity, row => Assert.Equal(Target, row.Target));
        Assert.All(result.Fidelity, row => Assert.Equal(ModelFidelityOutcome.Exact, row.Outcome));
        Assert.Equal(ModelGltfGeometry.Plan(source, Target, 1, TestContext.Current.CancellationToken), result.Fidelity);
    }

    /// <summary>Source topology is omitted explicitly while supported auxiliary data and primary-color handling stay separate.</summary>
    [Fact]
    public void SourceOnlyDeclarationsAreClearedWithoutClaimingPolygonCorrespondence()
    {
        var vertices = Vertices().Append(new SceneVertex(new Vector3(1, 1, 0), Vector3.UnitZ,
            new Vector4(0.2f, 0.3f, 0.4f, 1), Vector2.One)).ToArray();
        var attribute = new SceneAttributeStream("COLOR_0", "unknown", SceneAttributeDomain.Vertex,
            SceneAttributeComponentType.UInt8, 4, 4, new byte[16], true, SceneColorSpace.Srgb);
        var source = new ScenePrimitive("quad", vertices, [0, 1, 2, 0, 2, 3], extrasJson: "{\"opaque\":true}")
        {
            Faces = new SceneFaceList([4], [0, 1, 2, 3]),
            PointIndices = new ScenePointIndices(9, [0, 2, 5, 8]),
            Attributes = [attribute, attribute],
            PrimaryColorAttributeIndex = 1,
            Purpose = ScenePrimitivePurpose.Collision,
            NormalProvenance = new SceneNormalProvenance(SceneNormalProvenanceKind.Authored)
        };

        var result = ModelGltfGeometry.Apply(source, Target, 1, TestContext.Current.CancellationToken);

        Assert.Null(result.Primitive.Faces);
        Assert.Null(result.Primitive.PointIndices);
        Assert.Same(attribute, Assert.Single(result.Primitive.Attributes));
        Assert.Null(result.Primitive.PrimaryColorAttributeIndex);
        Assert.Null(result.Primitive.NormalProvenance);
        Assert.Contains("multitoolVertexAttributes", result.Primitive.ExtrasJson!, StringComparison.Ordinal);
        Assert.DoesNotContain("opaque", result.Primitive.ExtrasJson!, StringComparison.Ordinal);
        Assert.Equal(ScenePrimitivePurpose.Render, result.Primitive.Purpose);
        Assert.Equal(source.Vertices, result.Primitive.Vertices);
        Assert.Equal(1, source.Faces!.FaceCount);
        Assert.Equal(9, source.PointIndices!.PointCount);
        Assert.Equal(2, source.Attributes.Count);
        Assert.Equal(1, source.PrimaryColorAttributeIndex);
        Assert.Equal(ModelFidelityOutcome.Dropped, Row(result.Fidelity, "geometry/source-faces").Outcome);
        Assert.Contains("not established", Row(result.Fidelity, "geometry/source-faces").Description,
            StringComparison.Ordinal);
        Assert.Contains("unused points", Row(result.Fidelity, "geometry/source-points").Description,
            StringComparison.Ordinal);
        Assert.Equal(ModelFidelityOutcome.Exact, Row(result.Fidelity, "geometry/source-attributes/0").Outcome);
        Assert.Equal(ModelFidelityOutcome.Converted, Row(result.Fidelity, "geometry/source-attributes/1").Outcome);
        Assert.Equal("colors.srgb-float32", Row(result.Fidelity, "geometry/source-attributes/1").ReasonCode);
        Assert.Equal(ModelFidelityOutcome.Dropped,
            Row(result.Fidelity, "geometry/source-attributes/1/native-layout").Outcome);
        Assert.Contains("raw byte layout",
            Row(result.Fidelity, "geometry/source-attributes/1/native-layout").Description, StringComparison.Ordinal);
        Assert.Equal(ModelFidelityOutcome.Dropped, Row(result.Fidelity, "geometry/source-purpose").Outcome);
        Assert.Equal(ModelFidelityOutcome.Exact, Row(result.Fidelity, "geometry/triangles").Outcome);
    }

    /// <summary>Nonunit normals use bounded double normalization and leave unrelated vertex fields and source bits unchanged.</summary>
    [Fact]
    public void NormalizationMeasuresRoundedDirectionAndPreservesSource()
    {
        var vertices = Vertices();
        vertices[0] = vertices[0] with { Normal = new Vector3(2, 3, 4) };
        vertices[1] = vertices[1] with { Normal = new Vector3(float.MaxValue, float.MaxValue, 0) };
        var source = new ScenePrimitive("normals", vertices, [0, 1, 2]);

        var result = ModelGltfGeometry.Apply(source, Target, 1, TestContext.Current.CancellationToken);

        Assert.Equal(new Vector3(2, 3, 4), source.Vertices[0].Normal);
        for (var index = 0; index < vertices.Length; index++)
        {
            Assert.InRange(Math.Abs(result.Primitive.Vertices[index].Normal.LengthSquared() - 1), 0, 0.0001f);
            Assert.Equal(vertices[index].Position, result.Primitive.Vertices[index].Position);
            Assert.Equal(vertices[index].Color, result.Primitive.Vertices[index].Color);
            Assert.Equal(vertices[index].TexCoord, result.Primitive.Vertices[index].TexCoord);
        }

        var row = Row(result.Fidelity, "geometry/normals");
        Assert.Equal(ModelFidelityOutcome.Approximated, row.Outcome);
        Assert.Equal("degrees", row.Bounds!.Unit);
        Assert.True(row.Bounds.IsWithinLimit);
        Assert.Equal(ModelGltfGeometry.Plan(source, Target, 1, TestContext.Current.CancellationToken), result.Fidelity);
    }

    /// <summary>
    ///     Recoverable zero vertex normals use incident triangles with explicit loss, while flat geometry preserves its
    ///     mode.
    /// </summary>
    /// <param name="flat">Whether normals are deliberately unused by the source normal mode.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RecoverableZeroNormalsAreReconstructedUnlessTheDomainIsFlat(bool flat)
    {
        var source = new ScenePrimitive("zero", Vertices().Select(vertex => vertex with { Normal = Vector3.Zero }),
            [0, 1, 2], normalMode: flat ? SceneNormalMode.Flat : SceneNormalMode.Vertex);
        var plan = ModelGltfGeometry.Plan(source, Target, 1, TestContext.Current.CancellationToken);
        var result = ModelGltfGeometry.Apply(source, Target, 1, TestContext.Current.CancellationToken);

        if (flat)
        {
            Assert.Equal(SceneNormalMode.Flat, result.Primitive.NormalMode);
            Assert.All(result.Primitive.Vertices, vertex => Assert.Equal(Vector3.Zero, vertex.Normal));
            Assert.Equal(ModelFidelityOutcome.Exact, Row(plan, "geometry/normals").Outcome);
        }
        else
        {
            var normals = Row(plan, "geometry/normals");
            Assert.Equal(ModelFidelityOutcome.Degraded, normals.Outcome);
            Assert.Equal("geometry.zero-normals-reconstructed", normals.ReasonCode);
            Assert.Null(normals.Bounds);
            Assert.All(result.Primitive.Vertices, vertex => Assert.Equal(Vector3.UnitZ, vertex.Normal));
        }

        Assert.Equal(plan, result.Fidelity);
        Assert.All(source.Vertices, vertex => Assert.Equal(Vector3.Zero, vertex.Normal));
    }

    /// <summary>Weight classification measures the original sum rather than falsely measuring the normalized result.</summary>
    /// <param name="weight">One of two identical source weights.</param>
    /// <param name="within">Whether its original sum error meets the accepted one-over-255 bound.</param>
    [Theory]
    [InlineData(0.4995f, true)]
    [InlineData(0.51f, false)]
    public void WeightNormalizationUsesOriginalSumBound(float weight, bool within)
    {
        var skin = new SceneSkinInfluences(2, [3, 1, 3, 1, 3, 1], Enumerable.Repeat(weight, 6));
        var source = new ScenePrimitive("weights", Vertices(), [0, 1, 2], skinInfluences: skin);

        var result = ModelGltfGeometry.Apply(source, Target, 1, TestContext.Current.CancellationToken);

        Assert.Equal(skin.JointIndices, result.Primitive.SkinInfluences!.JointIndices);
        Assert.All(result.Primitive.SkinInfluences.Weights, value => Assert.Equal(0.5f, value));
        Assert.All(skin.Weights, value => Assert.Equal(weight, value));
        var row = Row(result.Fidelity, "geometry/skin-weights");
        Assert.Equal(within ? ModelFidelityOutcome.Approximated : ModelFidelityOutcome.Degraded, row.Outcome);
        Assert.Equal(Math.Abs(2.0 * weight - 1), row.Bounds!.ObservedError);
        Assert.Equal(1.0 / 255, row.Bounds.MaximumError);
        Assert.Equal(ModelGltfGeometry.Plan(source, Target, 1, TestContext.Current.CancellationToken), result.Fidelity);
    }

    /// <summary>Unsupported influences cannot become fabricated positive weights or silently merged or dropped slots.</summary>
    /// <remarks>
    ///     The negative case puts its negative weight on the joint that also carries the positive one, which would have
    ///     to be clamped. A negative weight on a joint no positive lane uses is a signed lane, lowered explicitly and measured
    ///     (<c>ModelGltfSignedLaneTests</c>). Two positive lanes on one joint are no longer refused: they are merged with a
    ///     reported row (<see cref="DuplicatePositiveJointLanesAreMergedExactly" />).
    /// </remarks>
    /// <param name="kind">The unsupported source condition.</param>
    [Theory]
    [InlineData("negative")]
    [InlineData("zero")]
    [InlineData("underflow")]
    public void InvalidWeightsAreExplicitAndApplicationRejectsThem(string kind)
    {
        float[] pair = kind switch
        {
            "negative" => [-0.1f, 1.1f],
            "zero" => [0, 0],
            "underflow" => [float.Epsilon, float.MaxValue],
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        var joints = kind is "negative" ? new[] { 0, 0 } : [0, 1];
        var skin = new SceneSkinInfluences(2, Enumerable.Range(0, 3).SelectMany(_ => joints),
            Enumerable.Range(0, 3).SelectMany(_ => pair));
        var source = new ScenePrimitive("unsupported", Vertices(), [0, 1, 2], skinInfluences: skin);

        Assert.Equal(ModelFidelityOutcome.Degraded, Row(ModelGltfGeometry.Plan(source, Target, 1,
            TestContext.Current.CancellationToken), "geometry/skin-weights").Outcome);
        Assert.Throws<InvalidDataException>(() => ModelGltfGeometry.Apply(source, Target, 1,
            TestContext.Current.CancellationToken));
        Assert.Equal(Enumerable.Range(0, 3).SelectMany(_ => pair), skin.Weights);
    }

    /// <summary>
    ///     The former duplicate refusal case: two positive lanes on one joint, which glTF forbids, are merged into the
    ///     first slot, the later slot keeps its joint with weight 0, and the source lanes are unchanged. The sum is
    ///     exactly one, so normalization stays Exact while the merge row is Converted.
    /// </summary>
    /// <remarks><c>ModelGltfDuplicateJointTests</c> covers rounded merges and the refusals beside the merge.</remarks>
    [Fact]
    public void DuplicatePositiveJointLanesAreMergedExactly()
    {
        float[] pair = [0.5f, 0.5f];
        int[] joints = [0, 0];
        var skin = new SceneSkinInfluences(2, Enumerable.Range(0, 3).SelectMany(_ => joints),
            Enumerable.Range(0, 3).SelectMany(_ => pair));
        var source = new ScenePrimitive("duplicate", Vertices(), [0, 1, 2], skinInfluences: skin);

        var result = ModelGltfGeometry.Apply(source, Target, 1, TestContext.Current.CancellationToken);

        var written = result.Primitive.SkinInfluences!;
        Assert.Equal(Enumerable.Range(0, 3).SelectMany(_ => MergedDuplicateWeights), written.Weights);
        Assert.Equal(skin.JointIndices, written.JointIndices);
        Assert.Equal(ModelFidelityOutcome.Exact, Row(result.Fidelity, "geometry/skin-weights").Outcome);
        var merge = Row(result.Fidelity, "geometry/skin-weights-duplicate-joints");
        Assert.Equal(ModelFidelityOutcome.Converted, merge.Outcome);
        Assert.Equal("geometry.skin-weights-duplicate-joints-merged", merge.ReasonCode);
        Assert.Equal(ModelGltfGeometry.Plan(source, Target, 1, TestContext.Current.CancellationToken), result.Fidelity);
        Assert.Equal(Enumerable.Range(0, 3).SelectMany(_ => pair), skin.Weights);
    }

    /// <summary>
    ///     Absolute integer targets lower exactly while relative targets and direction deltas preserve their order and
    ///     values.
    /// </summary>
    [Fact]
    public void AbsoluteIntegerMorphsRetainAllDirectionDeltasAndExactIdentity()
    {
        Vector3[] normalDeltas = [new(0.1f, 0, 0), Vector3.Zero, new(0, 0.2f, 0)];
        Vector3[] tangentDeltas = [Vector3.Zero, new(0, 0.1f, 0), Vector3.Zero];
        var relative = new SceneMorphTarget("same", [Vector3.UnitX, Vector3.Zero, Vector3.UnitY]);
        var absolute = new SceneMorphTarget("same", [], normalDeltas, tangentDeltas,
            [new Vector3(2, 3, 4), new Vector3(5, 6, 7), new Vector3(8, 9, 10)]);
        var source = new ScenePrimitive("morphs", Vertices(), [0, 1, 2], morphTargets: [relative, absolute],
            tangents: new SceneTangents(Enumerable.Repeat(new Vector4(1, 0, 0, 1), 3)));

        var result = ModelGltfGeometry.Apply(source, Target, 0.0254, TestContext.Current.CancellationToken);

        Assert.Same(relative, result.Primitive.MorphTargets[0]);
        var lowered = result.Primitive.MorphTargets[1];
        Assert.Null(lowered.AbsolutePositions);
        Assert.Equal(normalDeltas, lowered.NormalDeltas);
        Assert.Equal(tangentDeltas, lowered.TangentDeltas);
        for (var index = 0; index < source.Vertices.Count; index++)
        {
            Assert.Equal(absolute.AbsolutePositions![index],
                source.Vertices[index].Position + lowered.PositionDeltas[index]);
        }

        var identity = new SceneElementRef(SceneElementKind.MorphTarget, 7, 3, 1);
        var rows = result.Fidelity.Where(row => row.Target == identity).ToArray();
        Assert.Equal(2, rows.Length);
        Assert.All(rows, row => Assert.Equal(ModelFidelityOutcome.Converted, row.Outcome));
        Assert.All(rows, row => Assert.Equal(0, row.Bounds!.ObservedError));
        Assert.NotNull(absolute.AbsolutePositions);
        Assert.Empty(absolute.PositionDeltas);
        Assert.Equal(ModelGltfGeometry.Plan(source, Target, 0.0254, TestContext.Current.CancellationToken),
            result.Fidelity);
    }

    /// <summary>Float32 morphs distinguish exact observed reconstruction from unsupported claims of integer-source conversion.</summary>
    [Fact]
    public void FloatMorphReconstructionHasMeasuredApproximationRows()
    {
        var vertices = Vertices().Select(vertex => vertex with { Position = new Vector3(0.1f) }).ToArray();
        var absolute = new SceneMorphTarget("float", [], absolutePositions: Enumerable.Repeat(new Vector3(0.2f), 3));
        var result = ModelGltfGeometry.Apply(new ScenePrimitive("float", vertices, [0, 1, 2], morphTargets: [absolute]),
            Target, 1, TestContext.Current.CancellationToken);

        Assert.All(result.Fidelity.Where(row => row.Target.Kind == SceneElementKind.MorphTarget), row =>
        {
            Assert.Equal(ModelFidelityOutcome.Approximated, row.Outcome);
            Assert.True(row.Bounds!.IsWithinLimit);
            Assert.Equal(0, row.Bounds.ObservedError);
        });
    }

    /// <summary>Morph reconstruction measures the actual float32 sum and output scale; a rounded delta alone is insufficient.</summary>
    /// <param name="scale">The output meters per source unit.</param>
    [Theory]
    [InlineData(0.00001)]
    [InlineData(100)]
    public void InexactMorphReconstructionRecordsUlpAndScaledPosition(double scale)
    {
        var vertices = Vertices().Select(vertex => vertex with { Position = new Vector3(100000000, 0, 0) });
        var absolute = new SceneMorphTarget("rounded", [], absolutePositions: Enumerable.Repeat(Vector3.UnitX, 3));
        var source = new ScenePrimitive("rounded", vertices, [0, 1, 2], morphTargets: [absolute]);

        var result = ModelGltfGeometry.Apply(source, Target, scale, TestContext.Current.CancellationToken);

        var position = Row(result.Fidelity, "geometry/morph-positions");
        var rounding = Row(result.Fidelity, "geometry/morph-rounding");
        Assert.Equal(ModelFidelityOutcome.Degraded, position.Outcome);
        Assert.Equal(ModelFidelityOutcome.Degraded, rounding.Outcome);
        Assert.Equal(scale, position.Bounds!.ObservedError);
        Assert.True(rounding.Bounds!.ObservedError > 0.5);
        Assert.Equal(Vector3.Zero, source.Vertices[0].Position + result.Primitive.MorphTargets[0].PositionDeltas[0]);
        Assert.Equal(Vector3.UnitX, absolute.AbsolutePositions![0]);
    }

    /// <summary>Overflowing morph deltas are not replaced with zeros or infinities.</summary>
    [Fact]
    public void UnrepresentableMorphDeltaIsRejected()
    {
        var vertices = Vertices().Select(vertex => vertex with { Position = new Vector3(float.MaxValue, 0, 0) });
        var absolute = new SceneMorphTarget("overflow", [],
            absolutePositions: Enumerable.Repeat(new Vector3(-float.MaxValue, 0, 0), 3));
        var source = new ScenePrimitive("overflow", vertices, [0, 1, 2], morphTargets: [absolute]);

        var plan = ModelGltfGeometry.Plan(source, Target, 1, TestContext.Current.CancellationToken);

        Assert.Equal("geometry.absolute-morph-unrepresentable", Row(plan, "geometry/morph-positions").ReasonCode);
        Assert.Null(Row(plan, "geometry/morph-positions").Bounds!.ObservedError);
        Assert.Throws<InvalidDataException>(() => ModelGltfGeometry.Apply(source, Target, 1,
            TestContext.Current.CancellationToken));
    }

    /// <summary>Normalizing the base does not falsely claim a bound for arbitrary weighted normal morph deformation.</summary>
    [Fact]
    public void NormalMorphLimitationRemainsExplicitAfterBaseNormalization()
    {
        var delta = new SceneMorphTarget("normal", Enumerable.Repeat(Vector3.Zero, 3),
            Enumerable.Repeat(Vector3.UnitX, 3));
        var source = new ScenePrimitive("normal",
            Vertices().Select(vertex => vertex with { Normal = 2 * Vector3.UnitZ }),
            [0, 1, 2], morphTargets: [delta]);

        var result = ModelGltfGeometry.Apply(source, Target, 1, TestContext.Current.CancellationToken);

        Assert.Same(delta, result.Primitive.MorphTargets[0]);
        Assert.Equal(ModelFidelityOutcome.Degraded, Row(result.Fidelity, "geometry/morph-normal-deformation").Outcome);
        Assert.Equal(ModelFidelityOutcome.Approximated, Row(result.Fidelity, "geometry/normals").Outcome);
    }

    /// <summary>Rounded and extreme finite tangent directions normalize without rewriting accepted lanes or source values.</summary>
    /// <param name="x">The nonunit source direction's X component.</param>
    /// <param name="y">The nonunit source direction's Y component.</param>
    /// <param name="z">The nonunit source direction's Z component.</param>
    [Theory]
    [InlineData(0.70703125f, 0.70703125f, 0)]
    [InlineData(2, 0, 0)]
    [InlineData(float.MaxValue, float.MaxValue, 0)]
    [InlineData(float.Epsilon, 0, 0)]
    public void TangentNormalizationMeasuresDirectionAndPreservesSource(float x, float y, float z)
    {
        Vector4[] values = [new(x, y, z, -1), new(1.00002f, -0.0f, 0, 1), new(0, 1, 0, -1)];
        var tangents = new SceneTangents(values);
        var source = new ScenePrimitive("tangents", Vertices(), [2, 0, 1], tangents: tangents);

        var result = ModelGltfGeometry.Apply(source, Target, 1, TestContext.Current.CancellationToken);

        Assert.NotSame(tangents, result.Primitive.Tangents);
        var lowered = result.Primitive.Tangents!.Values;
        var normalized = new Vector3(lowered[0].X, lowered[0].Y, lowered[0].Z);
        Assert.InRange(Math.Abs(normalized.LengthSquared() - 1), 0, 0.0001f);
        Assert.Equal(values.Select(value => value.W), lowered.Select(value => value.W));
        Assert.Equal(values[1], lowered[1]);
        Assert.Equal(BitConverter.SingleToInt32Bits(values[1].Y), BitConverter.SingleToInt32Bits(lowered[1].Y));
        Assert.Equal(values[2], lowered[2]);
        Assert.Equal(values, tangents.Values);
        Assert.Equal(source.Vertices, result.Primitive.Vertices);
        Assert.Equal(source.Indices, result.Primitive.Indices);
        var row = Row(result.Fidelity, "geometry/tangents");
        Assert.Equal(ModelFidelityOutcome.Approximated, row.Outcome);
        Assert.Equal("geometry.tangents-normalized", row.ReasonCode);
        Assert.Equal("tangent direction", row.Bounds!.Domain);
        Assert.Equal("degrees", row.Bounds.Unit);
        Assert.Equal(0.1, row.Bounds.MaximumError);
        Assert.True(row.Bounds.IsWithinLimit);
        Assert.Equal(ModelGltfGeometry.Plan(source, Target, 1, TestContext.Current.CancellationToken), result.Fidelity);
    }

    /// <summary>Very small float32 direction changes remain measurable instead of rounding a normalized dot product to one.</summary>
    [Fact]
    public void NormalAndTangentDirectionBoundsRetainTinyNonzeroErrors()
    {
        var direction = new Vector3(3, 0.0001f, 0);
        var source = new ScenePrimitive("small direction error",
            Vertices().Select(vertex => vertex with { Normal = direction }),
            [0, 1, 2], tangents: new SceneTangents(Enumerable.Repeat(new Vector4(direction, -1), 3)));

        var result = ModelGltfGeometry.Apply(source, Target, 1, TestContext.Current.CancellationToken);

        Assert.InRange(Row(result.Fidelity, "geometry/normals").Bounds!.ObservedError!.Value, double.Epsilon,
            0.0000001);
        Assert.InRange(Row(result.Fidelity, "geometry/tangents").Bounds!.ObservedError!.Value, double.Epsilon,
            0.0000001);
        Assert.Equal(ModelGltfGeometry.Plan(source, Target, 1, TestContext.Current.CancellationToken), result.Fidelity);
    }

    /// <summary>Existing tangent tolerance remains an exact path, including morphs based on those unchanged components.</summary>
    [Fact]
    public void TangentsWithinExistingToleranceRemainExact()
    {
        var tangents = new SceneTangents(Enumerable.Repeat(new Vector4(1.00002f, -0.0f, 0, -1), 3));
        var delta = new SceneMorphTarget("tangent", Enumerable.Repeat(Vector3.Zero, 3),
            tangentDeltas: Enumerable.Repeat(Vector3.UnitY, 3));
        var source = new ScenePrimitive("tolerance", Vertices(), [0, 1, 2], morphTargets: [delta], tangents: tangents);

        var result = ModelGltfGeometry.Apply(source, Target, 1, TestContext.Current.CancellationToken);

        Assert.Same(tangents, result.Primitive.Tangents);
        Assert.Same(delta, result.Primitive.MorphTargets[0]);
        var row = Row(result.Fidelity, "geometry/tangents");
        Assert.Equal(ModelFidelityOutcome.Exact, row.Outcome);
        Assert.Equal("geometry.tangents-preserved", row.ReasonCode);
        Assert.Null(row.Bounds);
        Assert.DoesNotContain(result.Fidelity, value => value.FeatureId == "geometry/morph-tangent-deformation");
        Assert.Equal(ModelGltfGeometry.Plan(source, Target, 1, TestContext.Current.CancellationToken), result.Fidelity);
    }

    /// <summary>
    ///     Base tangent repair retains every morph direction delta and reports its unbounded weighted deformation
    ///     separately.
    /// </summary>
    /// <param name="absolute">Whether the same morph also requires absolute position lowering.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TangentMorphLimitationRemainsExplicitAfterBaseNormalization(bool absolute)
    {
        var vertices = Vertices().Select(vertex => vertex with { Normal = 2 * Vector3.UnitZ }).ToArray();
        Vector3[] positions = [Vector3.UnitX, Vector3.UnitY, Vector3.Zero];
        Vector3[] normalDeltas = [Vector3.UnitX, Vector3.Zero, Vector3.UnitY];
        Vector3[] tangentDeltas = [Vector3.UnitY, Vector3.UnitZ, Vector3.Zero];
        var delta = new SceneMorphTarget("directions", absolute ? [] : positions, normalDeltas, tangentDeltas,
            absolute ? positions : null);
        var source = new ScenePrimitive("tangent morph", vertices, [0, 1, 2], morphTargets: [delta],
            tangents: new SceneTangents(Enumerable.Repeat(new Vector4(2, 0, 0, -1), 3)));

        var result = ModelGltfGeometry.Apply(source, Target, 1, TestContext.Current.CancellationToken);

        var lowered = result.Primitive.MorphTargets[0];
        Assert.Equal(normalDeltas, lowered.NormalDeltas);
        Assert.Equal(tangentDeltas, lowered.TangentDeltas);
        Assert.Equal(normalDeltas, delta.NormalDeltas);
        Assert.Equal(tangentDeltas, delta.TangentDeltas);
        Assert.Equal(positions, absolute ? delta.AbsolutePositions : delta.PositionDeltas);
        var row = Row(result.Fidelity, "geometry/morph-tangent-deformation");
        Assert.Equal(new SceneElementRef(SceneElementKind.MorphTarget, 7, 3, 0), row.Target);
        Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
        Assert.Equal("geometry.normalized-base-tangent-morph-unbounded", row.ReasonCode);
        Assert.Null(row.Bounds);
        Assert.Equal(ModelFidelityOutcome.Degraded, Row(result.Fidelity, "geometry/morph-normal-deformation").Outcome);
        Assert.Equal(ModelFidelityOutcome.Approximated, Row(result.Fidelity, "geometry/tangents").Outcome);
        Assert.Equal(ModelGltfGeometry.Plan(source, Target, 1, TestContext.Current.CancellationToken), result.Fidelity);
    }

    /// <summary>Absent tangent directions and handedness cannot silently receive guessed repairs.</summary>
    /// <param name="x">The source tangent length along X.</param>
    /// <param name="w">The source handedness value.</param>
    [Theory]
    [InlineData(0, 1)]
    [InlineData(float.NaN, 1)]
    [InlineData(float.PositiveInfinity, 1)]
    [InlineData(1, 0)]
    [InlineData(1, 0.999f)]
    [InlineData(1, float.NaN)]
    public void UnsupportedTangentBasisIsNotInvented(float x, float w)
    {
        var source = new ScenePrimitive("tangent", Vertices(), [0, 1, 2],
            tangents: new SceneTangents(Enumerable.Repeat(new Vector4(x, 0, 0, w), 3)));

        var plan = ModelGltfGeometry.PlanDetailed(source, Target, 1, TestContext.Current.CancellationToken);

        Assert.False(plan.IsSupported);
        var row = Row(plan.Fidelity, "geometry/tangents");
        Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
        Assert.Equal("geometry.tangent-basis-unsupported", row.ReasonCode);
        Assert.Null(row.Bounds);
        Assert.Throws<InvalidDataException>(() => ModelGltfGeometry.Apply(source, Target, 1,
            TestContext.Current.CancellationToken));
    }

    /// <summary>Cancellation and invalid target or scale fail before a derived primitive can be returned.</summary>
    [Fact]
    public void CancellationAndInvalidArgumentsDoNotPublishGeometry()
    {
        var source = new ScenePrimitive("triangle", Vertices(), [0, 1, 2]);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.Cancel();

        Assert.Throws<OperationCanceledException>(() => ModelGltfGeometry.Plan(source, Target, 1, cancellation.Token));
        Assert.Throws<OperationCanceledException>(() => ModelGltfGeometry.Apply(source, Target, 1, cancellation.Token));
        Assert.Throws<ArgumentException>(() => ModelGltfGeometry.Plan(source,
            new SceneElementRef(SceneElementKind.Mesh, 7), 1,
            TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() => ModelGltfGeometry.Plan(source, Target, double.PositiveInfinity,
            TestContext.Current.CancellationToken));
    }

    /// <summary>Creates three distinct colored vertices with exact unit normals and nontrivial UV0.</summary>
    /// <returns>A caller-owned vertex array for controlled source variations.</returns>
    private static SceneVertex[] Vertices()
    {
        return
        [
            new SceneVertex(Vector3.Zero, Vector3.UnitZ, new Vector4(0.25f, 0.5f, 0.75f, 1), new Vector2(-1, 2)),
            new SceneVertex(Vector3.UnitX, Vector3.UnitZ, new Vector4(0.5f, 0.25f, 1, 0.5f), new Vector2(3, 4)),
            new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, new Vector2(5, -6))
        ];
    }

    /// <summary>Selects the unique expected feature row independently of source display names.</summary>
    /// <param name="rows">The bounded planned or applied evidence.</param>
    /// <param name="feature">The exact feature-instance identifier.</param>
    /// <returns>The single matching row, failing the test on omission or duplication.</returns>
    private static ModelFidelityRow Row(IReadOnlyList<ModelFidelityRow> rows, string feature)
    {
        return Assert.Single(rows, row => row.FeatureId == feature);
    }
}
