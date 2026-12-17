// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>
///     Checks the Blender writer's Stage 1 handling of linear-slot nodes: a targeted node's manifest TRS is the shared
///     written components while its local matrix stays the exact stored composite, admission reports the shared
///     linear-rest rows in place of its transform row, and its clips are admitted; untargeted and matrix-only nodes keep
///     today's behavior. Expected values never come from the code under test.
/// </summary>
/// <remarks>
///     The synthetic slot is the S1 oracle slot (<c>SceneLinearRestFidelityTests</c> in Core.Tests): the unnormalized
///     rotation formula of a non-unit quaternion, whose polar quaternion bits were computed once with 80-digit decimal
///     arithmetic. The package and importer are unchanged; nothing here launches Blender.
/// </remarks>
public sealed class BlendLinearRestAdmissionTests
{
    private const double MetersPerUnit = 0.01;
    private const string MatrixOnlyReason = "Animated native components require an authored local TRS basis.";
    private static readonly float[] KeyTimes = [0, 1];
    private static readonly float[] TurnKeys = [0, 0, 0, 1, 0.6f, 0, 0, 0.8f];

    /// <summary>The oracle slot's nine stored words, row-major.</summary>
    private static readonly uint[] SlotWords =
    [
        0x3e600000, 0x3f0d3263, 0xbf4de5ca,
        0xbf6d3263, 0x3ec00000, 0x3bb36740,
        0x3e9bcb94, 0x3f3e9932, 0x3f180000
    ];

    /// <summary>The oracle's written polar quaternion for <see cref="SlotWords" />, XYZW bits.</summary>
    private static readonly uint[] WrittenPolarWords = [0xbe7ffde9, 0x3ebffe6e, 0x3efffde9, 0x3f3d51ce];

    /// <summary>The oracle slot node's stored translation; its tiny negative x must survive packaging bit for bit.</summary>
    private static readonly Vector3 SlotTranslation = new(-1.5e-6f, 14.5f, 11.25f);

    /// <summary>
    ///     The targeted node's manifest TRS is the oracle's written components bit for bit (stored translation, polar
    ///     rotation, unit scale), its local matrix is the exact stored composite, no direct matrix is declared (also absent
    ///     from the serialized JSON the importer reads) and its rotation clip is packaged. Control: the untargeted sheared
    ///     slot keeps a null TRS and its exact matrix (rejects "every linear-slot node gets components").
    /// </summary>
    [Fact]
    public void ManifestWritesTheWrittenComponentsBesideTheExactMatrix()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document([RotationClip()]);
        SceneValidation.ValidateStructure(source, token);
        var request = new BlenderPackageRequest(source, BlendTestWriter.Options(), new ModelFidelityReport([]), []);

        var manifest = BlenderPackageManifestBuilder.Build(request, token).Manifest;

        var pelvis = manifest.Nodes[1];
        var trs = Assert.IsType<BlenderPackageTrsManifest>(pelvis.Trs);
        Assert.Equal(Bits(SlotTranslation), Bits(trs.Translation));
        Assert.Equal(WrittenPolarWords, Words(trs.Rotation));
        Assert.Equal(Bits(Vector3.One), Bits(trs.Scale));
        AssertMatrixBits(source.Nodes[1].LocalTransform, pelvis.LocalMatrix);
        Assert.Null(pelvis.DirectMatrix);
        Assert.Null(manifest.Nodes[3].Trs);
        AssertMatrixBits(source.Nodes[3].LocalTransform, manifest.Nodes[3].LocalMatrix);
        var clip = Assert.Single(manifest.Animations!);
        var channel = Assert.Single(clip.Channels);
        Assert.Equal(1, channel.Node);
        Assert.Equal("Rotation", channel.Property);
        var serialized =
            JsonSerializer.SerializeToUtf8Bytes(manifest, BlenderPackageJsonContext.Default.BlenderPackageManifest);
        using var json = JsonDocument.Parse(serialized);
        var node = json.RootElement.GetProperty("nodes")[1];
        Assert.False(node.TryGetProperty("directMatrix", out _));
        var rotation = node.GetProperty("trs").GetProperty("rotation").EnumerateArray()
            .Select(static value => value.GetSingle()).ToArray();
        Assert.Equal(WrittenPolarWords, Words(rotation));
        Assert.False(json.RootElement.GetProperty("nodes")[3].TryGetProperty("trs", out _));
        Assert.Null(source.Nodes[1].LocalTrs);
        Assert.Equal(SlotWords, Words(source.Nodes[1].LocalLinearTrs!.Value.RotationSlot));
    }

    /// <summary>
    ///     Admission carries exactly the shared rows of <see cref="SceneLinearRestFidelity.CreateRows" /> with the root
    ///     scale as the unit factor, and no transform row for the target. Controls: the untargeted sheared slot keeps its
    ///     node-matrix row in the animated document and its node-shear-parent-inverse row in a static twin, where the
    ///     former target, now undriven, regains a transform row and no linear-rest row exists (rejects "linear-slot nodes
    ///     never get a transform row").
    /// </summary>
    [Fact]
    public void PlanCarriesTheSharedRowsInPlaceOfTheTargetTransformRow()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document([RotationClip()]);

        var plan = Plan(source);

        var expected = SceneLinearRestFidelity.CreateRows(SceneLinearRestFidelity.Measure(source, token),
            MetersPerUnit, token).ToArray();
        Assert.Equal(2, expected.Length);
        Assert.Equal(expected, LinearRestRows(plan));
        Assert.DoesNotContain(plan.Fidelity.Rows,
            static row => row.Target == NodeRef(1) && row.FeatureId == "transform");
        Assert.Equal(BlendReasonCodes.NodeMatrix, TransformRow(plan, 3).ReasonCode);
        var unitless = SceneLinearRestFidelity.CreateRows(SceneLinearRestFidelity.Measure(source, token), null, token)
            .ToArray();
        Assert.NotEqual(unitless[1].Description, expected[1].Description);

        var still = Plan(Document([]));
        Assert.Empty(LinearRestRows(still));
        Assert.Equal(BlendReasonCodes.NodeShearParentInverse, TransformRow(still, 3).ReasonCode);
        Assert.Equal(ModelFidelityOutcome.Exact, TransformRow(still, 3).Outcome);
        Assert.Equal(NodeRef(1), TransformRow(still, 1).Target);
    }

    /// <summary>
    ///     Ordinary clip admission accepts a rotation channel on a linear-slot node, and the plan reports the clip as
    ///     converted native curves. Control: the identical clip on a matrix-only node with the same composite is still
    ///     refused with the unchanged message, so admission follows the declared components, not the matrix value.
    /// </summary>
    [Fact]
    public void OrdinaryAdmissionAdmitsTheTargetClipAndStillRefusesMatrixOnlyComponents()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document([RotationClip()]);

        var reason = Unsupported(source, 0);

        Assert.Null(reason);
        var clip = Assert.Single(Plan(source).Fidelity.Rows,
            static row => row.Target == new SceneElementRef(SceneElementKind.Animation, 0) && row.FeatureId == "clip");
        Assert.Equal(ModelFidelityOutcome.Converted, clip.Outcome);
        Assert.Equal(BlendReasonCodes.AnimationNativeCurves, clip.ReasonCode);
        var nodes = source.Nodes.ToArray();
        nodes[1] = new SceneNode("pelvis", source.Nodes[1].LocalTransform, [2]);
        var matrixOnly = BlendTestDocuments.Single(nodes: nodes, animations: [RotationClip()],
            units: new SceneUnits(MetersPerUnit, SceneValueProvenance.Authored), basis: BlendTestScenes.YUp);
        Assert.Equal(source.Nodes[1].LocalTransform, matrixOnly.Nodes[1].LocalTransform);
        Assert.Equal(MatrixOnlyReason, Unsupported(matrixOnly, 0));
        Assert.Empty(SceneLinearRestFidelity.Targets(matrixOnly, token));
    }

    /// <summary>
    ///     A reflected slot's written scale carries the reflection, which the package cannot yet re-key: a clip that
    ///     replaces the slot without driving scale (clip 0) and a clip that drives scale without replacing it (clip 1) are
    ///     reported as not written, each with its own reason, while a clip that drives both (clip 2) or only translation
    ///     (clip 3) is admitted and packaged. Control: a non-reflected twin admits all four clips (rejects "every
    ///     linear-slot clip is dropped" and "reflection is ignored").
    /// </summary>
    [Fact]
    public void ReflectedTargetClipsNeedingScaleKeysAreDroppedWithTheirReason()
    {
        var token = TestContext.Current.CancellationToken;
        var source = ReflectedDocument(Diagonal(-1, 1, 1));
        const string replacing =
            "Linear-slot node 1 has a reflected slot whose written scale carries the reflection; this clip replaces the slot without driving scale, and the Blender package cannot yet key the stored scale beside the rotation.";
        const string scaling =
            "Linear-slot node 1 has a reflected slot whose written rotation stands in for the negated slot; this clip drives scale without replacing the slot, and the Blender package cannot yet negate its scale keys.";

        Assert.Equal(replacing, Unsupported(source, 0));
        Assert.Equal(scaling, Unsupported(source, 1));
        Assert.Null(Unsupported(source, 2));
        Assert.Null(Unsupported(source, 3));

        var plan = Plan(source);
        var dropped = ClipRow(plan, 0);
        Assert.Equal(ModelFidelityOutcome.Dropped, dropped.Outcome);
        Assert.Equal("Clip 'rotation' is not written: " + replacing, dropped.Description);
        Assert.Equal("Clip 'scale' is not written: " + scaling, ClipRow(plan, 1).Description);
        Assert.Equal(ModelFidelityOutcome.Converted, ClipRow(plan, 2).Outcome);
        Assert.Equal(ModelFidelityOutcome.Converted, ClipRow(plan, 3).Outcome);
        var request = new BlenderPackageRequest(source, BlendTestWriter.Options(), new ModelFidelityReport([]), []);
        var manifest = BlenderPackageManifestBuilder.Build(request, token).Manifest;
        int[] packaged = [2, 3];
        Assert.Equal(packaged, manifest.Animations!.Select(static written => written.SourceIndex));
        var trs = Assert.IsType<BlenderPackageTrsManifest>(manifest.Nodes[1].Trs);
        Assert.Equal(Bits(new Vector3(-1.5f, -2, -0.75f)), Bits(trs.Scale));

        var twin = ReflectedDocument(Diagonal(1.001f, 1, 0.999f));
        for (var index = 0; index < twin.Animations.Count; index++)
        {
            Assert.Null(Unsupported(twin, index));
        }
    }

    /// <summary>
    ///     A root, the oracle slot driven by the given clips with one drawn child, and an undriven sheared slot that no
    ///     decomposition can hold.
    /// </summary>
    /// <param name="clips">The clips.</param>
    /// <returns>The source document.</returns>
    private static ModelDocument Document(SceneAnimation[] clips)
    {
        var entries = SlotWords.Select(FromBits).ToArray();
        var slot = new Matrix4x4(entries[0], entries[1], entries[2], 0, entries[3], entries[4], entries[5], 0,
            entries[6], entries[7], entries[8], 0, 0, 0, 0, 1);
        return BlendTestDocuments.Single(nodes:
            [
                new SceneNode("root", Identity(), [1, 3]),
                new SceneNode("pelvis", new SceneLinearTrs(SlotTranslation, slot, Vector3.One), [2]),
                new SceneNode("tail", At(0.5f, 1, 0), meshIndex: 0),
                new SceneNode("sheared", new SceneLinearTrs(new Vector3(2, -3, 4),
                    new Matrix4x4(1, 0.35f, 0, 0, 0, 1, -0.2f, 0, 0.1f, 0, 1, 0, 0, 0, 0, 1), Vector3.One))
            ], animations: clips, units: new SceneUnits(MetersPerUnit, SceneValueProvenance.Authored),
            basis: BlendTestScenes.YUp);
    }

    /// <summary>
    ///     A slot with scale (1.5, 2, 0.75) beside a drawn node, driven by four clips: rotation only, scale only, rotation
    ///     and scale, and translation only.
    /// </summary>
    /// <param name="slot">The stored slot.</param>
    /// <returns>The source document.</returns>
    private static ModelDocument ReflectedDocument(Matrix4x4 slot)
    {
        return BlendTestDocuments.Single(nodes:
            [
                new SceneNode("root", Identity(), [1, 2]),
                new SceneNode("slot", new SceneLinearTrs(new Vector3(1.25f, -4, 8), slot, new Vector3(1.5f, 2, 0.75f))),
                new SceneNode("drawn", At(0, 0, 40), meshIndex: 0)
            ], animations:
            [
                new SceneAnimation("rotation", [], transformTracks: [RotationTrack()]),
                new SceneAnimation("scale", [], transformTracks: [ScaleTrack()]),
                new SceneAnimation("rotation and scale", [], transformTracks: [RotationTrack(), ScaleTrack()]),
                new SceneAnimation("translation", [], transformTracks:
                    [new SceneTransformTrack(1, SceneTransformProperty.Translation, [0], [0, 0, 0])])
            ], units: new SceneUnits(MetersPerUnit, SceneValueProvenance.Authored), basis: BlendTestScenes.YUp);
    }

    /// <summary>A clip driving node 1's rotation with two plain linear keys.</summary>
    /// <returns>The clip.</returns>
    private static SceneAnimation RotationClip()
    {
        return new SceneAnimation("rotation", [], transformTracks: [RotationTrack()]);
    }

    /// <summary>Two plain linear rotation keys on node 1, identity then a turn about X.</summary>
    /// <returns>A new track.</returns>
    private static SceneTransformTrack RotationTrack()
    {
        return new SceneTransformTrack(1, SceneTransformProperty.Rotation, KeyTimes, TurnKeys);
    }

    /// <summary>Two plain linear scale keys on node 1, (1, 1, 1) then (2, 2, 2).</summary>
    /// <returns>A new track.</returns>
    private static SceneTransformTrack ScaleTrack()
    {
        return new SceneTransformTrack(1, SceneTransformProperty.Scale, KeyTimes, [1, 1, 1, 2, 2, 2]);
    }

    /// <summary>Plans through the actual Blender admission without launching an executable.</summary>
    /// <param name="document">The source document.</param>
    /// <returns>The plan.</returns>
    private static BlendWritePlan Plan(ModelDocument document)
    {
        return BlendAdmission.Plan(document, BlendTestDocuments.UnlocatedEnvironment(), BlendTestDocuments.Options(),
            TestContext.Current.CancellationToken);
    }

    /// <summary>Classifies one clip with the same qualifications admission, rows and package mapping build.</summary>
    /// <param name="document">The source document.</param>
    /// <param name="clip">The clip index.</param>
    /// <returns>The unsupported reason, or null for an admitted clip.</returns>
    private static string? Unsupported(ModelDocument document, int clip)
    {
        var token = TestContext.Current.CancellationToken;
        return BlendAnimationAdmission.Unsupported(document, document.Animations[clip],
            BlendAnimationSkinAdmission.Create(document, token),
            BlendAnimationPresentationAdmission.Create(document, token),
            token);
    }

    /// <summary>The shared linear-rest rows of a plan, in report order.</summary>
    /// <param name="plan">The plan.</param>
    /// <returns>Every row whose feature is transform/linear-rest or transform/linear-rest-positions.</returns>
    private static ModelFidelityRow[] LinearRestRows(BlendWritePlan plan)
    {
        return plan.Fidelity.Rows
            .Where(static row => row.FeatureId.StartsWith("transform/linear-rest", StringComparison.Ordinal)).ToArray();
    }

    /// <summary>The single transform row of one node.</summary>
    /// <param name="plan">The plan.</param>
    /// <param name="node">The node index.</param>
    /// <returns>The row.</returns>
    private static ModelFidelityRow TransformRow(BlendWritePlan plan, int node)
    {
        return Assert.Single(plan.Fidelity.Rows, row => row.Target == NodeRef(node) && row.FeatureId == "transform");
    }

    /// <summary>The single clip row of one animation.</summary>
    /// <param name="plan">The plan.</param>
    /// <param name="clip">The clip index.</param>
    /// <returns>The row.</returns>
    private static ModelFidelityRow ClipRow(BlendWritePlan plan, int clip)
    {
        return Assert.Single(plan.Fidelity.Rows,
            row => row.Target == new SceneElementRef(SceneElementKind.Animation, clip) && row.FeatureId == "clip");
    }

    /// <summary>A diagonal slot.</summary>
    /// <param name="x">The first diagonal entry.</param>
    /// <param name="y">The second diagonal entry.</param>
    /// <param name="z">The third diagonal entry.</param>
    /// <returns>diag(x, y, z) with the affine border.</returns>
    private static Matrix4x4 Diagonal(float x, float y, float z)
    {
        return new Matrix4x4(x, 0, 0, 0, 0, y, 0, 0, 0, 0, z, 0, 0, 0, 0, 1);
    }

    /// <summary>Authored identity components.</summary>
    /// <returns>The identity TRS.</returns>
    private static SceneTrs Identity()
    {
        return new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
    }

    /// <summary>Authored components translated by (x, y, z).</summary>
    /// <param name="x">The x translation.</param>
    /// <param name="y">The y translation.</param>
    /// <param name="z">The z translation.</param>
    /// <returns>The TRS.</returns>
    private static SceneTrs At(float x, float y, float z)
    {
        return new SceneTrs(new Vector3(x, y, z), Quaternion.Identity, Vector3.One);
    }

    /// <summary>A node element reference.</summary>
    /// <param name="index">The node index.</param>
    /// <returns>The reference.</returns>
    private static SceneElementRef NodeRef(int index)
    {
        return new SceneElementRef(SceneElementKind.Node, index);
    }

    /// <summary>The bits of a vector's components.</summary>
    /// <param name="value">The vector.</param>
    /// <returns>Three IEEE single bit patterns.</returns>
    private static int[] Bits(Vector3 value)
    {
        return
        [
            BitConverter.SingleToInt32Bits(value.X), BitConverter.SingleToInt32Bits(value.Y),
            BitConverter.SingleToInt32Bits(value.Z)
        ];
    }

    /// <summary>The bits of a list of Float32 values.</summary>
    /// <param name="values">The values.</param>
    /// <returns>The IEEE single bit patterns.</returns>
    private static int[] Bits(IReadOnlyList<float> values)
    {
        return values.Select(BitConverter.SingleToInt32Bits).ToArray();
    }

    /// <summary>The unsigned bit patterns of a list of Float32 values.</summary>
    /// <param name="values">The values.</param>
    /// <returns>The words.</returns>
    private static uint[] Words(IReadOnlyList<float> values)
    {
        return values.Select(static value => unchecked((uint)BitConverter.SingleToInt32Bits(value))).ToArray();
    }

    /// <summary>The unsigned bit patterns of a matrix's upper 3x3, row-major.</summary>
    /// <param name="matrix">The matrix.</param>
    /// <returns>Nine words.</returns>
    private static uint[] Words(Matrix4x4 matrix)
    {
        return Words(
        [
            matrix.M11, matrix.M12, matrix.M13, matrix.M21, matrix.M22, matrix.M23, matrix.M31, matrix.M32, matrix.M33
        ]);
    }

    /// <summary>Compares exact stored Float32 components of a row-major manifest matrix.</summary>
    /// <param name="expected">The source matrix.</param>
    /// <param name="actual">The sixteen row-major manifest values.</param>
    private static void AssertMatrixBits(Matrix4x4 expected, IReadOnlyList<float> actual)
    {
        Assert.Equal(16, actual.Count);
        for (var row = 0; row < 4; row++)
        for (var column = 0; column < 4; column++)
        {
            Assert.Equal(BitConverter.SingleToInt32Bits(expected[row, column]),
                BitConverter.SingleToInt32Bits(actual[row * 4 + column]));
        }
    }

    /// <summary>Reinterprets IEEE single bits.</summary>
    /// <param name="bits">The bits.</param>
    /// <returns>The value.</returns>
    private static float FromBits(uint bits)
    {
        return BitConverter.Int32BitsToSingle(unchecked((int)bits));
    }
}
