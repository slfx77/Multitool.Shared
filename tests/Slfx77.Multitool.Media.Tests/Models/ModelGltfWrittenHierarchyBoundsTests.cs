// SPDX-License-Identifier: 0BSD

using System.Numerics;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks actual written helper hierarchies against encoded GLB playback and synchronized raw source ranges.</summary>
public sealed class ModelGltfWrittenHierarchyBoundsTests
{
    private static readonly int[] SelectedNodes = [0, 3];
    private static readonly int[] FirstNode = [0];
    private static readonly (float First, float Last)[] Windows =
        [(.25f, .75f), (.5f, .5f), (.5f, MathF.BitIncrement(.5f)), (MathF.BitDecrement(.5f), .5f)];

    /// <summary>Explicit identities, helper order, coordinate scale and adjacent STEP ownership survive actual GLB encoding.</summary>
    [Fact]
    public void EncodedHelperWorldsStayInsideSynchronizedSourceCertificates()
    {
        var token = TestContext.Current.CancellationToken;
        var written = Written();
        var model = Encode(written);
        var output = Output(2);
        var source = Source();
        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        Assert.Equal(written.Nodes.Count, model.LogicalNodes.Count);
        Assert.Equal(model.LogicalNodes[0].Name, model.LogicalNodes[3].Name);
        Assert.Equal(model.LogicalAnimations[0].Name, model.LogicalAnimations[1].Name);
        Assert.Equal(Matrix4x4.CreateScale(2), model.LogicalNodes[4].LocalMatrix);

        foreach (var window in Windows)
        {
            // Source clip zero and written clip one are explicit identities despite their duplicate names.
            var raw = SceneSourcePoseBounds.Enclose(evaluator, 0, window.First, window.Last, cancellationToken: token);
            var destination = ModelGltfWrittenHierarchyBounds.Enclose(written, SelectedNodes, 1,
                window.First, window.Last, output, token);
            Assert.Equal(2, destination.Count);
            Assert.Equal(1, destination[0].ParentIndex);
            Assert.Null(destination[1].ParentIndex);
            Assert.Equal(3, destination[0].DestinationFactors.Count);
            Assert.Single(destination[1].DestinationFactors);
            var certificate = SceneHierarchyArithmeticCertificate.EncloseSourceWorlds(raw.WorldMatrices, destination, output, token);
            for (var sample = 0; sample <= 16; sample++)
            {
                var seconds = (float)((double)window.First + ((double)window.Last - window.First) * sample / 16);
                evaluator.EvaluateClip(pose, 0, seconds, token);
                var animation = model.LogicalAnimations[1];
                for (var factor = 0; factor < 3; factor++)
                    AssertInside(model.LogicalNodes[factor].GetLocalTransform(animation, seconds).Matrix,
                        destination[0].DestinationFactors[factor]);
                AssertInside(model.LogicalNodes[3].GetLocalTransform(animation, seconds).Matrix,
                    destination[1].DestinationFactors[0]);
                for (var compact = 0; compact < SelectedNodes.Length; compact++)
                {
                    var actual = model.LogicalNodes[SelectedNodes[compact]].GetWorldMatrix(animation, seconds);
                    AssertCertificateContains(actual, certificate[compact]);
                    var convertedSource = pose.WorldMatrices.Span[compact] * Matrix4x4.CreateScale(2);
                    AssertDifference(actual, convertedSource, certificate[compact].MaximumAbsoluteComponentError);
                    AssertInside(pose.WorldMatrices.Span[compact], certificate[compact].SourceDocumentWorld);
                }
            }
        }

        // A transform proof does not authorize direct writing of the still-raw source.
        Assert.Throws<NotSupportedException>(() => SceneGltfBuilder.Build(source, GltfExportIntent.Interchange, token));
        Assert.NotNull(source.Nodes[0].Granny2Transform);
        Assert.Empty(source.Animations[0].MatrixTracks[0].Times);
    }

    /// <summary>Without an output context the actual scene root remains an executed ordinary factor.</summary>
    [Fact]
    public void UnselectedRootIsIncludedWhenNoOutputContextIsSupplied()
    {
        var token = TestContext.Current.CancellationToken;
        var written = Written();
        var model = Encode(written);
        var destination = ModelGltfWrittenHierarchyBounds.Enclose(written, SelectedNodes, null, 0, 0, token: token);
        Assert.Equal(3, destination[0].DestinationFactors.Count);
        Assert.Equal(2, destination[1].DestinationFactors.Count);
        AssertInside(model.LogicalNodes[4].LocalMatrix, destination[1].DestinationFactors[1]);
        SceneAffineMatrixEnvelope[] actualWorlds =
            [SceneAffineMatrixEnvelope.FromMatrix(model.LogicalNodes[0].WorldMatrix),
                SceneAffineMatrixEnvelope.FromMatrix(model.LogicalNodes[3].WorldMatrix)];
        var certificate = SceneHierarchyArithmeticCertificate.EncloseSourceWorlds(actualWorlds, destination, cancellationToken: token);
        AssertCertificateContains(model.LogicalNodes[0].WorldMatrix, certificate[0]);
        AssertCertificateContains(model.LogicalNodes[3].WorldMatrix, certificate[1]);
    }

    /// <summary>Coordinate evidence must describe the actual unmapped matrix root and cannot replace a missing wrapper.</summary>
    [Fact]
    public void CoordinateRootMismatchAndMissingWrapperRefuse()
    {
        var token = TestContext.Current.CancellationToken;
        var written = Written();
        Assert.Throws<NotSupportedException>(() => ModelGltfWrittenHierarchyBounds.Enclose(written, SelectedNodes,
            1, 0, 1, Output(4), token));
        Assert.Throws<NotSupportedException>(() => ModelGltfWrittenHierarchyBounds.Enclose(written, [4],
            null, 0, 1, Output(2), token));
        var unwrapped = Document([new SceneNode("same", Matrix4x4.Identity)], [0]);
        Assert.Throws<NotSupportedException>(() => ModelGltfWrittenHierarchyBounds.Enclose(unwrapped, FirstNode,
            null, 0, 1, Output(2), token));
        var nodes = written.Nodes.ToArray();
        nodes[4] = new SceneNode("coordinates", new SceneTrs(Vector3.Zero, Quaternion.Identity, new Vector3(2)), [3]);
        var componentRoot = Document(nodes, [4], written.Animations.ToArray());
        Assert.Throws<NotSupportedException>(() => ModelGltfWrittenHierarchyBounds.Enclose(componentRoot, SelectedNodes,
            1, 0, 1, Output(2), token));
    }

    /// <summary>Mapping identities, forest structure and the sixteen-factor limit are checked before a partial hierarchy escapes.</summary>
    [Fact]
    public void InvalidMappingsCyclesSharedParentsAndExcessDepthRefuse()
    {
        var token = TestContext.Current.CancellationToken;
        var written = Written();
        Assert.Throws<ArgumentNullException>(() => ModelGltfWrittenHierarchyBounds.Enclose(null!, SelectedNodes, null, 0, 1, token: token));
        Assert.Throws<ArgumentNullException>(() => ModelGltfWrittenHierarchyBounds.Enclose(written, null!, null, 0, 1, token: token));
        Assert.Throws<ArgumentException>(() => ModelGltfWrittenHierarchyBounds.Enclose(written, [0, 0], null, 0, 1, token: token));
        Assert.Throws<ArgumentException>(() => ModelGltfWrittenHierarchyBounds.Enclose(written, [-1], null, 0, 1, token: token));
        Assert.Throws<ArgumentException>(() => ModelGltfWrittenHierarchyBounds.Enclose(written, [written.Nodes.Count], null, 0, 1, token: token));
        var cycle = Document([new SceneNode("same", Matrix4x4.Identity, [1]), new SceneNode("same", Matrix4x4.Identity, [0])], [0]);
        Assert.Throws<NotSupportedException>(() => ModelGltfWrittenHierarchyBounds.Enclose(cycle, FirstNode, null, 0, 1, token: token));
        var shared = Document([new SceneNode("same", Matrix4x4.Identity, [2]), new SceneNode("same", Matrix4x4.Identity, [2]),
            new SceneNode("same", Matrix4x4.Identity)], [0, 1]);
        Assert.Throws<NotSupportedException>(() => ModelGltfWrittenHierarchyBounds.Enclose(shared, [2], null, 0, 1, token: token));
        var admitted = ModelGltfWrittenHierarchyBounds.Enclose(Chain(16), FirstNode, null, 0, 1, token: token);
        Assert.Equal(16, Assert.Single(admitted).DestinationFactors.Count);
        Assert.Throws<NotSupportedException>(() => ModelGltfWrittenHierarchyBounds.Enclose(Chain(17), FirstNode, null, 0, 1, token: token));
    }

    /// <summary>Written local admission consumes ordinary emitted LINEAR/STEP buffers without silently lowering other source channels.</summary>
    /// <param name="kind">The independent unsupported clock, channel or state declaration.</param>
    [Theory]
    [InlineData("clip-clock")]
    [InlineData("track-clock")]
    [InlineData("matrix")]
    [InlineData("euler")]
    [InlineData("basis")]
    [InlineData("cubic")]
    [InlineData("static")]
    public void NonstandardWrittenChannelsRemainExplicitRefusals(string kind)
    {
        var token = TestContext.Current.CancellationToken;
        var clock = new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Clamp);
        var axis = new SceneCurve(1, [0, 1], [0, 0]);
        var clip = kind switch
        {
            "clip-clock" => new SceneAnimation("unsupported", [], clock: clock),
            "track-clock" => new SceneAnimation("unsupported", [], transformTracks:
                [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 1, 0, 0], clock: clock)]),
            "matrix" => new SceneAnimation("unsupported", [], matrixTracks:
                [new SceneMatrixTrack(0, [0], [Matrix4x4.Identity], SceneMatrixInterpolation.PreviousKey)]),
            "euler" => new SceneAnimation("unsupported", [], eulerRotationTracks:
                [new SceneEulerRotationTrack(0, SceneEulerOrder.XYZ, axis, axis, axis)]),
            "basis" => new SceneAnimation("unsupported", [], transformBases: [new SceneTransformBasis(0, Matrix4x4.Identity)]),
            "cubic" => new SceneAnimation("unsupported", [], transformTracks:
                [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], new float[18], SceneInterpolation.CubicSpline)]),
            _ => new SceneAnimation("unsupported", [], transformTracks:
                [new SceneTransformTrack(0, SceneTransformProperty.Translation, [], [], state: SceneAnimationChannelState.Constant,
                    staticValue: [1, 0, 0])])
        };
        var written = Document([new SceneNode("same", Identity())], [0], [clip]);
        Assert.Throws<NotSupportedException>(() => ModelGltfWrittenHierarchyBounds.Enclose(written, FirstNode, 0, 0, 1, token: token));
    }

    /// <summary>Cancellation and immutable publication preserve the original mapping and previously completed factors.</summary>
    [Fact]
    public void CancellationAndResultOwnershipRemainExplicit()
    {
        var token = TestContext.Current.CancellationToken;
        var written = Written();
        int[] mapping = [0, 3];
        var result = ModelGltfWrittenHierarchyBounds.Enclose(written, mapping, 1, .5f, .5f, Output(2), token);
        var canceled = new CancellationToken(true);
        Assert.Equal(canceled, Assert.Throws<OperationCanceledException>(() => ModelGltfWrittenHierarchyBounds.Enclose(
            written, mapping, 1, .5f, .5f, Output(2), canceled)).CancellationToken);
        mapping[0] = 4;
        Assert.Equal(1, result[0].ParentIndex);
        Assert.Equal(3, result[0].DestinationFactors.Count);
        Assert.Throws<NotSupportedException>(() => Assert.IsAssignableFrom<IList<SceneHierarchyDestinationNode>>(result).Clear());
        Assert.Throws<NotSupportedException>(() => Assert.IsAssignableFrom<IList<SceneAffineMatrixEnvelope>>(result[0].DestinationFactors).Clear());
        Assert.Equal(0, SelectedNodes[0]);
        Assert.Equal(3, SelectedNodes[1]);
    }

    /// <summary>Constructs the exact ordinary hierarchy supplied to the encoder, including two selected identities and two helper factors.</summary>
    /// <returns>A five-node graph with a separate matrix coordinate root and two same-named clips.</returns>
    private static ModelDocument Written() => Document(
        [new SceneNode("same", Identity() with { Translation = Vector3.UnitX }),
            new SceneNode("same", Identity() with { Rotation = new Quaternion(0, 0, 1, 0) }, [0]),
            new SceneNode("same", Identity() with { Scale = new Vector3(2, 1, 1) }, [1]),
            new SceneNode("same", Identity() with { Translation = new Vector3(0, 3, 0) }, [2]),
            new SceneNode("coordinates", Matrix4x4.CreateScale(2), [3])], [4],
        [new SceneAnimation("same", [], transformTracks:
                [new SceneTransformTrack(3, SceneTransformProperty.Translation, [0, 1], [0, 3, 0, 0, 3, 0])]),
            new SceneAnimation("same", [], transformTracks:
                [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [1, 0, 0, 2, 0, 0]),
                    new SceneTransformTrack(1, SceneTransformProperty.Translation, [0, .5f, 1], [0, 0, 0, 0, 2, 0, 0, 4, 0], SceneInterpolation.Step),
                    new SceneTransformTrack(2, SceneTransformProperty.Scale, [0, 1], [2, 1, 1, 3, 1, 1]),
                    new SceneTransformTrack(3, SceneTransformProperty.Translation, [0, 1], [0, 3, 0, 0, 4, 0])])]);

    /// <summary>Creates unchanged child-before-parent raw tracks with nested clock stores and reverse source traversal.</summary>
    /// <returns>The independent two-node source whose output window is synchronized with destination playback.</returns>
    private static ModelDocument Source()
    {
        var token = TestContext.Current.CancellationToken;
        var rest = new SceneGranny2Frame(SceneGrannySrt.Identity, SceneGranny2TransformComponents.Translation, SceneGranny2Precision.Pc24);
        var child = new SceneGranny2SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, [0, 1, 2], [1, 0, 0, 2, 1, 0, 3, 0, 0]), null, null,
            SceneGranny2Precision.Pc24, SceneGranny2Precision.Pc24, token);
        var parent = new SceneGranny2SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, [0, 1, 2], [0, 3, 0, 0, 4, 0, 0, 5, 0]), null, null,
            SceneGranny2Precision.Pc24, SceneGranny2Precision.Pc24, token);
        return new ModelDocument("granny2", "same", [new SceneDefinition("scene", [1])],
            [new SceneNode("same", rest), new SceneNode("same", rest, [0])], [],
            animations: [new SceneAnimation("same", [], matrixTracks:
                [new SceneMatrixTrack(0, child, new SceneAnimationClock(-1, 2, 0, 2, SceneAnimationCycle.Clamp)),
                    new SceneMatrixTrack(1, parent, new SceneAnimationClock(.5f, 0, 0, 2, SceneAnimationCycle.Clamp))],
                clock: new SceneAnimationClock(2, 0, 0, 2, SceneAnimationCycle.Clamp))]);
    }

    /// <summary>Builds a small reverse-index helper chain for the exact factor-budget boundary.</summary>
    /// <param name="count">The number of executed factors, at most seventeen in this fixture.</param>
    /// <returns>A complete single-root ordinary hierarchy.</returns>
    private static ModelDocument Chain(int count)
    {
        var nodes = new SceneNode[count];
        for (var index = 0; index < count; index++)
            nodes[index] = new SceneNode("same", Matrix4x4.Identity, index == 0 ? [] : [index - 1]);
        return Document(nodes, [count - 1]);
    }

    /// <summary>Retains an exact power-of-two output scale with no root storage conversion error.</summary>
    /// <param name="scale">The independently specified actual and ideal uniform factor.</param>
    /// <returns>The explicit output-root context used exactly once by the certificate.</returns>
    private static SceneHierarchyOutputTransform Output(float scale)
    {
        var root = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(scale));
        return new SceneHierarchyOutputTransform(root, root, new double[16]);
    }

    /// <summary>Creates explicit identity components for ordinary emitted animation channels.</summary>
    /// <returns>An identity TRS without matrix decomposition.</returns>
    private static SceneTrs Identity() => new(Vector3.Zero, Quaternion.Identity, Vector3.One);

    /// <summary>Preserves fixture node and clip order without adding coordinate conversion or source lowering.</summary>
    /// <param name="nodes">Exact written identities.</param><param name="roots">Declared scene roots.</param>
    /// <param name="animations">Optional actual emitted clips.</param><returns>The immutable ordinary fixture.</returns>
    private static ModelDocument Document(SceneNode[] nodes, int[] roots, SceneAnimation[]? animations = null) =>
        new("fixture", "written hierarchy", [new SceneDefinition("scene", roots)], nodes, [], animations: animations);

    /// <summary>Exercises the production builder and exporter followed by actual in-memory GLB readback.</summary>
    /// <param name="document">The exact ordinary written graph.</param><returns>The destination runtime graph.</returns>
    private static ModelRoot Encode(ModelDocument document)
    {
        var token = TestContext.Current.CancellationToken;
        var bytes = GltfExporter.Encode(SceneGltfBuilder.Build(document, GltfExportIntent.Interchange, token), token);
        using var stream = new MemoryStream(bytes, false);
        return ModelRoot.ReadGLB(stream);
    }

    /// <summary>Checks an actual encoded local against one independently retained factor envelope.</summary>
    /// <param name="actual">The readback runtime matrix.</param><param name="bounds">The declared factor range.</param>
    private static void AssertInside(Matrix4x4 actual, SceneAffineMatrixEnvelope bounds)
    {
        for (var lane = 0; lane < 16; lane++)
            Assert.InRange((double)actual[lane / 4, lane % 4], bounds.Components[lane].Low, bounds.Components[lane].High);
    }

    /// <summary>Uses the public destination-versus-reference certificate to enclose actual GLB world values.</summary>
    /// <param name="actual">The readback world including its executed coordinate root.</param>
    /// <param name="certificate">The synchronized source-reference and destination error evidence.</param>
    private static void AssertCertificateContains(Matrix4x4 actual, SceneHierarchyNodeError certificate)
    {
        for (var lane = 0; lane < 16; lane++)
            Assert.InRange((double)actual[lane / 4, lane % 4],
                certificate.ReferenceWorld.Components[lane].Low - certificate.DestinationErrors[lane],
                certificate.ReferenceWorld.Components[lane].High + certificate.DestinationErrors[lane]);
    }

    /// <summary>Compares executions at the same output Float32 instant without claiming a destination conversion tolerance.</summary>
    /// <param name="actual">The encoded destination world.</param><param name="source">The actual source world after exact output scaling.</param>
    /// <param name="maximum">The complete public component-displacement bound.</param>
    private static void AssertDifference(Matrix4x4 actual, Matrix4x4 source, double maximum)
    {
        for (var lane = 0; lane < 16; lane++)
            Assert.InRange(Math.Abs((double)actual[lane / 4, lane % 4] - source[lane / 4, lane % 4]), 0, maximum);
    }
}
