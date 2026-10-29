// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks staged-file acceptance and the commit's skip, overwrite and cleanup rules.</summary>
public sealed class BlendOutputCommitTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("multitool-blend-commit-").FullName;
    private readonly ModelFidelityReport _report = new([]);

    /// <summary>Gets the final model path inside the isolated test directory.</summary>
    private string Output => Path.Combine(_directory, "model.blend");

    /// <summary>Recursively removes the isolated output directory and any retained staged files.</summary>
    public void Dispose()
    {
        Directory.Delete(_directory, true);
    }

    /// <summary>Writes supplied bytes to a newly selected staging path beside the final output and returns that path.</summary>
    /// <param name="content">Bytes written into the staged file.</param>
    private string Stage(byte[] content)
    {
        var staged = BlendOutputCommit.CreateStagedPath(Output);
        File.WriteAllBytes(staged, content);
        return staged;
    }

    /// <summary>The staged name is hidden, keeps the destination name, and is unique per call.</summary>
    [Fact]
    public void StagedPathIsBesideTheDestination()
    {
        var first = BlendOutputCommit.CreateStagedPath(Output);
        var second = BlendOutputCommit.CreateStagedPath(Output);
        Assert.Equal(_directory, Path.GetDirectoryName(first));
        Assert.StartsWith(".model.blend.", Path.GetFileName(first), StringComparison.Ordinal);
        Assert.EndsWith(".tmp", first, StringComparison.Ordinal);
        Assert.NotEqual(first, second);
        Assert.Throws<ArgumentException>(() => BlendOutputCommit.CreateStagedPath("relative.blend"));
    }

    /// <summary>Only the BLENDER header and the zstd frame magic are accepted.</summary>
    [Fact]
    public void SignatureAcceptsBlenderAndZstdOnly()
    {
        Assert.True(BlendOutputCommit.HasBlendSignature("BLENDER-v500"u8));
        Assert.True(BlendOutputCommit.HasBlendSignature([0x28, 0xB5, 0x2F, 0xFD, 0, 0]));
        Assert.False(BlendOutputCommit.HasBlendSignature("BLENDE"u8));
        Assert.False(BlendOutputCommit.HasBlendSignature([0x28, 0xB5, 0x2F]));
        Assert.False(BlendOutputCommit.HasBlendSignature("PK\u0003\u0004"u8));
    }

    /// <summary>A good staged file becomes the destination with its byte count.</summary>
    [Fact]
    public void CommitMovesAValidStagedFile()
    {
        var staged = Stage("BLENDER-v500 body"u8.ToArray());
        var result = BlendOutputCommit.Commit(staged, Output, false, _report, "",
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        Assert.Equal(17, result.BytesWritten);
        Assert.True(File.Exists(Output));
        Assert.False(File.Exists(staged));
    }

    /// <summary>Empty or wrong-magic staged files are rejected with the diagnostics and deleted.</summary>
    /// <param name="content">The staged bytes.</param>
    [Theory]
    [InlineData(new byte[0])]
    [InlineData(new byte[] { 0x50, 0x4B, 0x03, 0x04, 1, 2, 3, 4 })]
    public void RejectedStagedFilesAreDeleted(byte[] content)
    {
        var staged = Stage(content);
        var error = Assert.Throws<InvalidDataException>(() => BlendOutputCommit.Commit(staged, Output, false, _report,
            "stderr tail", cancellationToken: TestContext.Current.CancellationToken));
        Assert.Contains("stderr tail", error.Message, StringComparison.Ordinal);
        Assert.False(File.Exists(staged));
        Assert.False(File.Exists(Output));
    }

    /// <summary>A destination that appeared during the run becomes a skip, and both files are handled correctly.</summary>
    [Fact]
    public void CollisionWithoutOverwriteIsSkipped()
    {
        File.WriteAllText(Output, "existing");
        var staged = Stage("BLENDER-v500"u8.ToArray());
        var result = BlendOutputCommit.Commit(staged, Output, false, _report, "",
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(ModelItemOutcome.Skipped, result.Outcome);
        Assert.Equal(BlendOutputCommit.AppearedDuringRun, result.Reason);
        Assert.Equal(0, result.BytesWritten);
        Assert.Equal("existing", File.ReadAllText(Output));
        Assert.False(File.Exists(staged));
    }

    /// <summary>With overwrite the destination is replaced.</summary>
    [Fact]
    public void OverwriteReplacesTheDestination()
    {
        File.WriteAllText(Output, "existing");
        var staged = Stage("BLENDER-v500"u8.ToArray());
        var result = BlendOutputCommit.Commit(staged, Output, true, _report, "",
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        Assert.Equal("BLENDER-v500", File.ReadAllText(Output));
    }

    /// <summary>A canceled commit preserves the prior destination and removes the owned stage.</summary>
    [Fact]
    public void CanceledCommitPreservesExistingOutput()
    {
        File.WriteAllText(Output, "prior");
        var staged = Stage("BLENDER-v500"u8.ToArray());
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        var error = Assert.Throws<OperationCanceledException>(() =>
            BlendOutputCommit.Commit(staged, Output, true, _report, "", cancellationToken: cancellation.Token));

        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.Equal("prior", File.ReadAllText(Output));
        Assert.False(File.Exists(staged));
    }

    /// <summary>Invalid success evidence is rejected before replacing a destination.</summary>
    [Fact]
    public void PendingFidelityCannotPublish()
    {
        File.WriteAllText(Output, "prior");
        var staged = Stage("BLENDER-v500"u8.ToArray());
        var pending = new ModelFidelityReport([
            new ModelFidelityRow(new SceneElementRef(SceneElementKind.Document), "pending", null,
                "test.pending", "The required evidence is not available.")
        ]);

        Assert.Throws<ArgumentException>(() => BlendOutputCommit.Commit(staged, Output, true, pending, "",
            cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal("prior", File.ReadAllText(Output));
        Assert.False(File.Exists(staged));
    }

    /// <summary>A missing staged file is an explicit rejection, never a silent success.</summary>
    [Fact]
    public void MissingStagedFileIsRejected()
    {
        Assert.Throws<InvalidDataException>(() =>
            BlendOutputCommit.Commit(BlendOutputCommit.CreateStagedPath(Output), Output, false, _report, "",
                cancellationToken: TestContext.Current.CancellationToken));
    }
}
