// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks early rejection of disposable hierarchy attempts without changing complete successful evidence.</summary>
public sealed class ModelGltfHierarchyCheckedAdmissionTests
{
    private static readonly int[] FirstCallback = [0];
    private static readonly int[] CompleteCallbacks = [0, 0, 0, 0, 1, 1, 1, 1];

    /// <summary>
    ///     An excessive first-node bound stops later geometry, retains its diagnostic, and permits a cleared complete
    ///     retry.
    /// </summary>
    [Fact]
    public void FirstRejectedBoundStopsBeforeLaterGeometryAndDoesNotContaminateRetry()
    {
        var token = TestContext.Current.CancellationToken;
        var options = new ModelConvertOptions();
        var rejected = Fixture(true, token);
        var completeRejected = new ModelGltfHierarchyErrors(2);
        completeRejected.Accumulate(rejected.Geometry, rejected.Nodes, rejected.Output, token);
        var expected = Assert.Throws<NotSupportedException>(() =>
            completeRejected.RequireWithinLimit([0, 1], options, token, 7, (.25f, .5f)));
        var scratch = new ModelGltfHierarchyErrors(2);
        var visited = new List<int>();
        var actual = Assert.Throws<NotSupportedException>(() =>
            scratch.AccumulateChecked(rejected.Geometry, rejected.Nodes, rejected.Output, index =>
            {
                visited.Add(index);
                scratch.RequireNodeWithinLimit(index, index, options, token, 7, (.25f, .5f));
            }, token));
        Assert.Equal(expected.Message, actual.Message);
        Assert.Contains("Node 0", actual.Message, StringComparison.Ordinal);
        Assert.Contains("animation 7, source interval=[0.25, 0.5]", actual.Message, StringComparison.Ordinal);
        Assert.Equal(FirstCallback, visited);
        Assert.Equal(completeRejected.Rigid[0], scratch.Rigid[0]);
        Assert.Equal(0d, scratch.Rigid[1]);
        Assert.All(scratch.Directions, static value => Assert.Equal(0d, value));

        scratch.Clear();
        visited.Clear();
        var admitted = Fixture(false, token);
        var unrestricted = new ModelGltfHierarchyErrors(2);
        unrestricted.Accumulate(admitted.Geometry, admitted.Nodes, admitted.Output, token);
        scratch.AccumulateChecked(admitted.Geometry, admitted.Nodes, admitted.Output, index =>
        {
            visited.Add(index);
            scratch.RequireNodeWithinLimit(index, index, options, token);
        }, token);
        scratch.RequireWithinLimit([0, 1], options, token);
        Assert.Equal(CompleteCallbacks, visited);
        Assert.Equal(unrestricted.Matrices, scratch.Matrices);
        Assert.Equal(unrestricted.Rigid, scratch.Rigid);
        Assert.Equal(unrestricted.Skin, scratch.Skin);
        Assert.Equal(unrestricted.Directions, scratch.Directions);
    }

    /// <summary>
    ///     Cancellation after the first completed bound leaves the attempt incomplete and skips its later directions and
    ///     node.
    /// </summary>
    [Fact]
    public void CallbackCancellationCannotReturnACompletedAttempt()
    {
        var fixture = Fixture(false, TestContext.Current.CancellationToken);
        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var scratch = new ModelGltfHierarchyErrors(2);
        var visited = new List<int>();
        Assert.Throws<OperationCanceledException>(() => scratch.AccumulateChecked(fixture.Geometry, fixture.Nodes,
            fixture.Output, index =>
            {
                visited.Add(index);
                canceled.Cancel();
            }, canceled.Token));
        Assert.Equal(FirstCallback, visited);
        Assert.Equal(0d, scratch.Rigid[1]);
        Assert.All(scratch.Skin, static value => Assert.Equal(0d, value));
        Assert.All(scratch.Directions, static value => Assert.Equal(0d, value));
        var uncheckedNode = new ModelGltfHierarchyErrors(2);
        Assert.Throws<OperationCanceledException>(() => uncheckedNode.RequireNodeWithinLimit(0, 0,
            new ModelConvertOptions(), canceled.Token));
    }

    /// <summary>Prepares two ordered lit occurrences, each requiring one rigid bound and three authored direction checks.</summary>
    /// <param name="rejectFirst">Adds a source-to-destination translation beyond the unchanged first-node position allowance.</param>
    /// <param name="token">Cancellation during geometry preparation.</param>
    /// <returns>Complete prepared geometry, matching compact local evidence, and an identity output context.</returns>
    private static (ModelGltfHierarchyGeometry Geometry, SceneHierarchyConversionNode[] Nodes,
        SceneHierarchyOutputTransform Output) Fixture(bool rejectFirst, CancellationToken token)
    {
        var primitive = new ScenePrimitive("lit triangle",
        [
            new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ], [0, 1, 2], 0);
        var document = new ModelDocument("fixture", "checked hierarchy admission",
            [new SceneDefinition("scene", [0, 1])],
            [
                new SceneNode("first", Matrix4x4.Identity, meshIndex: 0),
                new SceneNode("second", Matrix4x4.Identity, meshIndex: 0)
            ],
            [new SceneMesh("triangle", [primitive])], [new SceneMaterial("lit", Vector4.One, unlit: false)]);
        var layers = ModelGltfLayers.Plan(document, new ModelLayerSelection(), token);
        var draw = ModelGltfDrawSelection.Plan(document, layers, token);
        var geometry = ModelGltfHierarchyGeometry.Prepare(document, draw, [0, 1],
            new Dictionary<int, int> { [0] = 0, [1] = 1 }, 1, token);
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var nodes = new SceneHierarchyConversionNode[2];
        for (var index = 0; index < nodes.Length; index++)
        {
            var translated = index == 0 && rejectFirst;
            var target = translated ? Matrix4x4.CreateTranslation(.01f, 0, 0) : Matrix4x4.Identity;
            var errors = new double[16];
            errors[12] = Math.Abs((double)target.M41);
            nodes[index] = new SceneHierarchyConversionNode(null, identity, errors,
                [SceneAffineMatrixEnvelope.FromMatrix(target)]);
        }

        return (geometry, nodes, new SceneHierarchyOutputTransform(identity, identity, new double[16]));
    }
}
