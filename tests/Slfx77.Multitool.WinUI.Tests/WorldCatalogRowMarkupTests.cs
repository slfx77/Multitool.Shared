// SPDX-License-Identifier: 0BSD

using System.Xml.Linq;
using Slfx77.Multitool.WinUI.Worlds;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>
///     Pins the world catalog's row template, which the pane hands to <c>XamlReader.Load</c> when it is built: the
///     markup is well-formed XAML of the presentation namespace, one TextBlock bound to the node's label, on one line,
///     trimmed with an ellipsis, with the whole label as its tooltip.
/// </summary>
/// <remarks>
///     BMT's look of November 24 showed Arena rows such as "Vulnim Gate wilderness (31," and "Random dungeon 1 of 14, 2
///     level" cut at the pane's edge. Near misses: a wrapping row (two lines for one entry), a trimmed row without the
///     tooltip (the whole label out of reach), a binding to the node itself (its type name shown).
/// </remarks>
public sealed class WorldCatalogRowMarkupTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    /// <summary>The row is one trimmed line of the node's label, and its tooltip is the whole label.</summary>
    [Fact]
    public void TheRowIsOneTrimmedLineWithTheWholeLabelAsItsTooltip()
    {
        var template = XElement.Parse(WorldCatalogRowMarkup.Text);

        Assert.Equal(Presentation + "DataTemplate", template.Name);
        var text = Assert.Single(template.Elements());
        Assert.Equal(Presentation + "TextBlock", text.Name);
        Assert.Equal("{Binding Content}", (string?)text.Attribute("Text"));
        Assert.Equal("NoWrap", (string?)text.Attribute("TextWrapping"));
        Assert.Equal("CharacterEllipsis", (string?)text.Attribute("TextTrimming"));
        Assert.Equal("{Binding Content}", (string?)text.Attribute("ToolTipService.ToolTip"));
    }
}
