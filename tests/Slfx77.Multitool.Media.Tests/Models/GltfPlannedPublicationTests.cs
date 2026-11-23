using System.Numerics;
using SharpGLTF.Memory;
using SharpGLTF.Schema2;
using SharpGLTF.Validation;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>
///     Checks the exact-path GLB publication boundary using real graphs and independently owned temporary
///     directories.
/// </summary>
public sealed class GltfPlannedPublicationTests
{
    /// <summary>
    ///     A planned filename retains its complete spelling, including an uppercase extension, and matches legacy
    ///     encoding bytes.
    /// </summary>
    [Fact]
    public void ExactUppercaseDestinationMatchesLegacySaveBytes()
    {
        var directory = NewFixtureDirectory();
        try
        {
            var document = CreateDocument();
            var expectedPath = Path.Combine(directory, "MiXeD model.GLB");
            var actualPath = GltfExporter.SaveToPath(document, expectedPath,
                cancellationToken: TestContext.Current.CancellationToken);
            var legacyPath = GltfExporter.Save(document, directory, "legacy",
                cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(expectedPath, actualPath);
            Assert.Contains(Directory.GetFiles(directory), path =>
                StringComparer.Ordinal.Equals(Path.GetFileName(path), "MiXeD model.GLB"));
            Assert.Equal(File.ReadAllBytes(legacyPath), File.ReadAllBytes(actualPath));
            var restored = ModelRoot.Load(actualPath);
            Assert.Single(restored.LogicalMeshes);
            Assert.Equal(new[] { Vector3.Zero, Vector3.UnitX, Vector3.UnitY },
                restored.LogicalMeshes[0].Primitives[0].GetVertexAccessor("POSITION").AsVector3Array());
            Assert.Equal(2, Directory.GetFiles(directory).Length);
        }
        finally
        {
            RemoveOwnedFixture(directory);
        }
    }

    /// <summary>
    ///     Default no-overwrite publication preserves a completed destination and removes only the stage created by this
    ///     call.
    /// </summary>
    [Fact]
    public void ExistingDestinationAndUnrelatedOrphanSurviveNoOverwriteFailure()
    {
        var directory = NewFixtureDirectory();
        Directory.CreateDirectory(directory);
        try
        {
            var output = Path.Combine(directory, "planned.GLB");
            var orphan = Path.Combine(directory, ".planned.GLB.0123456789abcdef0123456789abcdef.tmp");
            byte[] original = [1, 2, 3, 4];
            byte[] orphanBytes = [9, 8, 7];
            File.WriteAllBytes(output, original);
            File.WriteAllBytes(orphan, orphanBytes);

            Assert.Throws<IOException>(() => GltfExporter.SaveToPath(CreateDocument(), output,
                cancellationToken: TestContext.Current.CancellationToken));

            Assert.Equal(original, File.ReadAllBytes(output));
            Assert.Equal(orphanBytes, File.ReadAllBytes(orphan));
            Assert.Equal(2, Directory.GetFiles(directory).Length);
        }
        finally
        {
            RemoveOwnedFixture(directory);
        }
    }

    /// <summary>Explicit replacement commits a complete GLB to the original exact filename while retaining unrelated files.</summary>
    [Fact]
    public void ExplicitOverwriteReplacesOnlyTheCompletedDestination()
    {
        var directory = NewFixtureDirectory();
        Directory.CreateDirectory(directory);
        try
        {
            var output = Path.Combine(directory, "planned.GLB");
            var unrelated = Path.Combine(directory, "keep.txt");
            File.WriteAllBytes(output, [1, 2, 3]);
            File.WriteAllText(unrelated, "retain this file");
            var document = CreateDocument();
            var expectedBytes = GltfExporter.Encode(document, TestContext.Current.CancellationToken);

            var actual = GltfExporter.SaveToPath(document, output, true,
                TestContext.Current.CancellationToken);

            Assert.Equal(output, actual);
            Assert.Equal(expectedBytes, File.ReadAllBytes(output));
            Assert.Equal("retain this file", File.ReadAllText(unrelated));
            Assert.Single(ModelRoot.Load(output).LogicalMeshes);
            Assert.Equal(2, Directory.GetFiles(directory).Length);
        }
        finally
        {
            RemoveOwnedFixture(directory);
        }
    }

    /// <summary>A pre-canceled valid request creates neither the output's missing parent directory nor a staging file.</summary>
    [Fact]
    public void CancellationPreventsDirectoryCreation()
    {
        var directory = NewFixtureDirectory();
        try
        {
            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();
            var output = Path.Combine(directory, "nested", "planned.GLB");

            var failure = Assert.Throws<OperationCanceledException>(() => GltfExporter.SaveToPath(
                CreateDocument(), output, true, cancellation.Token));

            Assert.Equal(cancellation.Token, failure.CancellationToken);
            Assert.False(Directory.Exists(directory));
        }
        finally
        {
            RemoveOwnedFixture(directory);
        }
    }

    /// <summary>Cancellation cannot replace a completed file even when replacement was explicitly requested.</summary>
    [Fact]
    public void CancellationPreservesAnExistingDestination()
    {
        var directory = NewFixtureDirectory();
        Directory.CreateDirectory(directory);
        try
        {
            var output = Path.Combine(directory, "planned.GLB");
            byte[] original = [4, 3, 2, 1];
            File.WriteAllBytes(output, original);
            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();

            Assert.Throws<OperationCanceledException>(() => GltfExporter.SaveToPath(CreateDocument(), output,
                true, cancellation.Token));

            Assert.Equal(original, File.ReadAllBytes(output));
            Assert.Single(Directory.GetFiles(directory));
        }
        finally
        {
            RemoveOwnedFixture(directory);
        }
    }

    /// <summary>A relative path cannot be promoted to a planned output or create a directory under the current checkout.</summary>
    [Fact]
    public void RelativeDestinationIsRejectedBeforeDirectoryCreation()
    {
        var ownedRoot = Path.Combine(Environment.CurrentDirectory, "multitool-gltf-planned-tests");
        var relativeDirectory = Path.Combine("multitool-gltf-planned-tests", Guid.NewGuid().ToString("N"));
        var directory = Path.GetFullPath(relativeDirectory);
        try
        {
            var output = Path.Combine(relativeDirectory, "planned.glb");

            Assert.Throws<ArgumentException>(() => GltfExporter.SaveToPath(CreateDocument(), output,
                cancellationToken: TestContext.Current.CancellationToken));

            Assert.False(Directory.Exists(directory));
        }
        finally
        {
            RemoveOwnedFixture(directory, ownedRoot);
        }
    }

    /// <summary>Invalid extensions and nonportable stems are rejected without creating the proposed parent directory.</summary>
    /// <param name="filename">A filename that cannot be a portable planned GLB destination.</param>
    [Theory]
    [InlineData("model.gltf")]
    [InlineData("model")]
    [InlineData("model.GLB.bak")]
    [InlineData("model.glb ")]
    [InlineData(".glb")]
    [InlineData("..glb")]
    [InlineData("NUL.glb")]
    [InlineData("COM1.glb")]
    [InlineData("LPT9.data.glb")]
    [InlineData("trailing .glb")]
    [InlineData("trailing..glb")]
    [InlineData("bad:name.glb")]
    [InlineData("bad?name.glb")]
    [InlineData("bad\nname.glb")]
    [InlineData("bad\0name.glb")]
    public void InvalidFilenameCannotCreateOutputDirectory(string filename)
    {
        var directory = NewFixtureDirectory();
        try
        {
            var output = directory + Path.DirectorySeparatorChar + filename;

            Assert.ThrowsAny<ArgumentException>(() => GltfExporter.SaveToPath(CreateDocument(), output,
                cancellationToken: TestContext.Current.CancellationToken));

            Assert.False(Directory.Exists(directory));
        }
        finally
        {
            RemoveOwnedFixture(directory);
        }
    }

    /// <summary>Missing public arguments fail before a valid proposed output directory can be created.</summary>
    [Fact]
    public void NullGraphAndEmptyPathAreRejectedBeforePublication()
    {
        var directory = NewFixtureDirectory();
        try
        {
            var output = Path.Combine(directory, "planned.glb");
            Assert.Throws<ArgumentNullException>(() => GltfExporter.SaveToPath(null!, output,
                cancellationToken: TestContext.Current.CancellationToken));
            Assert.Throws<ArgumentNullException>(() => GltfExporter.SaveToPath(CreateDocument(), null!,
                cancellationToken: TestContext.Current.CancellationToken));
            Assert.Throws<ArgumentException>(() => GltfExporter.SaveToPath(CreateDocument(), " ",
                cancellationToken: TestContext.Current.CancellationToken));

            Assert.False(Directory.Exists(directory));
        }
        finally
        {
            RemoveOwnedFixture(directory);
        }
    }

    /// <summary>
    ///     A real missing-image encoding failure removes the newly owned stage without disturbing prior output or orphan
    ///     files.
    /// </summary>
    [Fact]
    public void EncodingFailurePreservesDestinationAndCleansOnlyItsOwnedStage()
    {
        var directory = NewFixtureDirectory();
        Directory.CreateDirectory(directory);
        try
        {
            var output = Path.Combine(directory, "planned.GLB");
            var orphan = Path.Combine(directory, ".planned.GLB.0123456789abcdef0123456789abcdef.tmp");
            byte[] original = [2, 4, 6, 8];
            byte[] orphanBytes = [1, 3, 5];
            File.WriteAllBytes(output, original);
            File.WriteAllBytes(orphan, orphanBytes);
            var document = CreateDocument();
            document.Model.CreateImage("missing-content");

            Assert.Throws<DataException>(() => GltfExporter.SaveToPath(document, output,
                true, TestContext.Current.CancellationToken));

            Assert.Equal(original, File.ReadAllBytes(output));
            Assert.Equal(orphanBytes, File.ReadAllBytes(orphan));
            Assert.Equal(2, Directory.GetFiles(directory).Length);
        }
        finally
        {
            RemoveOwnedFixture(directory);
        }
    }

    /// <summary>Builds one actual triangle with owned accessor bytes through the public glTF graph API.</summary>
    /// <returns>A complete stable graph suitable for both legacy and planned-path publication.</returns>
    private static GltfDocument CreateDocument()
    {
        var model = ModelRoot.CreateModel();
        var scene = model.UseScene("scene");
        var mesh = model.CreateMesh("triangle");
        var primitive = mesh.CreatePrimitive();
        primitive.DrawPrimitiveType = PrimitiveType.TRIANGLES;
        var positions = new byte[36];
        var positionArray = new Vector3Array(positions);
        positionArray[0] = Vector3.Zero;
        positionArray[1] = Vector3.UnitX;
        positionArray[2] = Vector3.UnitY;
        var accessor = model.CreateAccessor();
        accessor.SetVertexData(model.UseBufferView(positions, target: BufferMode.ARRAY_BUFFER), 0, 3,
            new AttributeFormat(DimensionType.VEC3, EncodingType.FLOAT, false));
        primitive.SetVertexAccessor("POSITION", accessor);
        scene.CreateNode("instance").Mesh = mesh;
        return new GltfDocument(model, "synthetic", "planned publication triangle", GltfExportIntent.Interchange);
    }

    /// <summary>Allocates a unique fixture path without creating the directory that admission tests observe.</summary>
    /// <returns>An absolute child of the test suite's owned temporary root.</returns>
    private static string NewFixtureDirectory()
    {
        return Path.GetFullPath(Path.Combine(Path.GetTempPath(),
            "multitool-gltf-planned-tests", Guid.NewGuid().ToString("N")));
    }

    /// <summary>Removes only an existing GUID-named fixture that is an immediate child of its verified owned test root.</summary>
    /// <param name="directory">The exact directory allocated by this test.</param>
    /// <param name="ownedRoot">
    ///     The explicit current-directory root for relative-path tests; null selects the normal temporary
    ///     root.
    /// </param>
    /// <exception cref="InvalidOperationException">The proposed deletion is outside the owned root or lacks a fixture GUID.</exception>
    private static void RemoveOwnedFixture(string directory, string? ownedRoot = null)
    {
        var root = Path.GetFullPath(ownedRoot ?? Path.Combine(Path.GetTempPath(), "multitool-gltf-planned-tests"));
        var full = Path.GetFullPath(directory);
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (!string.Equals(Path.GetDirectoryName(full), root, comparison) ||
            !Guid.TryParseExact(Path.GetFileName(full), "N", out _))
        {
            throw new InvalidOperationException("Fixture deletion escaped its owned temporary root.");
        }

        if (Directory.Exists(full))
        {
            Directory.Delete(full, true);
        }
    }
}
