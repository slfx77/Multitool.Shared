// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Processes;
using Xunit;
using static Slfx77.Multitool.Media.Blender.Tests.BlendTestDocuments;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks that pending Blender work keeps its generated package/stage and original exception until ordered retry.</summary>
public sealed class BlendWriterRetirementTests
{
    /// <summary>Retains pending inputs on ordinary failure and cancellation; failed retry leaves the same owners intact.</summary>
    /// <param name="canceled">Whether the primary failure preserves the original caller cancellation token.</param>
    /// <param name="stageDirectory">Whether the failed helper created a directory at its exact generated stage.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task PendingWriterRetainsPackageStageAndPriorOutputUntilRetry(bool canceled, bool stageDirectory)
    {
        using var tree = new BlendTestTree();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var probe = new BlendWriterRetirementProbe();
        Exception primary = canceled
            ? new OperationCanceledException(cancellation.Token)
            : new InvalidDataException("Source-backed writer failed.");
        primary.Data[StreamingMediaProcess.RetirementDataKey] = probe;
        var writer = new ModelBlendWriter(tree.Settings)
        {
            RunOverride = async (_, package, stage, _) =>
            {
                probe.PackagePath = package;
                probe.StagedPath = stage;
                if (stageDirectory)
                {
                    Directory.CreateDirectory(stage);
                }
                else
                {
                    await File.WriteAllBytesAsync(stage, "BLENDER-v500"u8.ToArray(),
                        TestContext.Current.CancellationToken);
                }

                if (canceled)
                {
                    await cancellation.CancelAsync();
                }

                throw primary;
            }
        };
        var executable = tree.CreateExecutable("helper");
        var plan = writer.Plan(Single(), LocatedEnvironment(executable), Options(overwrite: true),
            TestContext.Current.CancellationToken);
        var output = Path.Combine(tree.Root, "prior.blend");
        await File.WriteAllTextAsync(output, "prior", TestContext.Current.CancellationToken);
        try
        {
            var observed = await Record.ExceptionAsync(() =>
                writer.WriteAsync(new ModelWriteRequest(plan, output), cancellation.Token));
            Assert.Same(primary, observed);
            if (canceled)
            {
                Assert.Equal(cancellation.Token, Assert.IsType<OperationCanceledException>(observed).CancellationToken);
            }

            Assert.Equal("prior", await File.ReadAllTextAsync(output, TestContext.Current.CancellationToken));
            Assert.True(File.Exists(probe.PackagePath));
            Assert.True(File.Exists(probe.StagedPath) || Directory.Exists(probe.StagedPath));
            var owner = Assert.IsAssignableFrom<IAsyncDisposable>(
                primary.Data[StreamingMediaProcess.RetirementDataKey]);
            Assert.NotSame(probe, owner);
            var retryFailure = await Record.ExceptionAsync(async () => await owner.DisposeAsync());
            Assert.Same(probe.Failure, retryFailure);
            Assert.True(File.Exists(probe.PackagePath));
            Assert.True(File.Exists(probe.StagedPath) || Directory.Exists(probe.StagedPath));
            await owner.DisposeAsync();
            Assert.Equal(2, probe.Attempts);
            Assert.False(File.Exists(probe.PackagePath));
            Assert.False(File.Exists(probe.StagedPath) || Directory.Exists(probe.StagedPath));
            Assert.False(Directory.Exists(Path.GetDirectoryName(probe.PackagePath)));
            Assert.Equal("prior", await File.ReadAllTextAsync(output, TestContext.Current.CancellationToken));
            await owner.DisposeAsync();
            Assert.Equal(2, probe.Attempts);
        }
        finally
        {
            if (primary.Data[StreamingMediaProcess.RetirementDataKey] is IAsyncDisposable owner &&
                !ReferenceEquals(owner, probe))
            {
                try
                {
                    await owner.DisposeAsync();
                }
                catch (IOException failure) when (ReferenceEquals(failure, probe.Failure))
                {
                    await owner.DisposeAsync();
                }
            }
        }
    }
}
