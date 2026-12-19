// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Localization;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Records;

/// <summary>Checks the accessible name of a folding row that states how many items it holds.</summary>
public sealed class RecordCountNameTests
{
    /// <summary>The count is grouped in the display language, and one item is said in the singular.</summary>
    [Fact]
    public void TheCountIsSaidWithItsTitle()
    {
        var english = SharedStrings.Create(CultureInfo.GetCultureInfo("en-US"), false);
        Assert.Equal("Placements, 1,234 items", english.Format("Records.CountName", "Placements", 1234));
        Assert.Equal("Placements, 1 item", english.Format("Records.CountNameOne", "Placements"));
        var german = SharedStrings.Create(CultureInfo.GetCultureInfo("de-DE"), false);
        Assert.Equal("Placements, 1.234 items", german.Format("Records.CountName", "Placements", 1234));
    }
}
