// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Dialogue;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Dialogue;

/// <summary>Checks the identity contract shared by every conversation entity.</summary>
public sealed class ConversationKeyTests
{
    /// <summary>Only nonblank text names a key.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void KeyRejectsBlank(string? value)
    {
        Assert.ThrowsAny<ArgumentException>(() => new ConversationKey(value!));
    }

    /// <summary>Equality and hashing use the exact stored value.</summary>
    [Fact]
    public void KeysCompareOrdinal()
    {
        var key = new ConversationKey("a");
        var same = new ConversationKey("a");
        Assert.Equal(key, same);
        Assert.Equal(key.GetHashCode(), same.GetHashCode());
        Assert.NotEqual(key, new ConversationKey("A"));
    }
}
