// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Worlds;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Worlds;

public sealed class WorldSceneCoverModeTests
{
    [Fact]
    public void RegistrationRequiresItsCaptionAndOffer()
    {
        Assert.Throws<ArgumentNullException>("caption",
            () => new WorldSceneCoverMode(null!, static _ => true, true));
        Assert.Throws<ArgumentNullException>("isOfferedFor",
            () => new WorldSceneCoverMode(static () => "Walk", null!, true));
    }

    [Fact]
    public void RegistrationKeepsALiveCaptionAndSeparateOptionalVeto()
    {
        var caption = "Original art";
        Func<WorldEntry, bool> offer = static entry => entry.HasScene3D;
        Func<WorldEntry, bool> veto = static _ => false;
        var mode = new WorldSceneCoverMode(() => caption, offer, true, veto);
        Assert.Equal(caption, mode.Caption());
        caption = "Originalgrafik";
        Assert.Equal(caption, mode.Caption());
        Assert.Same(offer, mode.IsOfferedFor);
        Assert.Same(veto, mode.CanChoose);
        Assert.True(mode.OffersSplit);
        Assert.Null(new WorldSceneCoverMode(() => caption, offer, false).CanChoose);
    }
}
