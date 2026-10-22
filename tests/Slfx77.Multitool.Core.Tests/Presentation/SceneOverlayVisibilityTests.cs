// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Presentation;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Presentation;

/// <summary>Pins the overlay strips' initial state and the one-key toggle of both strips.</summary>
public sealed class SceneOverlayVisibilityTests
{
    /// <summary>Both strips start shown; <c>default</c> is the hidden state, not the initial one.</summary>
    [Fact]
    public void DefaultShowsBothStrips()
    {
        Assert.Equal(new SceneOverlayVisibility(true, true), SceneOverlayVisibility.Default);
        Assert.True(SceneOverlayVisibility.Default.ShowStatistics);
        Assert.True(SceneOverlayVisibility.Default.ShowControlsHelp);
        Assert.Equal(new SceneOverlayVisibility(false, false), default(SceneOverlayVisibility));
        Assert.NotEqual(SceneOverlayVisibility.Default, default(SceneOverlayVisibility));
    }

    /// <summary>Both shown hide together; any other state shows both, so one press always brings everything back.</summary>
    /// <param name="statistics">The statistics strip before the toggle.</param>
    /// <param name="controlsHelp">The controls help strip before the toggle.</param>
    /// <param name="expectedStatistics">The statistics strip after the toggle.</param>
    /// <param name="expectedControlsHelp">The controls help strip after the toggle.</param>
    /// <remarks>
    ///     Control: a per-strip negation maps (true, false) to (false, true) and (false, true) to (true, false); both rows
    ///     below expect (true, true).
    /// </remarks>
    [Theory]
    [InlineData(true, true, false, false)]
    [InlineData(false, false, true, true)]
    [InlineData(true, false, true, true)]
    [InlineData(false, true, true, true)]
    public void ToggleHidesBothOnlyWhenBothAreShown(bool statistics, bool controlsHelp, bool expectedStatistics,
        bool expectedControlsHelp)
    {
        var toggled = new SceneOverlayVisibility(statistics, controlsHelp).Toggled();
        Assert.Equal(expectedStatistics, toggled.ShowStatistics);
        Assert.Equal(expectedControlsHelp, toggled.ShowControlsHelp);
    }

    /// <summary>Two toggles from the initial state return to it, through the hidden state.</summary>
    [Fact]
    public void TwoTogglesReturnToTheInitialState()
    {
        var hidden = SceneOverlayVisibility.Default.Toggled();
        Assert.Equal(new SceneOverlayVisibility(false, false), hidden);
        Assert.Equal(SceneOverlayVisibility.Default, hidden.Toggled());
    }
}
