// SPDX-License-Identifier: 0BSD

using System.Numerics;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks raw candidate factor playback while keeping absent source evidence unavailable to admission.</summary>
public sealed class ModelGltfGranny2CandidateFactorTests
{
    private const string TemporaryDirectoryPrefix = "multitool-granny2-candidate-";
    private static readonly float[] SourceTimes = [0, 1];
    private static readonly float[] CandidateTimes = [0, .5f, 1];
    private static readonly float[] PointTime = [0];
    private static readonly float[] SourceTranslations = [1, 2, 3, 3, 4, 5];
    private static readonly float[] RawRotation = [.25f, -.5f, .75f, 1.25f];
    private static readonly Matrix4x4[] IdentityMatrix = [Matrix4x4.Identity];

    private static readonly float[][] InvalidTimes =
    [
        [0, 0], [1, 0], [-1, 0], [0, float.NaN], [0, float.PositiveInfinity],
        [BitConverter.Int32BitsToSingle(int.MinValue), 1]
    ];

    /// <summary>
    ///     The existing helper channel path serializes sampled native translation and nonunit rotation without source
    ///     admission.
    /// </summary>
    [Fact]
    public void SavedCandidateHelpersMatchNativeMatricesAtTheRetainedSampleKeys()
    {
        var token = TestContext.Current.CancellationToken;
        var sourceTrack = RawTrack(token);
        var source = Document(sourceTrack);
        SceneValidation.ValidateStructure(source, token);
        var input = new ModelGltfAnimatedAffineInput(sourceTrack, CandidateTimes, SampleValues(sourceTrack, token),
            token);
        var factors = ModelGltfAnimatedAffineConversion.Lower(input, token);
        var track = new ModelGltfGrannySrtTrack(0, 0, sourceTrack, factors);
        var plan = CandidatePlan(track);
        var channels = ModelGltfGrannySrtAnimation.Channels(source, 0, plan, [], token).ToArray();
        var stage = new ModelDocument(source.SourceFormat, source.Name, source.Scenes,
            [new SceneNode(source.Nodes[0].Name, source.Nodes[0].LocalTransform, meshIndex: 0)], source.Meshes,
            animations: [new SceneAnimation("candidate", [], transformTracks: channels, durationSeconds: 1)]);
        stage = ModelGltfAffineLowering.Apply(stage, plan.Recipes, token);
        Assert.All(stage.Nodes, static node => Assert.Null(node.Granny2Transform));
        var graph = SceneGltfBuilder.Build(stage, GltfExportIntent.Interchange, token);
        var layers = ModelGltfLayers.Plan(source, new ModelConvertOptions().Layers, token);
        ModelGltfSingletonMatrixMetadata.Apply(graph.Model, source, plan, layers, token);
        Assert.Null(graph.Model.Extras?[ModelGltfSingletonMatrixMetadata.ExtrasName]);

        var directory = Directory.CreateTempSubdirectory(TemporaryDirectoryPrefix).FullName;
        try
        {
            var path = Path.Combine(directory, "candidate.glb");
            GltfExporter.SaveToPathWithLength(graph, path, true, token);
            var readback = ModelRoot.Load(path);
            var clip = Assert.Single(readback.LogicalAnimations);
            Assert.Equal(4, clip.Channels.Count);
            Assert.Equal(1, readback.LogicalNodes[0].VisualParent.LogicalIndex);
            Assert.Equal(0, readback.LogicalNodes[0].Mesh.LogicalIndex);
            foreach (var seconds in CandidateTimes)
            {
                Assert.Contains(seconds, factors.Times);
                var native = sourceTrack.Granny2Srt!.SampleFrame(seconds, token)
                    .ComposeWorld(Matrix4x4.Identity, token);
                var actual = readback.LogicalNodes[0].GetWorldMatrix(clip, seconds);
                AssertMatrixClose(native, actual);
                Assert.Equal(new Vector3(1 + 2 * seconds, 2 + 2 * seconds, 3 + 2 * seconds), native.Translation);
            }
        }
        finally
        {
            DeleteTestDirectory(directory);
        }

        Assert.False(track.HasSourceEvidence);
        Assert.Same(sourceTrack, track.Source);
        Assert.Same(factors, track.Factors);
        Assert.Same(sourceTrack, input.CandidateSource);
        Assert.Equal(RawRotation, sourceTrack.Granny2Srt!.Rotation!.ControlPoints);
        Assert.Equal(SourceTranslations, sourceTrack.Granny2Srt.Translation!.ControlPoints);
        Assert.Empty(sourceTrack.Matrices);
    }

    /// <summary>Independent factor accuracy cannot be read as a zero source, clock or combined conversion error.</summary>
    [Fact]
    public void CandidateFactorEvidenceCannotEnterSourceQualifiedCertificates()
    {
        var token = TestContext.Current.CancellationToken;
        var source = RawTrack(token);
        var input = new ModelGltfAnimatedAffineInput(source, CandidateTimes, SampleValues(source, token), token);
        var factors = ModelGltfAnimatedAffineConversion.Lower(input, token);
        Assert.Equal(ModelGltfAnimatedAffineOrigin.Granny2Candidate, input.Origin);
        Assert.False(input.HasSourceEvidence);
        Assert.Null(input.GrannySource);
        Assert.Null(input.OrdinaryMatrix);
        Assert.Throws<InvalidOperationException>(() => _ = input.Source);
        Assert.Throws<InvalidOperationException>(() => _ = factors.Source);
        Assert.Throws<InvalidOperationException>(() => _ = input.MaximumAbsoluteComponentError);
        Assert.Throws<InvalidOperationException>(() => _ = input.MaximumAbsoluteClockError);
        Assert.Throws<InvalidOperationException>(() => _ = input.MaximumClockKeyErrorUlp);
        foreach (var chord in input.Segments)
        {
            Assert.False(chord.HasSourceEvidence);
            Assert.Throws<InvalidOperationException>(() => _ = chord.MaximumAbsoluteComponentError);
            Assert.Throws<InvalidOperationException>(() => _ = chord.MaximumAbsoluteBridgeError);
            Assert.Throws<InvalidOperationException>(() => _ = chord.MaximumBoundaryShiftSeconds);
        }

        foreach (var segment in factors.Segments.Prepend(factors.FirstPoint))
        {
            Assert.False(segment.HasSourceEvidence);
            Assert.InRange(segment.MaximumAbsoluteFactorError / segment.ReferenceMagnitude,
                0, ModelGltfAnimatedAffineConversion.MaximumNormalizedFactorError);
            Assert.Throws<InvalidOperationException>(() => _ = segment.MaximumAbsoluteSourceError);
            Assert.Throws<InvalidOperationException>(() => _ = segment.MaximumAbsoluteBridgeError);
            Assert.Throws<InvalidOperationException>(() => _ = segment.MaximumBoundaryShiftSeconds);
            Assert.Throws<InvalidOperationException>(() => _ = segment.MaximumAbsoluteComponentError);
            Assert.Throws<InvalidOperationException>(() => _ = segment.MaximumAbsoluteBridgedComponentError);
        }

        Assert.Throws<NotSupportedException>(() => ModelGltfTrsDestinationCertificate.Analyze(factors, token));
        Assert.Throws<NotSupportedException>(() =>
            ModelGltfTrsDestinationCertificate.AnalyzeWindow(factors, 0, .5f, token));
        var track = new ModelGltfGrannySrtTrack(0, 0, source, factors);
        Assert.Throws<NotSupportedException>(() => _ = track.Destination);
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var unqualified = new ModelGltfTrsDestinationResult(factors, identity, identity, identity, 0, 0, 0);
        Assert.Throws<NotSupportedException>(() => new ModelGltfGrannySrtTrack(0, 0, source, unqualified));
        Assert.Throws<NotSupportedException>(() =>
            ModelGltfGrannySrtFidelity.Rows(0, "candidate", unqualified, token).ToArray());
    }

    /// <summary>Caller edits after input publication cannot rewrite the sampled chord or its subsequent factorization.</summary>
    [Fact]
    public void CandidateInputOwnsItsTimesAndMatrixComponents()
    {
        var token = TestContext.Current.CancellationToken;
        var source = RawTrack(token);
        var times = CandidateTimes.ToArray();
        var values = SampleValues(source, token);
        var originalValues = values.ToArray();
        var input = new ModelGltfAnimatedAffineInput(source, times, values, token);
        times[0] = 99;
        values[0] = float.NaN;
        Assert.Equal(CandidateTimes, input.Times);
        Assert.Equal(originalValues, input.Values);
        if (input.Values is IList<float> mutableValues)
        {
            Assert.Throws<NotSupportedException>(() => mutableValues[0] = 50);
        }

        var factors = ModelGltfAnimatedAffineConversion.Lower(input, token);
        Assert.Same(input, factors.Input);
        AssertMatrixClose(source.Granny2Srt!.SampleFrame(0, token).ComposeWorld(Matrix4x4.Identity, token),
            factors.Children[0].ToMatrix() * factors.Parents[0].ToMatrix());
        Assert.Throws<ArgumentException>(() => new ModelGltfGrannySrtTrack(0, 0, RawTrack(token), factors));
    }

    /// <summary>Malformed candidates and cancellation fail before publishing helper arrays or partial source evidence.</summary>
    [Fact]
    public void InvalidShapeTimesAndCancellationCannotPublishCandidateFactors()
    {
        var token = TestContext.Current.CancellationToken;
        var source = RawTrack(token);
        var values = SampleValues(source, token);
        Assert.Throws<ArgumentNullException>(() =>
            new ModelGltfAnimatedAffineInput(null!, CandidateTimes, values, token));
        Assert.Throws<ArgumentNullException>(() => new ModelGltfAnimatedAffineInput(source, null!, values, token));
        Assert.Throws<ArgumentNullException>(() =>
            new ModelGltfAnimatedAffineInput(source, CandidateTimes, null!, token));
        Assert.Throws<NotSupportedException>(() => new ModelGltfAnimatedAffineInput(source, [], [], token));
        Assert.Throws<ArgumentException>(() =>
            new ModelGltfAnimatedAffineInput(source, CandidateTimes, new float[47], token));
        foreach (var times in InvalidTimes)
        {
            Assert.Throws<ArgumentException>(() =>
                new ModelGltfAnimatedAffineInput(source, times, new float[32], token));
        }

        var ordinary = new SceneMatrixTrack(0, PointTime, IdentityMatrix, SceneMatrixInterpolation.LinearClamped);
        Assert.Throws<ArgumentException>(() =>
            new ModelGltfAnimatedAffineInput(ordinary, CandidateTimes, values, token));
        var malformed = values.ToArray();
        malformed[7] = float.NaN;
        Assert.Throws<ArgumentException>(() =>
            new ModelGltfAnimatedAffineInput(source, CandidateTimes, malformed, token));
        var input = new ModelGltfAnimatedAffineInput(source, CandidateTimes, values, token);
        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(token);
        canceled.Cancel();
        Assert.Equal(canceled.Token, Assert.Throws<OperationCanceledException>(() =>
            new ModelGltfAnimatedAffineInput(source, CandidateTimes, values, canceled.Token)).CancellationToken);
        Assert.Equal(canceled.Token, Assert.Throws<OperationCanceledException>(() =>
            ModelGltfAnimatedAffineConversion.Lower(input, canceled.Token)).CancellationToken);
    }

    /// <summary>
    ///     Candidate factors remain unqualified locally while the registered writer supplies independent complete
    ///     geometry evidence.
    /// </summary>
    [Fact]
    public async Task OriginalRawAnimationReceivesIndependentWriterAdmission()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document(RawTrack(token));
        SceneValidation.ValidateStructure(source, token);
        var writer = new ModelGlbWriter();
        var environment = await writer.PreflightAsync(new Dictionary<string, string>(), token);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, new ModelConvertOptions(), token));
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        Assert.False(Assert.Single(plan.GrannySrt.Tracks).HasSourceEvidence);
        Assert.Throws<NotSupportedException>(() => SceneGltfBuilder.Build(source, GltfExportIntent.Interchange, token));
        var resolved = writer.ResolveFidelity(plan, token);
        var position = Assert.Single(resolved.Rows, static row =>
            row.Target.Kind == SceneElementKind.Animation && row.Target.Index == 0 &&
            row.FeatureId == "transform/granny2-animated-position");
        var normal = Assert.Single(resolved.Rows, static row =>
            row.Target.Kind == SceneElementKind.Animation && row.Target.Index == 0 &&
            row.FeatureId == "transform/granny2-animated-normal");
        Assert.True(position.Bounds!.IsWithinLimit);
        Assert.True(normal.Bounds!.IsWithinLimit);
        var directory = Directory.CreateTempSubdirectory(TemporaryDirectoryPrefix).FullName;
        try
        {
            var path = Path.Combine(directory, "certified.glb");
            var result = await writer.WriteAsync(new ModelWriteRequest(plan, path), token);
            Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
            Assert.Equal(resolved.Rows, result.Fidelity.Rows);
            var graph = ModelRoot.Load(path);
            var clip = Assert.Single(graph.LogicalAnimations);
            Assert.Equal(source.Animations[0].Name, clip.Name);
            var raw = source.Animations[0].MatrixTracks[0].Granny2Srt!;
            for (var sample = 0; sample <= 16; sample++)
            {
                var seconds = sample / 16f;
                AssertMatrixClose(raw.SampleFrame(seconds, token).ComposeWorld(Matrix4x4.Identity, token),
                    graph.LogicalNodes[0].GetWorldMatrix(clip, seconds));
            }

            Assert.Equal(RawRotation, raw.Rotation!.ControlPoints);
            Assert.Equal(SourceTranslations, raw.Translation!.ControlPoints);
            Assert.Empty(source.Animations[0].MatrixTracks[0].Matrices);
        }
        finally
        {
            DeleteTestDirectory(directory);
        }
    }

    /// <summary>Builds a native curve with nonunit authored quaternion controls and varying source translation.</summary>
    /// <param name="token">Cancels raw binding preparation.</param>
    /// <returns>The original raw track targeting node zero.</returns>
    private static SceneMatrixTrack RawTrack(CancellationToken token)
    {
        return new SceneMatrixTrack(0,
            new SceneGranny2SrtCurve(SceneGrannySrt.Identity,
                new SceneGrannyCurve(1, 3, SourceTimes, SourceTranslations),
                new SceneGrannyCurve(0, 4, PointTime, RawRotation),
                null, SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, token));
    }

    /// <summary>Copies direct native samples at the fixture keys without claiming an enclosure between those keys.</summary>
    /// <param name="track">The exact native source owner.</param>
    /// <param name="token">Cancels native sampling.</param>
    /// <returns>Sixteen row-major components per candidate key.</returns>
    private static float[] SampleValues(SceneMatrixTrack track, CancellationToken token)
    {
        var values = new float[CandidateTimes.Length * 16];
        for (var key = 0; key < CandidateTimes.Length; key++)
        {
            var matrix = track.Granny2Srt!.SampleFrame(CandidateTimes[key], token)
                .ComposeWorld(Matrix4x4.Identity, token);
            for (var lane = 0; lane < 16; lane++)
            {
                values[key * 16 + lane] = matrix[lane / 4, lane % 4];
            }
        }

        return values;
    }

    /// <summary>Associates candidate factors with the same identity-rest helper topology used by standard channel lowering.</summary>
    /// <param name="track">The retained raw candidate and independently factored chord.</param>
    /// <returns>A plan carrying no source-qualified fidelity rows.</returns>
    private static ModelGltfGrannySrtPlan CandidatePlan(ModelGltfGrannySrtTrack track)
    {
        var identity = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
        return new ModelGltfGrannySrtPlan(new Dictionary<int, ModelGltfAffineNode>
            { [0] = new(1, identity, identity, 0, 0) }, [track], [], [0]);
    }

    /// <summary>Provides visible geometry and explicit writer coordinates while preserving the raw source clip.</summary>
    /// <param name="track">Original typed source animation channel.</param>
    /// <returns>The unchanged source fixture.</returns>
    private static ModelDocument Document(SceneMatrixTrack track)
    {
        var rest = new SceneGranny2Frame(SceneGrannySrt.Identity,
            SceneGranny2TransformComponents.Translation | SceneGranny2TransformComponents.Rotation,
            SceneGranny2Precision.Pc24);
        var primitive = new ScenePrimitive("triangle",
        [
            new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ], [0, 1, 2]);
        return new ModelDocument("granny2", "candidate factors", [new SceneDefinition("scene", [0])],
            [new SceneNode("original", rest, meshIndex: 0)],
            [new SceneMesh("mesh", [primitive])],
            animations: [new SceneAnimation("raw", [], matrixTracks: [track], durationSeconds: 1)],
            units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored));
    }

    /// <summary>Checks sampled playback without interpreting a finite regression sample as a continuous source certificate.</summary>
    /// <param name="expected">Direct native matrix at one retained sample key.</param>
    /// <param name="actual">Reconstructed or reloaded helper matrix at that same key.</param>
    private static void AssertMatrixClose(Matrix4x4 expected, Matrix4x4 actual)
    {
        for (var row = 0; row < 4; row++)
        {
            for (var column = 0; column < 4; column++)
            {
                Assert.InRange(Math.Abs((double)expected[row, column] - actual[row, column]), 0, .00002);
            }
        }
    }

    /// <summary>Deletes only this fixture's resolved direct child of the system temporary directory.</summary>
    /// <param name="directory">The unique temporary directory created by this test invocation.</param>
    /// <exception cref="InvalidOperationException">The resolved directory fails this fixture's ownership checks.</exception>
    private static void DeleteTestDirectory(string directory)
    {
        var resolved = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
        var temporaryRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.GetTempPath()));
        if (!string.Equals(Path.GetDirectoryName(resolved), temporaryRoot, StringComparison.OrdinalIgnoreCase) ||
            !Path.GetFileName(resolved).StartsWith(TemporaryDirectoryPrefix, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The Granny 2 candidate test does not own this temporary directory.");
        }

        Directory.Delete(resolved, true);
    }
}
