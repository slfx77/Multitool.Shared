// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Direct bone rests may be measured by any Blender at or above 5.0; the former 5.1.1 pin is gone.</summary>
public sealed class BlendDirectRigRestRuntimeTests
{
    private const string Hash = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";
    private const string Identity = "[1,0,0,0,0,1,0,0,0,0,1,0,0,0,0,1]";

    /// <summary>A rest receipt from 5.0, the measured 5.1.1, 5.3 or a later Blender is read.</summary>
    /// <param name="version">The measuring Blender's reported version parts.</param>
    [Theory]
    [InlineData("[5,0,0]")]
    [InlineData("[5,1,1]")]
    [InlineData("[5,3,0]")]
    [InlineData("[6,0,0]")]
    public void RestsFromAnySupportedBlenderAreRead(string version)
    {
        var source = BlendDirectRigDestinationFixture.Source(new Vector3(0, 2, 0));
        var rests = BlendDirectRigRest.Read(source, Hash, Receipt(version), TestContext.Current.CancellationToken);
        var rest = Assert.Single(rests);
        Assert.Equal(new int?[] { 1, null }, rest.Parents);
        Assert.Equal(new[] { 1f, 1f }, rest.Lengths);
        Assert.Equal(Matrix4x4.Identity, rest.EvaluatedRoot);
        Assert.Null(rest.NativeParenting);
    }

    /// <summary>A Blender below 5.0 or a version of another shape is not a measured rest.</summary>
    /// <param name="version">The reported version value.</param>
    [Theory]
    [InlineData("[4,5,0]")]
    [InlineData("[5,1]")]
    [InlineData("[5,1,1,0]")]
    [InlineData("[5,-1,1]")]
    [InlineData("\"5.3.0\"")]
    public void RestsFromAnUnsupportedOrMalformedVersionAreRefused(string version)
    {
        var source = BlendDirectRigDestinationFixture.Source(new Vector3(0, 2, 0));
        var error = Assert.Throws<InvalidDataException>(() =>
            BlendDirectRigRest.Read(source, Hash, Receipt(version), TestContext.Current.CancellationToken));
        Assert.Equal("The direct bone rests belong to a different request or Blender runtime.", error.Message);
    }

    /// <summary>One version-three direct rest receipt for the fixture's two-joint palette, child before parent.</summary>
    private static byte[] Receipt(string version)
    {
        return Encoding.UTF8.GetBytes(
            "{\"version\":3,\"requestHash\":\"" + Hash + "\",\"blenderVersion\":" + version + ",\"skins\":[{" +
            "\"skinIndex\":0,\"joints\":[0,1],\"parents\":[1,null],\"lengths\":[1,1]," +
            "\"requested\":[" + Identity + "," + Identity + "],\"stored\":[" + Identity + "," + Identity + "]," +
            "\"evaluatedRoot\":" + Identity + "}]}");
    }
}
