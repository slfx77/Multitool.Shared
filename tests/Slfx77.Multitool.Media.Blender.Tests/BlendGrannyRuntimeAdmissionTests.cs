// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Processing.Tools;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks the minimum-version guard before staging; the importer checks the running version and API.</summary>
public sealed class BlendGrannyRuntimeAdmissionTests
{
    /// <summary>Any metadata candidate at or above 5.0 is accepted; no patch or build is pinned.</summary>
    /// <param name="version">A metadata observation at or above the declared minimum.</param>
    [Theory]
    [InlineData("5.1")]
    [InlineData("5.1.0.0")]
    [InlineData("5.1.1")]
    [InlineData("5.0")]
    [InlineData("5.2.0")]
    [InlineData("5.3.0.0")]
    [InlineData("6.0")]
    public void MetadataAtOrAboveTheMinimumIsAccepted(string version)
    {
        Assert.Null(Record.Exception(() => BlendGrannyRuntimeAdmission.RequireCandidate(
            Document(), Version.Parse(version), TestContext.Current.CancellationToken)));
    }

    /// <summary>A candidate below 5.0 cannot start a typed export or create its output directory.</summary>
    [Fact]
    public async Task IncompatibleCandidateRefusesBeforeStagingOrProcess()
    {
        using var tree = new BlendTestTree();
        var invoked = false;
        var writer = new ModelBlendWriter(tree.Settings)
        {
            RunOverride = (_, _, _, _) =>
            {
                invoked = true;
                throw new InvalidOperationException("An incompatible candidate must not reach the runner.");
            }
        };
        var environment = new BlendWriterEnvironment(BlendWriterOptions.Parse(new Dictionary<string, string>()),
            new ExternalToolLocation(tree.CreateExecutable("other-version"), ExternalToolSource.Explicit,
                new ExternalToolVersionResult(new Version(4, 5, 0), ExternalToolVersionEvidence.FileVersionResource,
                    "fixture")));
        var plan = writer.Plan(Document(), environment, BlendTestWriter.Options(),
            TestContext.Current.CancellationToken);
        var directory = Path.Combine(tree.Root, "not-created");
        var error = await Assert.ThrowsAsync<NotSupportedException>(() => writer.WriteAsync(
            new ModelWriteRequest(plan, Path.Combine(directory, "actor.blend")),
            TestContext.Current.CancellationToken));
        Assert.Contains("requires Blender 5.0 or newer", error.Message, StringComparison.Ordinal);
        Assert.Contains("candidate metadata is 4.5.0", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("5.1.1", error.Message, StringComparison.Ordinal);
        Assert.False(invoked);
        Assert.False(Directory.Exists(directory));
    }

    /// <summary>The minimum applies to native and typed SRT sources; ordinary documents keep their unchecked policy.</summary>
    [Fact]
    public void OrdinaryDocumentKeepsExistingVersionPolicy()
    {
        var ordinary = new ModelDocument("fixture", "ordinary", [new SceneDefinition("scene", [0])],
            [new SceneNode("root", Matrix4x4.Identity)], []);
        var token = TestContext.Current.CancellationToken;
        BlendGrannyRuntimeAdmission.RequireCandidate(ordinary, new Version(5, 2), token);
        BlendGrannyRuntimeAdmission.RequireCandidate(ordinary, null, token);
        Assert.Throws<NotSupportedException>(() =>
            BlendGrannyRuntimeAdmission.RequireCandidate(Document(), null, token));
        Assert.Throws<NotSupportedException>(() =>
            BlendGrannyRuntimeAdmission.RequireCandidate(Document(), new Version(4, 5), token));
        // The former exact-5.1.1 guard refused this 5.3 candidate ("candidate metadata is 5.3.0.0").
        BlendGrannyRuntimeAdmission.RequireCandidate(Document(), new Version(5, 3, 0, 0), token);
        BlendGrannyRuntimeAdmission.RequireCandidate(Document(), new Version(5, 1, 2), token);
    }

    /// <summary>Creates one qualified root-local channel without unrelated world-composition or geometry requirements.</summary>
    private static ModelDocument Document()
    {
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(0, 3, [0], [0, 0, 0]), null, cancellationToken: TestContext.Current.CancellationToken);
        return new ModelDocument("granny1", "runtime admission", [new SceneDefinition("scene", [0])],
            [new SceneNode("root", Matrix4x4.Identity)], [],
            animations:
            [
                new SceneAnimation("idle", [], matrixTracks: [new SceneMatrixTrack(0, source)], durationSeconds: 1)
            ]);
    }
}
