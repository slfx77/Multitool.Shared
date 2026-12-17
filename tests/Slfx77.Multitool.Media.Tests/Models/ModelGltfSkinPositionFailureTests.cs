// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks precise failure-only skin context without changing checked traversal or exception identity.</summary>
public sealed class ModelGltfSkinPositionFailureTests
{
    private static readonly int[] OriginalNodes = [1, 2, 3, 4];
    private static readonly int[] FailedJoints = [0, 1, 1, 0];
    private static readonly int[] FailedJointNodes = [3, 1, 1, 3];
    private static readonly float NegativeZero = BitConverter.Int32BitsToSingle(int.MinValue);
    private static readonly float[] FailedWeights = [.75f, -.25f, 0, NegativeZero];
    private static readonly float[] WrittenWeights = [1, 0, 0, NegativeZero];

    /// <summary>The first excessive skin point retains original identities, all slots and its unchanged admission exception.</summary>
    [Fact]
    public void PositionRefusalCapturesTheActualFirstFailingVertexAndStopsTraversal()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Fixture(false, true, token);
        var errors = new ModelGltfHierarchyErrors(OriginalNodes.Length);
        var callbacks = 0;
        NotSupportedException? original = null;
        var actual = Assert.Throws<NotSupportedException>(() => errors.AccumulateChecked(fixture.Geometry,
            fixture.Nodes, fixture.Output, index =>
            {
                callbacks++;
                try
                {
                    errors.RequireNodeWithinLimit(index, OriginalNodes[index], new ModelConvertOptions(), token,
                        7, (.25f, .5f));
                }
                catch (NotSupportedException failure)
                {
                    original = failure;
                    throw;
                }
            }, token));

        Assert.Same(original, actual);
        Assert.Contains("Node 2 exceeds the complete skinned output-position allowance", actual.Message,
            StringComparison.Ordinal);
        Assert.Contains("animation 7, source interval=[0.25, 0.5]", actual.Message, StringComparison.Ordinal);
        Assert.Equal(9,
            callbacks); // Four rigid origins, three first-primitive points, then second-primitive vertices zero and one.
        Assert.Equal(0d, errors.Skin[3]);
        Assert.All(errors.Directions, static error => Assert.Equal(0d, error));
        var context = Context(actual);
        Assert.Equal("skin-position", context["kind"]);
        Assert.Equal(1, context["compactNode"]);
        Assert.Equal(2, context["node"]);
        Assert.Equal(1, context["mesh"]);
        Assert.Equal(1, context["primitive"]);
        Assert.Equal(1, context["vertex"]);
        Assert.Equal(1, context["skin"]);
        Assert.Equal(FailedJoints, Assert.IsType<int[]>(context["paletteJointIndices"]));
        Assert.Equal(FailedJointNodes, Assert.IsType<int[]>(context["sourceJointNodes"]));
        Assert.Equal(FailedWeights, Assert.IsType<float[]>(context["sourceWeights"]));
        Assert.Equal(WrittenWeights, Assert.IsType<float[]>(context["writtenWeights"]));
        Assert.Equal(int.MinValue, BitConverter.SingleToInt32Bits(Assert.IsType<float[]>(context["sourceWeights"])[3]));
        var position = fixture.Source.Meshes[1].Primitives[1].Vertices[1].Position;
        var storedPosition = Assert.IsType<float[]>(context["position"]);
        var combined = Assert.IsType<double[]>(context["combinedAxisErrors"]);
        // Both joint palettes are identity: original weights total one half, while written weights total one.
        var source = .5f * position;
        var written = position;
        for (var axis = 0; axis < 3; axis++)
        {
            Assert.Equal(position[axis], storedPosition[axis]);
            Assert.True(Math.Abs((double)source[axis] - written[axis]) <= combined[axis]);
        }

        Assert.Equal(errors.Skin[1], Assert.IsType<double>(context["vertexBound"]));
        Assert.Equal(3, Assert.IsType<double[]>(context["sourceAxisErrors"]).Length);
        Assert.Equal(3, Assert.IsType<double[]>(context["destinationAxisErrors"]).Length);
        Assert.Contains(Assert.IsType<double[]>(context["weightAxisErrors"]), static error => error > 0);
    }

    /// <summary>Reusing caller scratch after attachment cannot change the captured point, slots or arithmetic evidence.</summary>
    [Fact]
    public void FailureContextOwnsItsScratchSnapshots()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Fixture(false, true, token);
        var hierarchy = SceneHierarchyArithmeticCertificate.Enclose(fixture.Nodes, fixture.Output, token);
        var palette = SceneSkinPositionCertificate.Prepare([hierarchy[2], hierarchy[0]],
            [Matrix4x4.Identity, Matrix4x4.Identity], fixture.Output, token);
        var joints = FailedJoints.ToArray();
        var sourceWeights = FailedWeights.ToArray();
        var writtenWeights = WrittenWeights.ToArray();
        var point = fixture.Source.Meshes[1].Primitives[1].Vertices[1].Position;
        var proof = SceneSkinPositionCertificate.Enclose(palette, joints, sourceWeights, writtenWeights, point, token);
        var failure = new NotSupportedException("Preserved callback failure.");
        failure.Data["existing"] = 42;
        ModelGltfSkinPositionFailure.Attach(failure, fixture.Source, (1, 2, 1, 1, 1), joints, sourceWeights,
            writtenWeights, proof);
        Array.Fill(joints, int.MaxValue);
        Array.Fill(sourceWeights, float.NaN);
        Array.Fill(writtenWeights, float.PositiveInfinity);

        var context = Context(failure);
        Assert.Equal(FailedJoints, Assert.IsType<int[]>(context["paletteJointIndices"]));
        Assert.Equal(FailedWeights, Assert.IsType<float[]>(context["sourceWeights"]));
        Assert.Equal(WrittenWeights, Assert.IsType<float[]>(context["writtenWeights"]));
        Assert.Equal(proof.Position.SourceArithmeticErrors, Assert.IsType<double[]>(context["sourceAxisErrors"]));
        Assert.Equal(proof.Position.DestinationErrors, Assert.IsType<double[]>(context["destinationAxisErrors"]));
        Assert.Equal(proof.WeightConversionAxisErrors, Assert.IsType<double[]>(context["weightAxisErrors"]));
        Assert.Equal(proof.Position.MaximumAbsoluteAxisErrors, Assert.IsType<double[]>(context["combinedAxisErrors"]));
        Assert.Equal(42, failure.Data["existing"]);
        Assert.Equal("Preserved callback failure.", failure.Message);
    }

    /// <summary>
    ///     Direction refusal and position cancellation keep their original exceptions without misleading position
    ///     context.
    /// </summary>
    /// <param name="cancelPosition">
    ///     Throws cancellation from the first position callback instead of refusing its following
    ///     direction.
    /// </param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OtherCallbackFailuresDoNotReceiveSkinPositionContext(bool cancelPosition)
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Fixture(true, false, token);
        var errors = new ModelGltfHierarchyErrors(OriginalNodes.Length);
        Exception expected = cancelPosition
            ? new OperationCanceledException(token)
            : new NotSupportedException("Direction refusal.");
        var stoppingCallback = cancelPosition ? 5 : 6;
        var callbacks = 0;
        var actual = Record.Exception(() => errors.AccumulateChecked(fixture.Geometry, fixture.Nodes, fixture.Output,
            _ =>
            {
                callbacks++;
                if (callbacks == stoppingCallback)
                {
                    throw expected;
                }
            }, token));

        Assert.Same(expected, actual);
        Assert.Equal(stoppingCallback, callbacks);
        Assert.False(expected.Data.Contains(ModelGltfSkinPositionFailure.DataKey));
        Assert.Equal(0d, errors.Skin[3]);
    }

    /// <summary>Reads the owned context from the unchanged callback exception.</summary>
    /// <param name="failure">The rejected point's exception.</param>
    /// <returns>The typed scalar and array snapshot dictionary.</returns>
    private static Dictionary<string, object> Context(Exception failure)
    {
        return Assert.IsType<Dictionary<string, object>>(failure.Data[ModelGltfSkinPositionFailure.DataKey]);
    }

    /// <summary>
    ///     Prepares duplicate-labeled skin occurrences with nontrivial original identities and one optionally changed
    ///     vertex.
    /// </summary>
    /// <param name="lit">Whether each skin point is followed by a direction callback.</param>
    /// <param name="changedWeight">Whether the second primitive's second vertex has a permitted signed weight conversion.</param>
    /// <param name="token">Cancellation during draw and hierarchy preparation.</param>
    /// <returns>The source and matching compact geometry, locals and output context.</returns>
    private static (ModelDocument Source, ModelGltfHierarchyGeometry Geometry, SceneHierarchyConversionNode[] Nodes,
        SceneHierarchyOutputTransform Output) Fixture(bool lit, bool changedWeight, CancellationToken token)
    {
        var first = Primitive(false);
        var second = Primitive(changedWeight);
        var document = new ModelDocument("fixture", "skin-position failure context",
            [new SceneDefinition("scene", OriginalNodes)],
            [
                new SceneNode("duplicate", Matrix4x4.Identity), new SceneNode("duplicate", Matrix4x4.Identity),
                new SceneNode("duplicate", Matrix4x4.Identity, meshIndex: 1, skinIndex: 1),
                new SceneNode("duplicate", Matrix4x4.Identity),
                new SceneNode("duplicate", Matrix4x4.Identity, meshIndex: 1, skinIndex: 1)
            ],
            [new SceneMesh("unused", [first]), new SceneMesh("drawn", [first, second])],
            [new SceneMaterial("material", Vector4.One, unlit: !lit)],
            skins:
            [
                new SceneSkin("unused", [1], [Matrix4x4.Identity]),
                new SceneSkin("drawn", [3, 1], [Matrix4x4.Identity, Matrix4x4.Identity])
            ]);
        var layers = ModelGltfLayers.Plan(document, new ModelLayerSelection(), token);
        var draw = ModelGltfDrawSelection.Plan(document, layers, token);
        var geometry = ModelGltfHierarchyGeometry.Prepare(document, draw, OriginalNodes,
            new Dictionary<int, int> { [1] = 0, [2] = 1, [3] = 2, [4] = 3 }, 1, token);
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var nodes = new SceneHierarchyConversionNode[OriginalNodes.Length];
        for (var index = 0; index < nodes.Length; index++)
        {
            nodes[index] = new SceneHierarchyConversionNode(null, identity, new double[16], [identity]);
        }

        return (document, geometry, nodes, new SceneHierarchyOutputTransform(identity, identity, new double[16]));
    }

    /// <summary>Creates three authored points, retaining duplicate and signed-zero influence lanes.</summary>
    /// <param name="changedWeight">Whether vertex one carries the signed conversion used by the refusal fixture.</param>
    /// <returns>An owned triangle with four retained influence slots per vertex.</returns>
    private static ScenePrimitive Primitive(bool changedWeight)
    {
        float[] weights = [1, 0, 0, NegativeZero, 1, 0, 0, NegativeZero, 1, 0, 0, NegativeZero];
        if (changedWeight)
        {
            FailedWeights.CopyTo(weights, 4);
        }

        return new ScenePrimitive("triangle",
            [
                new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                new SceneVertex(new Vector3(.01f, .02f, .03f), Vector3.UnitZ, Vector4.One, Vector2.UnitX),
                new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
            ], [0, 1, 2], 0,
            skinInfluences: new SceneSkinInfluences(4, [0, 1, 1, 0, 0, 1, 1, 0, 0, 1, 1, 0], weights));
    }
}
