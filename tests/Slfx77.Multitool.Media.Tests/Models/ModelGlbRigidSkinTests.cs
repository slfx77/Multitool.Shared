// SPDX-License-Identifier: 0BSD
using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks certified static rigid palette lowering and explicit unsupported export boundaries.</summary>
public sealed class ModelGlbRigidSkinTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "mt-rigid-palette-" + Guid.NewGuid().ToString("N"));

    /// <summary>Removes only this test instance's explicitly owned temporary output directory.</summary>
    [SuppressMessage("Sonar", "S3877", Justification = "Recursive cleanup must first establish the test's exact ownership boundary.")]
    public void Dispose()
    {
        var path = Path.GetFullPath(_directory);
        var temporary = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!path.StartsWith(temporary, StringComparison.OrdinalIgnoreCase) ||
            !Path.GetFileName(path).StartsWith("mt-rigid-palette-", StringComparison.Ordinal))
            throw new InvalidOperationException("The rigid palette test cannot remove an unowned directory.");
        if (Directory.Exists(path)) Directory.Delete(path, true);
    }

    /// <summary>Actual GLB output retains a rigid-only palette and original binding while matching published source positions.</summary>
    /// <param name="jointLocal">Whether the original palette retains empty joint-local inverse storage.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StaticRigidPaletteHasCertifiedOutputAndExactSourceMetadata(bool jointLocal)
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document(true, jointLocal, false);
        var original = source.Nodes[1];
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        var positions = pose.GetWorldPositions(0).ToArray();
        Assert.Equal(pose.GetSkinMatrices(1).Span[0], pose.WorldMatrices.Span[1]);
        var writer = new ModelGlbWriter();
        var options = new ModelConvertOptions();
        var environment = await writer.PreflightAsync(options.WriterOptions, token);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, options, token));
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        Assert.Null(plan.Granny2StaticDestination!.Nodes[1].RigidSkinBinding);
        var path = Path.Combine(_directory, "rigid.glb");
        var written = await writer.WriteAsync(new ModelWriteRequest(plan, path), token);
        Assert.Equal(ModelItemOutcome.Converted, written.Outcome);
        Assert.Equal(0, written.Fidelity.PendingCount);
        var graph = ModelRoot.Load(path);
        Assert.Empty(graph.LogicalAnimations);
        Assert.Null(graph.LogicalNodes[1].Skin);
        var palette = Assert.Single(graph.LogicalSkins);
        Assert.Equal(0, Assert.Single(palette.Joints).LogicalIndex);
        var primitive = Assert.Single(Assert.Single(graph.LogicalMeshes).Primitives);
        Assert.False(primitive.VertexAccessors.ContainsKey("JOINTS_0"));
        var local = primitive.GetVertexAccessor("POSITION").AsVector3Array();
        for (var vertex = 0; vertex < local.Count; vertex++)
            Assert.InRange(Vector3.Distance(positions[vertex], Vector3.Transform(local[vertex], graph.LogicalNodes[1].WorldMatrix)), 0, .0005f);
        var positionRow = Assert.Single(written.Fidelity.Rows, static row => row.FeatureId == "transform/granny2-static-position");
        Assert.InRange(positionRow.Bounds!.ObservedError!.Value, 0, .0005);

        var metadata = graph.Extras[ModelGltfGranny2StaticMetadata.ExtrasName]!;
        Assert.Equal(2, metadata["version"]!.GetValue<int>());
        Assert.Equal("sourceMetadataOnly", metadata["execution"]!.GetValue<string>());
        var binding = Assert.Single(metadata["rigidBindings"]!.AsArray())!;
        Assert.Equal(1, binding["sourceNode"]!.GetValue<int>());
        Assert.Equal(1, binding["sourceSkin"]!.GetValue<int>());
        Assert.Equal(0, binding["jointIndex"]!.GetValue<int>());
        Assert.Equal(0, binding["jointNode"]!.GetValue<int>());
        var retained = Assert.Single(metadata["rigidPalettes"]!.AsArray())!;
        Assert.Equal(source.Skins[1].BindMode.ToString(), retained["bindMode"]!.GetValue<string>());
        Assert.Equal(source.Skins[1].InverseBindMatrices.Count, retained["inverseBindCount"]!.GetValue<int>());
        var bytes = graph.LogicalBufferViews[metadata["binaryBufferView"]!.GetValue<int>()].Content.AsSpan();
        Assert.Equal(0, BinaryPrimitives.ReadInt32LittleEndian(bytes[retained["jointByteOffset"]!.GetValue<int>()..]));
        if (!jointLocal)
        {
            var start = retained["inverseBindByteOffset"]!.GetValue<int>();
            for (var lane = 0; lane < 16; lane++)
                Assert.Equal(BitConverter.SingleToInt32Bits(source.Skins[1].InverseBindMatrices[0][lane / 4, lane % 4]),
                    BinaryPrimitives.ReadInt32LittleEndian(bytes[(start + lane * sizeof(float))..]));
        }
        Assert.Same(original, source.Nodes[1]);
        Assert.Equal(new SceneRigidSkinBinding(1, 0), original.RigidSkinBinding);
    }

    /// <summary>Generic palette policies and animated raw sources cannot bypass unsupported complete-output admission.</summary>
    /// <param name="rawJoint">Whether the selected joint carries a qualified raw frame.</param>
    /// <param name="animated">Whether an original complete clip must be retained.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task UnsupportedBindingsRefuseWithoutRemovingSource(bool rawJoint, bool animated)
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document(rawJoint, false, animated);
        SceneValidation.ValidateStructure(source, token);
        var writer = new ModelGlbWriter();
        var options = new ModelConvertOptions();
        var environment = await writer.PreflightAsync(options.WriterOptions, token);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, options, token));
        Assert.False(plan.IsSupported);
        Assert.Throws<NotSupportedException>(() => writer.ResolveFidelity(plan, token));
        await Assert.ThrowsAsync<NotSupportedException>(() =>
            writer.WriteAsync(new ModelWriteRequest(plan, Path.Combine(_directory, "refused.glb")), token));
        foreach (var intent in new[] { GltfExportIntent.Viewer, GltfExportIntent.Interchange, GltfExportIntent.InterchangeWithMatrixSidecar })
            Assert.Throws<NotSupportedException>(() => SceneGltfBuilder.Build(source, intent, token));
        Assert.NotNull(source.Nodes[1].RigidSkinBinding);
        Assert.Equal(animated ? 1 : 0, source.Animations.Count);
        Assert.False(Directory.Exists(_directory));
    }

    /// <summary>Creates a rigid-only referenced palette after an unused palette, with exact ordinary normal semantics.</summary>
    /// <param name="rawJoint">Selects raw or ordinary joint arithmetic.</param><param name="jointLocal">Retains empty inverse storage.</param>
    /// <param name="animated">Retains an empty complete source clip for refusal testing.</param>
    /// <returns>A valid original hierarchy with no vertex skin influences.</returns>
    private static ModelDocument Document(bool rawJoint, bool jointLocal, bool animated)
    {
        var transform = new SceneGrannySrt(new Vector3(2, 3, 5), Quaternion.Identity, Matrix4x4.CreateScale(2));
        var frame = new SceneGranny2Frame(transform, (SceneGranny2TransformComponents)7, SceneGranny2Precision.Pc24);
        var joint = rawJoint ? new SceneNode("joint", frame, [1]) : new SceneNode("joint", frame.ToLocalMatrix(), [1]);
        var inverse = Matrix4x4.CreateScale(.5f) * Matrix4x4.CreateTranslation(-1, -1.5f, -2.5f);
        inverse.M12 = BitConverter.Int32BitsToSingle(int.MinValue);
        var skin = new SceneSkin("rigid palette", [0], jointLocal ? [] : [inverse], 0)
            { BindMode = jointLocal ? SceneSkinBindMode.JointLocalIdentity : SceneSkinBindMode.InverseBind };
        var triangle = new ScenePrimitive("triangle",
            [new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
                new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)], [0, 1, 2]);
        return new ModelDocument("fixture", "rigid source", [new SceneDefinition("scene", [0])],
            [joint, new SceneNode("rigid", Matrix4x4.Identity, meshIndex: 0) { RigidSkinBinding = new SceneRigidSkinBinding(1, 0) }],
            [new SceneMesh("mesh", [triangle])], skins: [new SceneSkin("unused", [0], [Matrix4x4.Identity], 0), skin],
            animations: animated ? [new SceneAnimation("retained", [], durationSeconds: 1,
                clock: new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Clamp))] : [],
            units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, -Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored));
    }
}
