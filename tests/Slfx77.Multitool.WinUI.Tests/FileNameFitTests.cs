// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.WinUI.Browsing;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

public sealed class FileNameFitTests
{
    [Theory]
    [InlineData(7)]
    [InlineData(12)]
    [InlineData(16)]
    [InlineData(20)]
    public void MercenaryPackModelsKeepTheirDistinctEndings(int room)
    {
        var first = FileNameFit.Fit("preordltmetalarmor.nif", Fits);
        var second = FileNameFit.Fit("preordltmetalarmorf.nif", Fits);
        Assert.EndsWith("r.nif", first);
        Assert.EndsWith("f.nif", second);
        Assert.True(Fits(first) && Fits(second));
        bool Fits(string text) => text.Length <= room;
    }

    [Fact]
    public void CompactNamePreservesWholeGraphemes()
    {
        var text = FileNameFit.Fit("🌲oak-tree-e\u0301.dds",
            candidate => StringInfo.ParseCombiningCharacters(candidate).Length <= 7);
        Assert.Equal("🌲…e\u0301.dds", text);
    }

    [Theory]
    [InlineData("textures", 4)]
    [InlineData("Level 3. A winter trail", 7)]
    [InlineData("walk.001.nif", 20)]
    [InlineData("armor_f.nif", 3)]
    [InlineData(".gitignore", 6)]
    public void FullNamesAndNativeTrimmingFallbacksStayIntact(string name, int room) =>
        Assert.Equal(name, FileNameFit.Fit(name, candidate => candidate.Length <= room));
}
