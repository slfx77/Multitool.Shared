// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>
///     Keeps the direct scene GLB path from writing a linear-slot rest as a glTF matrix beside TRS channels: an animated
///     target is refused first, with its own message, on every direct entry, while undriven and matrix-driven linear-slot
///     nodes keep today's exact matrix path.
/// </summary>
public sealed class ModelGltfLinearSlotDirectPathTests
{
    private static readonly float[] KeyTimes = [0, 1];
    private static readonly float[] UnitRotationKeys = [0, 0, 0, 1, 0, 0, 0, 1];

    /// <summary>
    ///     Validation admits a rotation channel on a linear-slot node, yet both direct entries refuse it under every intent
    ///     with the guard's message. Control: the identical clip on an authored TRS node with the same translation and
    ///     scale builds, so the refusal belongs to the linear-slot declaration, not to the clip (rejects "admitted by
    ///     validation means writable" and "the guard refuses every animated node").
    /// </summary>
    /// <param name="intent">The direct builder's export intent.</param>
    [Theory]
    [InlineData(GltfExportIntent.Viewer)]
    [InlineData(GltfExportIntent.Interchange)]
    [InlineData(GltfExportIntent.InterchangeWithMatrixSidecar)]
    public void AnimatedLinearSlotIsRefusedOnEveryDirectEntry(GltfExportIntent intent)
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document(new SceneNode("slot", Slot()), [RotationClip()]);
        SceneValidation.Validate(source, token);

        var direct = Assert.Throws<NotSupportedException>(() => SceneGltfBuilder.Build(source, intent, token));
        var granny = Assert.Throws<NotSupportedException>(() =>
            SceneGltfBuilder.BuildWithGrannyAnimation(source, intent, token));

        Assert.Equal(Message(1), direct.Message);
        Assert.Equal(Message(1), granny.Message);
        var stored = Slot();
        var twin = Document(
            new SceneNode("authored", new SceneTrs(stored.Translation, Quaternion.Identity, stored.Scale)),
            [RotationClip()]);
        Assert.Equal(2, SceneGltfBuilder.Build(twin, intent, token).Model.LogicalNodes.Count);
    }

    /// <summary>
    ///     The guard runs before every clip refusal and names the lowest target: a Squad rotation on node 2 in the first
    ///     clip and an Euler channel on node 1 in the second give "Node 1". Control: the same clips on authored TRS twins
    ///     reach the existing Squad refusal, so a guard placed after the clip loop would have been hidden by it, and a
    ///     guard reporting the first channel it meets would name node 2.
    /// </summary>
    [Fact]
    public void TheGuardNamesTheLowestTargetBeforeClipRefusals()
    {
        var token = TestContext.Current.CancellationToken;
        var zero = new SceneCurve(1, [0], [0]);
        float[] triples =
        [
            0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1,
            0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1
        ];
        SceneAnimation[] clips =
        [
            new("squad", [], transformTracks:
            [
                new SceneTransformTrack(2, SceneTransformProperty.Rotation, KeyTimes, triples,
                    SceneInterpolation.GamebryoSquad, gamebryoSquadPolicy: SceneGamebryoSquadPolicy.PcFloat32)
            ]),
            new("euler", [],
                eulerRotationTracks: [new SceneEulerRotationTrack(1, SceneEulerOrder.Xyz, zero, zero, zero)])
        ];
        var stored = Slot();
        var authored = new SceneTrs(stored.Translation, Quaternion.Identity, stored.Scale);
        var source = new ModelDocument("fixture", "guard order", [new SceneDefinition("scene", [0])],
            [
                new SceneNode("root", Identity(), [1, 2]), new SceneNode("first", stored),
                new SceneNode("second", stored)
            ],
            [], animations: clips);
        SceneValidation.Validate(source, token);

        var error = Assert.Throws<NotSupportedException>(() =>
            SceneGltfBuilder.Build(source, GltfExportIntent.Viewer, token));

        Assert.Equal(Message(1), error.Message);
        var twins = new ModelDocument("fixture", "guard order", [new SceneDefinition("scene", [0])],
            [
                new SceneNode("root", Identity(), [1, 2]), new SceneNode("first", authored),
                new SceneNode("second", authored)
            ],
            [], animations: clips);
        var squad = Assert.Throws<NotSupportedException>(() =>
            SceneGltfBuilder.Build(twins, GltfExportIntent.Viewer, token));
        Assert.Equal(
            "Animation 0 declares Gamebryo Squad; its nested FastNormalize curve requires the model writer's certified lowering before direct publication.",
            squad.Message);
    }

    /// <summary>
    ///     An undriven linear-slot node is no target and keeps today's exact matrix path: a decomposable rest is encoded as
    ///     the GLB node matrix with its rest bits, and a sheared rest, which no standard glTF node matrix can hold, meets the
    ///     same Interchange refusal as a matrix-only node carrying the identical matrix. Controls: a NotDriven-only rotation
    ///     clip reaches the existing transform-state refusal, not the guard (rejects "every channel counts"); a full matrix
    ///     channel on the node builds under Viewer intent (rejects "every animated linear-slot node is refused").
    /// </summary>
    [Fact]
    public void UndrivenAndMatrixDrivenLinearSlotsKeepTheMatrixPath()
    {
        var token = TestContext.Current.CancellationToken;
        var undriven = Document(new SceneNode("slot", DecomposableSlot()), []);

        var bytes = GltfExporter.Encode(SceneGltfBuilder.Build(undriven, GltfExportIntent.Interchange, token), token);

        Assert.Empty(SceneLinearRestFidelity.Targets(undriven, token));
        using var stream = new MemoryStream(bytes, false);
        var actual = Entries(ModelRoot.ReadGLB(stream).LogicalNodes[1].LocalMatrix);
        var expected = Entries(undriven.Nodes[1].LocalTransform);
        for (var index = 0; index < 16; index++)
        {
            Assert.Equal(BitConverter.SingleToInt32Bits(expected[index]),
                BitConverter.SingleToInt32Bits(actual[index]));
        }

        var sheared = Document(new SceneNode("slot", Slot()), []);
        var matrixOnly = Document(new SceneNode("slot", sheared.Nodes[1].LocalTransform), []);
        Assert.Empty(SceneLinearRestFidelity.Targets(sheared, token));
        var shearedRefusal = Assert.Throws<NotSupportedException>(() =>
            SceneGltfBuilder.Build(sheared, GltfExportIntent.Interchange, token));
        var matrixOnlyRefusal = Assert.Throws<NotSupportedException>(() =>
            SceneGltfBuilder.Build(matrixOnly, GltfExportIntent.Interchange, token));
        Assert.Equal(matrixOnlyRefusal.Message, shearedRefusal.Message);
        var notDriven = Document(new SceneNode("slot", Slot()),
        [
            new SceneAnimation("undriven", [], transformTracks:
            [
                new SceneTransformTrack(1, SceneTransformProperty.Rotation, [], [],
                    state: SceneAnimationChannelState.NotDriven)
            ])
        ]);
        SceneValidation.Validate(notDriven, token);
        var refusal = Assert.Throws<NotSupportedException>(() =>
            SceneGltfBuilder.Build(notDriven, GltfExportIntent.Viewer, token));
        Assert.Equal(
            "Animation 0 declares transform-channel states, fallback data or source interpolation requiring explicit model-writer admission and lowering.",
            refusal.Message);
        var matrixDriven = Document(new SceneNode("slot", DecomposableSlot()),
        [
            new SceneAnimation("matrix", [], matrixTracks:
            [
                new SceneMatrixTrack(1, KeyTimes, [undriven.Nodes[1].LocalTransform, Matrix4x4.Identity],
                    SceneMatrixInterpolation.LinearClamped)
            ])
        ]);
        Assert.Empty(SceneLinearRestFidelity.Targets(matrixDriven, token));
        Assert.Equal(2, SceneGltfBuilder.Build(matrixDriven, GltfExportIntent.Viewer, token).Model.LogicalNodes.Count);
    }

    /// <summary>The guard's refusal text for one node index, restated independently of production.</summary>
    /// <param name="node">The lowest targeted linear-slot node.</param>
    /// <returns>The expected message.</returns>
    private static string Message(int node)
    {
        return string.Create(CultureInfo.InvariantCulture,
            $"Node {node} keeps an exact linear-slot rest beside component, Euler or basis channels; a glTF node cannot hold that matrix beside TRS channels. The model GLB writer lowers it and reports the approximation.");
    }

    /// <summary>
    ///     A sheared linear slot. Its composite is not decomposable into TRS, so no standard glTF node matrix can hold it
    ///     (SharpGLTF's LocalTransform check requires Decomposable).
    /// </summary>
    /// <returns>Translation (1.25, -4, 8), slot rows (1, 0.25, 0), (0, 1, 0), (0, 0, 1), uniform scale 1.5.</returns>
    private static SceneLinearTrs Slot()
    {
        return new SceneLinearTrs(new Vector3(1.25f, -4, 8),
            new Matrix4x4(1, 0.25f, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1), new Vector3(1.5f, 1.5f, 1.5f));
    }

    /// <summary>A linear slot holding an exact quarter turn about Z, whose composite is a valid standard glTF matrix.</summary>
    /// <returns>Translation (1.25, -4, 8), slot rows (0, 1, 0), (-1, 0, 0), (0, 0, 1), uniform scale 1.5.</returns>
    private static SceneLinearTrs DecomposableSlot()
    {
        return new SceneLinearTrs(new Vector3(1.25f, -4, 8),
            new Matrix4x4(0, 1, 0, 0, -1, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1), new Vector3(1.5f, 1.5f, 1.5f));
    }

    /// <summary>A clip driving node 1's rotation with two plain linear identity keys.</summary>
    /// <returns>The clip.</returns>
    private static SceneAnimation RotationClip()
    {
        return new SceneAnimation("rotation", [], transformTracks:
            [new SceneTransformTrack(1, SceneTransformProperty.Rotation, KeyTimes, UnitRotationKeys)]);
    }

    /// <summary>A root with authored identity components and one child.</summary>
    /// <param name="child">The node under test, at index 1.</param>
    /// <param name="clips">The clips.</param>
    /// <returns>The source document.</returns>
    private static ModelDocument Document(SceneNode child, IEnumerable<SceneAnimation> clips)
    {
        return new ModelDocument("fixture", "linear slot", [new SceneDefinition("scene", [0])],
            [new SceneNode("root", Identity(), [1]), child], [], animations: clips);
    }

    /// <summary>Authored identity components.</summary>
    /// <returns>The identity TRS.</returns>
    private static SceneTrs Identity()
    {
        return new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
    }

    /// <summary>Lists a matrix's sixteen entries in row-major order.</summary>
    /// <param name="matrix">The matrix.</param>
    /// <returns>The entries.</returns>
    private static float[] Entries(Matrix4x4 matrix)
    {
        return
        [
            matrix.M11, matrix.M12, matrix.M13, matrix.M14, matrix.M21, matrix.M22, matrix.M23, matrix.M24,
            matrix.M31, matrix.M32, matrix.M33, matrix.M34, matrix.M41, matrix.M42, matrix.M43, matrix.M44
        ];
    }
}
