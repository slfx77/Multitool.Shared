// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks package cancellation and observer failure before and after the ZIP directory is finalized.</summary>
public sealed class BlendPackageLifetimeTests
{
    /// <summary>Every failure after creating a package removes it and preserves the original exception or token.</summary>
    /// <param name="unit">The progress boundary that triggers failure.</param>
    /// <param name="cancel">Whether the observer cancels instead of throwing.</param>
    [Theory]
    [InlineData("primitives", false)]
    [InlineData("bytes", false)]
    [InlineData("primitives", true)]
    [InlineData("bytes", true)]
    public async Task FailedPackageRetiresItsFile(string unit, bool cancel)
    {
        using var tree = new BlendTestTree();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var plan = await BlendTestWriter.PlanAsync(tree, BlendTestScenes.Minimal());
        var request = BlenderPackageRequest.FromPlan(plan, []);
        var path = Path.Combine(tree.OutputDirectory, "failed.zip");
        var failure = new InvalidOperationException("Observer failure.");
        var observed = false;
        var progress = new BlendTestProgress(update =>
        {
            if (update.Unit != unit)
            {
                return;
            }

            observed = true;
            if (cancel)
            {
                cancellation.Cancel();
            }
            else
            {
                throw failure;
            }
        });

        if (cancel)
        {
            var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                BlenderPackageWriter.WriteAsync(request, path, progress, cancellation.Token));
            Assert.Equal(cancellation.Token, error.CancellationToken);
        }
        else
        {
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                BlenderPackageWriter.WriteAsync(request, path, progress, cancellation.Token));
            Assert.Same(failure, error);
        }

        Assert.True(observed);
        Assert.False(File.Exists(path));
        // Opening the same name exclusively also proves the package stream was retired.
        using var replacement = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
    }
}
