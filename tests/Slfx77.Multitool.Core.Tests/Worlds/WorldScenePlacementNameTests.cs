// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Worlds;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Worlds;

/// <summary>The placement root name is exactly "{InstanceId:X16}#{Ordinal}" and parses back to both parts.</summary>
public sealed class WorldScenePlacementNameTests
{
    /// <summary>
    ///     Format gives the literal names the composer wrote before the contract existed (sixteen uppercase hex digits,
    ///     '#', the invariant decimal ordinal), and TryParse round trips them, including the largest id and ordinal.
    /// </summary>
    /// <param name="id">The instance id.</param>
    /// <param name="ordinal">The ordinal.</param>
    /// <param name="expected">The literal name.</param>
    [Theory]
    [InlineData(0UL, 0, "0000000000000000#0")]
    [InlineData(0x00000000DEADBEEFUL, 7, "00000000DEADBEEF#7")]
    [InlineData(0x0123456789ABCDEFUL, 1234, "0123456789ABCDEF#1234")]
    [InlineData(ulong.MaxValue, int.MaxValue, "FFFFFFFFFFFFFFFF#2147483647")]
    public void RoundTrips(ulong id, int ordinal, string expected)
    {
        var name = WorldScenePlacementName.Format(id, ordinal);
        Assert.Equal(expected, name);
        Assert.True(WorldScenePlacementName.TryParse(name, out var parsedId, out var parsedOrdinal));
        Assert.Equal(id, parsedId);
        Assert.Equal(ordinal, parsedOrdinal);
    }

    /// <summary>
    ///     Near misses do not parse: no ordinal, lowercase hex, a leading zero, a sign, a short id, an eleven-digit
    ///     ordinal (the length check) and a ten-digit ordinal one past int.MaxValue (the overflow check).
    /// </summary>
    /// <param name="name">The candidate.</param>
    [Theory]
    [InlineData("00000000DEADBEEF")]
    [InlineData("00000000DEADBEEF#")]
    [InlineData("00000000deadbeef#1")]
    [InlineData("00000000DEADBEEF#01")]
    [InlineData("00000000DEADBEEF#-1")]
    [InlineData("DEADBEEF#1")]
    [InlineData("00000000DEADBEEF#99999999999")]
    [InlineData("00000000DEADBEEF#2147483648")]
    public void NearMissesDoNotParse(string name)
    {
        Assert.False(WorldScenePlacementName.TryParse(name, out _, out _));
    }
}
