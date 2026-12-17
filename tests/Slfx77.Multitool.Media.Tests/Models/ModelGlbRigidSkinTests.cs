// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Core.Models.Inspection.Dump;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks certified static rigid palette lowering and explicit unsupported export boundaries.</summary>
public sealed class ModelGlbRigidSkinTests : IDisposable
{
    private static readonly string[] EmptyClipTrackCounts =
    [
        "matrixTrackCount", "transformTrackCount", "eulerRotationTrackCount",
        "morphTrackCount", "morphTargetTrackCount", "propertyTrackCount"
    ];

    private readonly string _directory =
        Path.Combine(Path.GetTempPath(), "mt-rigid-palette-" + Guid.NewGuid().ToString("N"));

    /// <summary>Removes only this test instance's explicitly owned temporary output directory.</summary>
    [SuppressMessage("Sonar", "S3877",
        Justification = "Recursive cleanup must first establish the test's exact ownership boundary.")]
    public void Dispose()
    {
        var path = Path.GetFullPath(_directory);
        var temporary =
            Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) +
            Path.DirectorySeparatorChar;
        if (!path.StartsWith(temporary, StringComparison.OrdinalIgnoreCase) ||
            !Path.GetFileName(path).StartsWith("mt-rigid-palette-", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The rigid palette test cannot remove an unowned directory.");
        }

        if (Directory.Exists(path))
        {
            Directory.Delete(path, true);
        }
    }

    /// <summary>Reopened GLB retains original palettes and metadata-only clips while matching source-pose geometry.</summary>
    /// <param name="jointLocal">Whether the original palette retains empty joint-local inverse storage.</param>
    /// <param name="metadataClip">Whether a channel-free original clip must survive without fabricated playback.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task StaticRigidPaletteHasCertifiedOutputAndExactSourceMetadata(bool jointLocal, bool metadataClip)
    {
        var token = TestContext.Current.CancellationToken;
        var clip = metadataClip
            ? new SceneAnimation("retained", [], "{\"sourceClip\":\"empty-rigid\"}",
                durationSeconds: 1.25f, clock: new SceneAnimationClock(2, BitConverter.Int32BitsToSingle(int.MinValue),
                    0, 2.5f, SceneAnimationCycle.Clamp))
            : null;
        var source = Document(true, jointLocal, clip);
        var snapshot = Snapshot(source, token);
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
        Assert.Same(source, plan.Document);
        Assert.Same(source, plan.Layers.Source);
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
        var normals = primitive.GetVertexAccessor("NORMAL").AsVector3Array();
        var vertices = source.Meshes[0].Primitives[0].Vertices;
        Assert.Equal(positions.Length, local.Count);
        Assert.Equal(vertices.Count, normals.Count);
        for (var vertex = 0; vertex < local.Count; vertex++)
        {
            Assert.InRange(
                Vector3.Distance(positions[vertex],
                    Vector3.Transform(local[vertex], graph.LogicalNodes[1].WorldMatrix)), 0, .0005f);
            var expectedNormal = TransformNormal(vertices[vertex].Normal, pose.WorldMatrices.Span[1]);
            var actualNormal = TransformNormal(normals[vertex], graph.LogicalNodes[1].WorldMatrix);
            Assert.True(AngleDegrees(vertices[vertex].Normal, expectedNormal) > 5);
            Assert.InRange(AngleDegrees(expectedNormal, actualNormal), 0, .1);
        }

        var positionRow = Assert.Single(written.Fidelity.Rows,
            static row => row.FeatureId == "transform/granny2-static-position");
        Assert.InRange(positionRow.Bounds!.ObservedError!.Value, 0, .0005);
        var normalRow = Assert.Single(written.Fidelity.Rows,
            static row => row.FeatureId == "transform/granny2-static-normal");
        Assert.InRange(normalRow.Bounds!.ObservedError!.Value, 0, .1);
        Assert.DoesNotContain(written.Fidelity.Rows, static row => row.Target.Kind == SceneElementKind.Animation &&
                                                                   row.FeatureId.StartsWith(
                                                                       "transform/granny2-animated-",
                                                                       StringComparison.Ordinal));

        var metadata = graph.Extras[ModelGltfGranny2StaticMetadata.ExtrasName]!;
        Assert.Equal(metadataClip ? 3 : 2, metadata["version"]!.GetValue<int>());
        Assert.Equal("sourceMetadataOnly", metadata["execution"]!.GetValue<string>());
        Assert.Equal(source.Animations.Count, metadata["sourceAnimationCount"]!.GetValue<int>());
        var binding = Assert.Single(metadata["rigidBindings"]!.AsArray())!;
        Assert.Equal(1, binding["sourceNode"]!.GetValue<int>());
        Assert.Equal(1, binding["sourceSkin"]!.GetValue<int>());
        Assert.Equal(0, binding["jointIndex"]!.GetValue<int>());
        Assert.Equal(0, binding["jointNode"]!.GetValue<int>());
        var bytes = graph.LogicalBufferViews[metadata["binaryBufferView"]!.GetValue<int>()].Content.AsSpan();
        if (metadataClip)
        {
            var palettes = metadata["palettes"]!.AsArray();
            Assert.Equal(source.Skins.Count, palettes.Count);
            for (var index = 0; index < palettes.Count; index++)
            {
                AssertPalette(bytes, palettes[index]!, source.Skins[index], index);
            }

            Assert.Null(metadata["rigidPalettes"]);
            AssertEmptyClip(bytes, metadata, clip!);
            Assert.Same(clip, Assert.Single(source.Animations));
        }
        else
        {
            AssertPalette(bytes, Assert.Single(metadata["rigidPalettes"]!.AsArray())!, source.Skins[1], 1);
        }

        Assert.Same(original, source.Nodes[1]);
        Assert.Equal(new SceneRigidSkinBinding(1, 0), original.RigidSkinBinding);
        AssertDirectGraphRefused(source, token);
        Assert.Equal(snapshot, Snapshot(source, token));
        Assert.Equal(path, Assert.Single(Directory.GetFileSystemEntries(_directory)));
    }

    /// <summary>Generic palette policies and animated raw sources cannot bypass unsupported complete-output admission.</summary>
    /// <param name="rawJoint">Whether the selected joint carries a qualified raw frame.</param>
    /// <param name="animated">Whether a driven Euler parent requires unavailable complete-clip evidence.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task UnsupportedBindingsRefuseWithoutRemovingSource(bool rawJoint, bool animated)
    {
        var token = TestContext.Current.CancellationToken;
        var source = animated ? UnsupportedAnimatedDocument() : Document(rawJoint, false, null);
        var snapshot = Snapshot(source, token);
        SceneValidation.ValidateStructure(source, token);
        var writer = new ModelGlbWriter();
        var options = new ModelConvertOptions(overwrite: true);
        var environment = await writer.PreflightAsync(options.WriterOptions, token);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, options, token));
        Assert.False(plan.IsSupported);
        Assert.Contains(animated
                ? "Granny 2 geometry conversion requires separate Euler, basis and morph evidence; complete clips cannot be dropped."
                : "Static rigid palette lowering currently requires the selected joint's qualified Granny 2 frame.",
            plan.Limitations);
        Assert.Throws<NotSupportedException>(() => writer.ResolveFidelity(plan, token));
        var path = Path.Combine(_directory, "refused.glb");
        await Assert.ThrowsAsync<NotSupportedException>(() =>
            writer.WriteAsync(new ModelWriteRequest(plan, path), token));
        AssertDirectGraphRefused(source, token);
        Assert.NotNull(source.Nodes[1].RigidSkinBinding);
        Assert.Equal(animated ? 1 : 0, source.Animations.Count);
        Assert.False(Directory.Exists(_directory));

        Directory.CreateDirectory(_directory);
        byte[] existing = [0x72, 0x69, 0x67, 0x69, 0x64];
        await File.WriteAllBytesAsync(path, existing, token);
        await Assert.ThrowsAsync<NotSupportedException>(() =>
            writer.WriteAsync(new ModelWriteRequest(plan, path), token));
        Assert.Equal(existing, await File.ReadAllBytesAsync(path, token));
        Assert.Equal(path, Assert.Single(Directory.GetFileSystemEntries(_directory)));
        Assert.Equal(snapshot, Snapshot(source, token));
    }

    /// <summary>Retains exact original palette identity and every ordered inverse-bind bit, including signed zero.</summary>
    private static void AssertPalette(ReadOnlySpan<byte> bytes, JsonNode retained, SceneSkin source, int sourceIndex)
    {
        Assert.Equal(sourceIndex, retained["sourceSkin"]!.GetValue<int>());
        Assert.Equal(source.Name, retained["name"]!.GetValue<string>());
        Assert.Equal(source.BindMode.ToString(), retained["bindMode"]!.GetValue<string>());
        Assert.Equal(source.SkeletonRootNodeIndex, retained["skeletonRootNode"]?.GetValue<int>());
        Assert.Equal(source.JointNodeIndices.Count, retained["jointCount"]!.GetValue<int>());
        Assert.Equal(source.InverseBindMatrices.Count, retained["inverseBindCount"]!.GetValue<int>());
        var joints = retained["jointByteOffset"]!.GetValue<int>();
        for (var index = 0; index < source.JointNodeIndices.Count; index++)
        {
            Assert.Equal(source.JointNodeIndices[index],
                BinaryPrimitives.ReadInt32LittleEndian(bytes[(joints + index * sizeof(int))..]));
        }

        var inverses = retained["inverseBindByteOffset"]!.GetValue<int>();
        for (var index = 0; index < source.InverseBindMatrices.Count; index++)
        {
            for (var lane = 0; lane < 16; lane++)
            {
                AssertFloatBits(bytes, inverses + (index * 16 + lane) * sizeof(float),
                    source.InverseBindMatrices[index][lane / 4, lane % 4]);
            }
        }
    }

    /// <summary>Checks absent executable mappings and the complete original channel-free clip's stored Float32 clock.</summary>
    private static void AssertEmptyClip(ReadOnlySpan<byte> bytes, JsonNode metadata, SceneAnimation source)
    {
        Assert.Equal(0, metadata["preparedAnimationCount"]!.GetValue<int>());
        Assert.Equal(0, metadata["outputAnimationCount"]!.GetValue<int>());
        var retained = Assert.Single(metadata["clips"]!.AsArray())!;
        Assert.Equal(0, retained["sourceAnimation"]!.GetValue<int>());
        Assert.Null(retained["preparedAnimation"]);
        Assert.Null(retained["outputAnimation"]);
        Assert.Equal(source.Name, retained["name"]!.GetValue<string>());
        Assert.Equal(source.ExtrasJson, retained["extrasJson"]!.GetValue<string>());
        AssertFloatBits(bytes, retained["durationByteOffset"]!.GetValue<int>(), source.DurationSeconds!.Value);
        foreach (var key in EmptyClipTrackCounts)
        {
            Assert.Equal(0, retained[key]!.GetValue<int>());
        }

        Assert.Empty(retained["tracks"]!.AsArray());
        Assert.Empty(retained["events"]!.AsArray());
        var clock = retained["clock"]!;
        var originalClock = Assert.IsType<SceneAnimationClock>(source.Clock);
        Assert.Equal(originalClock.Cycle.ToString(), clock["cycle"]!.GetValue<string>());
        var offset = clock["valuesByteOffset"]!.GetValue<int>();
        ReadOnlySpan<float> values =
        [
            originalClock.Frequency, originalClock.PhaseSeconds, originalClock.StartSeconds, originalClock.StopSeconds
        ];
        for (var index = 0; index < values.Length; index++)
        {
            AssertFloatBits(bytes, offset + index * sizeof(float), values[index]);
        }
    }

    /// <summary>Compares stored scalar bits without normalizing negative zero or reusing writer metadata encoders.</summary>
    private static void AssertFloatBits(ReadOnlySpan<byte> bytes, int offset, float expected)
    {
        Assert.Equal(BitConverter.SingleToInt32Bits(expected), BinaryPrimitives.ReadInt32LittleEndian(bytes[offset..]));
    }

    /// <summary>Computes ordinary rigid normals from the original published world or independently decoded output world.</summary>
    private static Vector3 TransformNormal(Vector3 value, Matrix4x4 world)
    {
        Assert.True(Matrix4x4.Invert(world, out var inverse));
        return Vector3.Normalize(Vector3.TransformNormal(value, Matrix4x4.Transpose(inverse)));
    }

    /// <summary>Measures direction error independently of the writer's bounds and normal-length accounting.</summary>
    private static double AngleDegrees(Vector3 first, Vector3 last)
    {
        var x = (double)first.Y * last.Z - (double)first.Z * last.Y;
        var y = (double)first.Z * last.X - (double)first.X * last.Z;
        var z = (double)first.X * last.Y - (double)first.Y * last.X;
        var dot = (double)first.X * last.X + (double)first.Y * last.Y + (double)first.Z * last.Z;
        return Math.Atan2(Math.Sqrt(x * x + y * y + z * z), dot) * (180 / Math.PI);
    }

    /// <summary>Direct graph entry points remain refused even when the certified writer can lower static geometry.</summary>
    private static void AssertDirectGraphRefused(ModelDocument source, CancellationToken token)
    {
        foreach (var intent in new[]
                 {
                     GltfExportIntent.Viewer, GltfExportIntent.Interchange,
                     GltfExportIntent.InterchangeWithMatrixSidecar
                 })
        {
            Assert.Throws<NotSupportedException>(() => SceneGltfBuilder.Build(source, intent, token));
        }
    }

    /// <summary>Captures every retained source value before and after writer work; the fixture has no external payloads.</summary>
    private static byte[] Snapshot(ModelDocument source, CancellationToken token)
    {
        using var output = new MemoryStream();
        ModelDocumentJsonWriter.Write(output, source, token);
        return output.ToArray();
    }

    /// <summary>Drives an ordinary parent without targeting a raw rest frame or rigid node with incompatible channels.</summary>
    private static ModelDocument UnsupportedAnimatedDocument()
    {
        var track = new SceneEulerRotationTrack(2, SceneEulerOrder.Xyz,
            new SceneCurve(1, [0, 1], [0, .25f]), new SceneCurve(1, [0], [0]), new SceneCurve(1, [0], [0]));
        var clip = new SceneAnimation("unsupported Euler", [], durationSeconds: 1, eulerRotationTracks: [track]);
        var source = Document(true, false, clip);
        var parent = new SceneNode("Euler parent", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), [0]);
        return new ModelDocument(source.SourceFormat, source.Name, [new SceneDefinition("scene", [2])],
            [source.Nodes[0], source.Nodes[1], parent], source.Meshes, skins: source.Skins,
            animations: source.Animations,
            units: source.Units, sourceBasis: source.SourceBasis);
    }

    /// <summary>Creates a rigid-only referenced palette after an unused palette, with exact ordinary normal semantics.</summary>
    /// <param name="rawJoint">Selects raw or ordinary joint arithmetic.</param>
    /// <param name="jointLocal">Retains empty inverse storage.</param>
    /// <param name="animation">Optional original clip, including a valid metadata-only clip with no driven channels.</param>
    /// <returns>A valid original hierarchy with no vertex skin influences.</returns>
    private static ModelDocument Document(bool rawJoint, bool jointLocal, SceneAnimation? animation)
    {
        var transform = new SceneGrannySrt(new Vector3(2, 3, 5), Quaternion.Identity, Matrix4x4.CreateScale(2, 3, 4));
        var frame = new SceneGranny2Frame(transform, (SceneGranny2TransformComponents)7, SceneGranny2Precision.Pc24);
        var joint = rawJoint ? new SceneNode("joint", frame, [1]) : new SceneNode("joint", frame.ToLocalMatrix(), [1]);
        var inverse = Matrix4x4.CreateScale(.5f) * Matrix4x4.CreateTranslation(-1, -1.5f, -2.5f);
        inverse.M12 = BitConverter.Int32BitsToSingle(int.MinValue);
        var skin = new SceneSkin("rigid palette", [0], jointLocal ? [] : [inverse], 0)
            { BindMode = jointLocal ? SceneSkinBindMode.JointLocalIdentity : SceneSkinBindMode.InverseBind };
        var triangle = new ScenePrimitive("triangle",
        [
            new SceneVertex(Vector3.Zero, Vector3.Normalize(new Vector3(1, 2, 3)), Vector4.One, Vector2.Zero),
            new SceneVertex(Vector3.UnitX, Vector3.Normalize(new Vector3(3, 1, 2)), Vector4.One, Vector2.UnitX),
            new SceneVertex(Vector3.UnitY, Vector3.Normalize(new Vector3(2, 3, 1)), Vector4.One, Vector2.UnitY)
        ], [0, 1, 2]);
        return new ModelDocument("fixture", "rigid source", [new SceneDefinition("scene", [0])],
            [
                joint,
                new SceneNode("rigid", Matrix4x4.Identity, meshIndex: 0)
                    { RigidSkinBinding = new SceneRigidSkinBinding(1, 0) }
            ],
            [new SceneMesh("mesh", [triangle])], skins: [new SceneSkin("unused", [0], [Matrix4x4.Identity], 0), skin],
            animations: animation is null ? [] : [animation],
            units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, -Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored));
    }
}
