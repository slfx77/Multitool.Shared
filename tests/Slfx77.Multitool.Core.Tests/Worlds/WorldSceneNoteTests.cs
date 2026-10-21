// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Worlds;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Worlds;

/// <summary>
///     Pins the world scene notes the shared presenter publishes: each key's en-US text with its arguments, the kind
///     that decides whether a host shows it, the copied arguments and the refusals.
/// </summary>
/// <remarks>The expected strings are written out from the shared en-US catalog, never produced by formatting twice.</remarks>
public sealed class WorldSceneNoteTests
{
    private static readonly IStringCatalog English = SharedStrings.Create(CultureInfo.GetCultureInfo("en-US"));

    /// <summary>The missing-models warning renders its counts with group separators.</summary>
    [Fact]
    public void MissingModelsRenderTheirCounts()
    {
        Assert.Equal("1 of 10 placed models could not be loaded.",
            WorldSceneNote.Create("WorldScene.MissingModels", [1, 10]).Render(English));
        Assert.Equal("1,234 of 5,678 placed models could not be loaded.",
            WorldSceneNote.Create("WorldScene.MissingModels", [1234, 5678]).Render(English));
    }

    /// <summary>Every other key the presenter publishes renders its en-US text with its arguments.</summary>
    [Fact]
    public void PresenterNotesRenderTheirText()
    {
        Assert.Equal(
            "4 source layer sets were lowered for the world view: 3 drawn in full, 1 non-default alternatives hidden, " +
            "0 turned off under Layers.",
            WorldSceneNote.Create("WorldScene.LayersLowered", [4, 3, 1, 0]).Render(English));
        Assert.Equal(
            "Source forms were lowered to what is drawn: 1 primitives (source topology and attribute declarations " +
            "dropped, 4 vertex normals rescaled to unit length), 1 images (drawn from the PNG each model carries) and " +
            "1 samplers (merged into an earlier sampler of equal value).",
            WorldSceneNote.Create("WorldScene.SourcesLowered", [1, 4, 1, 1]).Render(English));
        Assert.Equal("Billboards, lights, water and streamed cells are not drawn by the default 3D view yet.",
            WorldSceneNote.Create("WorldScene.Skipped", []).Render(English));
        Assert.Equal("Some objects share an identity; only the first of each can be selected.",
            WorldSceneNote.Create("WorldScene.Duplicates", []).Render(English));
        Assert.Equal("The 3D scene could not be shown: Inspection is busy.",
            WorldSceneNote.Create("WorldScene.Failed", ["Inspection is busy."]).Render(English));
    }

    /// <summary>A note renders with the catalog it is given: the pseudo-localized catalog gives other text.</summary>
    [Fact]
    public void RenderUsesTheGivenCatalog()
    {
        var note = WorldSceneNote.Create("WorldScene.MissingModels", [1, 10]);
        var pseudo = SharedStrings.Create(CultureInfo.GetCultureInfo("en-US"), pseudoLocalize: true);
        Assert.NotEqual(note.Render(English), note.Render(pseudo));
    }

    /// <summary>
    ///     The notes on how the scene was prepared are information; the presenter's other notes and any key added later
    ///     are warnings.
    /// </summary>
    /// <param name="key">The note key.</param>
    /// <param name="expected">Its kind.</param>
    /// <remarks>
    ///     Controls: classifying everything as information would hide a failed click and missing models; classifying
    ///     everything as a warning would put the lowering notes back in front of the viewer, the owner's complaint.
    /// </remarks>
    [Theory]
    [InlineData("WorldScene.LayersLowered", WorldSceneNoteKind.Information)]
    [InlineData("WorldScene.SourcesLowered", WorldSceneNoteKind.Information)]
    [InlineData("WorldScene.Skipped", WorldSceneNoteKind.Information)]
    [InlineData("WorldScene.MissingModels", WorldSceneNoteKind.Warning)]
    [InlineData("WorldScene.Duplicates", WorldSceneNoteKind.Warning)]
    [InlineData("WorldScene.Failed", WorldSceneNoteKind.Warning)]
    [InlineData("WorldScene.SomethingNew", WorldSceneNoteKind.Warning)]
    public void KindsFollowTheKey(string key, WorldSceneNoteKind expected)
    {
        Assert.Equal(expected, WorldSceneNote.KindOf(key));
        Assert.Equal(expected, WorldSceneNote.Create(key, []).Kind);
    }

    /// <summary>The note keeps its own copy of the arguments: changing the caller's array changes nothing.</summary>
    [Fact]
    public void ArgumentsAreCopied()
    {
        object?[] arguments = [1, 10];
        var note = new WorldSceneNote("WorldScene.MissingModels", arguments, WorldSceneNoteKind.Warning);
        arguments[0] = 7;
        Assert.Equal(1, note.Arguments[0]);
        Assert.Equal(10, note.Arguments[1]);
        Assert.Equal("1 of 10 placed models could not be loaded.", note.Render(English));
    }

    /// <summary>A blank key, null arguments, an undefined kind and a null catalog are refused.</summary>
    [Fact]
    public void InvalidNotesAreRefused()
    {
        Assert.Throws<ArgumentNullException>(() => new WorldSceneNote(null!, [], WorldSceneNoteKind.Warning));
        Assert.Throws<ArgumentException>(() => new WorldSceneNote(" ", [], WorldSceneNoteKind.Warning));
        Assert.Throws<ArgumentNullException>(() =>
            new WorldSceneNote("WorldScene.Failed", null!, WorldSceneNoteKind.Warning));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new WorldSceneNote("WorldScene.Failed", [], (WorldSceneNoteKind)2));
        Assert.Throws<ArgumentNullException>(() => WorldSceneNote.KindOf(null!));
        var note = WorldSceneNote.Create("WorldScene.Skipped", []);
        Assert.Throws<ArgumentNullException>(() => note.Render(null!));
    }
}
