using System.Numerics;
using SharpGLTF.Geometry;
using SharpGLTF.Geometry.VertexTypes;
using SharpGLTF.Materials;
using SharpGLTF.Scenes;
using SharpGLTF.Transforms;
using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.Media.Validation;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Validation;

/// <summary>Runs the real, restored Khronos glTF Validator. Opt in with MULTITOOL_GLTF_VALIDATOR_TESTS=1.</summary>
/// <remarks>
///     When opted in, a missing or wrong validator FAILS these tests rather than skipping them, so an enabled run
///     can never pass without validating. Restore the validator with <see cref="KhronosGltfValidator.RestoreCommand" />.
/// </remarks>
public sealed class KhronosGltfValidatorInstalledTests
{
    /// <summary>The opt-in environment variable.</summary>
    private const string OptInVariable = "MULTITOOL_GLTF_VALIDATOR_TESTS";

    /// <summary>The located validator is the pinned release.</summary>
    [Fact]
    public async Task InstalledValidatorReportsThePinnedVersion()
    {
        var validator = await RequireValidatorAsync();
        Assert.Equal(KhronosGltfValidator.Pin.Version, validator.Version);
        Assert.Equal("2.0.0-dev.3.10", validator.Version);
        Assert.True(validator.MatchesPin);
        Assert.Matches("^[0-9a-f]{64}$", validator.Sha256);
    }

    /// <summary>A single triangle encoded by the shared exporter validates with no errors and no warnings.</summary>
    [Fact]
    public async Task ExportedTriangleHasNoErrorsOrWarnings()
    {
        var validator = await RequireValidatorAsync();
        var report = await KhronosGltfValidator.ValidateBytesAsync(validator, CreateTriangleGlb(),
            TestContext.Current.CancellationToken);
        Assert.True(report.NumErrors == 0 && report.NumWarnings == 0,
            "Unexpected issues: " + string.Join("; ", report.Messages.Select(message =>
                $"{message.Severity} {message.Code} {message.Pointer}{message.Offset}: {message.Message}")));
        Assert.Equal(0, report.ExitCode);
        Assert.Equal(KhronosGltfValidator.Pin.Version, report.ValidatorVersion);
        Assert.True(report.Passes(GltfValidationPolicy.ErrorsAndWarningsFail));
    }

    /// <summary>A truncated GLB is reported as a validation error with a nonzero exit code.</summary>
    [Fact]
    public async Task CorruptedGlbReportsErrors()
    {
        var validator = await RequireValidatorAsync();
        var corrupted = CreateTriangleGlb().AsMemory(0, 40);
        var report =
            await KhronosGltfValidator.ValidateBytesAsync(validator, corrupted, TestContext.Current.CancellationToken);
        Assert.True(report.NumErrors > 0);
        Assert.NotEqual(0, report.ExitCode);
        Assert.Contains(report.Messages, message => message.Severity == GltfValidationSeverity.Error);
        Assert.False(report.Passes(GltfValidationPolicy.ErrorsFail));
    }

    /// <summary>Skips unless opted in, then requires a pinned validator to be found.</summary>
    /// <returns>The located validator.</returns>
    private static async Task<GltfValidatorLocation> RequireValidatorAsync()
    {
        Assert.SkipUnless(Environment.GetEnvironmentVariable(OptInVariable) == "1",
            $"Set {OptInVariable}=1 to run the installed Khronos glTF Validator tests.");
        var lookup = await KhronosGltfValidator.LocateAsync(cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(lookup.Status == GltfValidatorLookupStatus.Found,
            $"{OptInVariable}=1 but no pinned validator was found ({lookup.Status}): {lookup.Problem} " +
            $"Probed: {string.Join(" | ", lookup.Probed)}");
        return lookup.Location!;
    }

    /// <summary>Encodes one front-facing triangle with normals through the shared GLB exporter.</summary>
    /// <returns>The GLB bytes.</returns>
    private static byte[] CreateTriangleGlb()
    {
        var material = new MaterialBuilder("triangle");
        var mesh = new MeshBuilder<VertexPositionNormal>("triangle");
        mesh.UsePrimitive(material).AddTriangle(
            new VertexPositionNormal(new Vector3(0, 0, 0), Vector3.UnitZ),
            new VertexPositionNormal(new Vector3(1, 0, 0), Vector3.UnitZ),
            new VertexPositionNormal(new Vector3(0, 1, 0), Vector3.UnitZ));
        var scene = new SceneBuilder();
        scene.AddRigidMesh(mesh, AffineTransform.Identity);
        var document = new GltfDocument(scene.ToGltf2(), "fixture", "triangle", GltfExportIntent.Viewer);
        return GltfExporter.Encode(document, TestContext.Current.CancellationToken);
    }
}
