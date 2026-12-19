// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.WinUI.Records;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>Checks which sections open, and that the reader's choice carries to the next record by title.</summary>
public sealed class RecordSectionFoldTests
{
    private static (string Title, bool FoldedByDefault) Open(string title) => (title, false);

    private static (string Title, bool FoldedByDefault) Folded(string title) => (title, true);

    private static bool IsOpen(HashSet<string> kept, (string Title, bool FoldedByDefault) section) =>
        RecordSectionFold.IsOpen(kept, section.Title, section.FoldedByDefault);

    private static void Set(HashSet<string> kept, (string Title, bool FoldedByDefault) section, bool open) =>
        RecordSectionFold.Set(kept, section.Title, section.FoldedByDefault, open);

    /// <summary>A section opens unless it is folded by default; nothing kept yet.</summary>
    [Fact]
    public void SectionsStartAsTheyAreMade()
    {
        var kept = new HashSet<string>(StringComparer.Ordinal);
        Assert.True(IsOpen(kept, Open("Stats")));
        Assert.False(IsOpen(kept, Folded("Placements")));
    }

    /// <summary>Folding an open section and opening a folded one both carry to the next record's same titles.</summary>
    [Fact]
    public void TheReadersChoiceCarriesByTitle()
    {
        var kept = new HashSet<string>(StringComparer.Ordinal);
        Set(kept, Open("Stats"), false);
        Set(kept, Folded("Placements"), true);
        Assert.False(IsOpen(kept, Open("Stats")));
        Assert.True(IsOpen(kept, Folded("Placements")));
        Assert.True(IsOpen(kept, Open("Placements")));
        Assert.False(IsOpen(kept, Folded("Stats")));
        Set(kept, Open("Stats"), true);
        Set(kept, Folded("Placements"), false);
        Assert.Empty(kept);
    }

    /// <summary>The two kinds of title are kept apart: folding an open "Placements" leaves a folded one closed.</summary>
    [Fact]
    public void TheTwoKindsNeverMeet()
    {
        var kept = new HashSet<string>(StringComparer.Ordinal);
        Set(kept, Open("Placements"), false);
        Assert.False(IsOpen(kept, Folded("Placements")));
        Assert.Single(kept);
    }
}
