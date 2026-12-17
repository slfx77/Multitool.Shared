// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks portable source identity without opening inputs or deriving hashes from labels.</summary>
public sealed class SceneSourceProvenanceTests
{
    /// <summary>The document keeps an explicit original digest independently of its opaque asset identity.</summary>
    [Fact]
    public void OriginalPathAndDigestAreIndependentOfDisplayIdentity()
    {
        var provenance = new SceneSourceProvenance("meshes\\actors\\face.nif", new string('A', 64));
        var document = new ModelDocument("fixture", "display name", [new SceneDefinition("scene", [0])],
                [new SceneNode("root", Matrix4x4.Identity)], [], sourceIdentity: "occurrence:unrelated")
            { SourceProvenance = provenance };
        Assert.Equal("meshes/actors/face.nif", provenance.RelativePath);
        Assert.Equal(new string('a', 64), provenance.Sha256);
        Assert.Same(provenance, document.SourceProvenance);
        Assert.Equal("occurrence:unrelated", document.SourceIdentity);
    }

    /// <summary>Rooted, traversal and ambiguous paths cannot be mistaken for source-relative provenance.</summary>
    /// <param name="path">The invalid declaration.</param>
    [Theory]
    [InlineData("/absolute/file.nif")]
    [InlineData("C:\\absolute\\file.nif")]
    [InlineData("C:relative.nif")]
    [InlineData("../file.nif")]
    [InlineData("meshes/./file.nif")]
    [InlineData("meshes//file.nif")]
    [InlineData("meshes/file\n.nif")]
    public void InvalidPathsAreRejected(string path)
    {
        Assert.Throws<ArgumentException>(() => new SceneSourceProvenance(path, new string('0', 64)));
    }

    /// <summary>The digest must describe one full SHA-256, without prefixes, shortened hashes or invented padding.</summary>
    [Fact]
    public void DigestRequiresExactlySixtyFourHexDigits()
    {
        Assert.Throws<ArgumentException>(() => new SceneSourceProvenance("file.nif", new string('0', 63)));
        Assert.Throws<ArgumentException>(() => new SceneSourceProvenance("file.nif", new string('0', 65)));
        Assert.Throws<ArgumentException>(() => new SceneSourceProvenance("file.nif", new string('z', 64)));
        Assert.Throws<ArgumentException>(() => new SceneSourceProvenance(new string('x', 16385), new string('0', 64)));
    }
}
