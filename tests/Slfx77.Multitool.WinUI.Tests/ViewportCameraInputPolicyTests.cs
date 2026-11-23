// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.WinUI.Rendering;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>
///     Pins the viewport camera input rules against Bethesda Multitool's World tab (donor snapshot 521559b8) and the
///     native scene input they must not change.
/// </summary>
/// <remarks>
///     Key codes are written as literal Win32 virtual-key values, independently of the policy's private constants:
///     W 0x57, A 0x41, S 0x53, D 0x44, Q 0x51, E 0x45, F 0x46, R 0x52, P 0x50, Shift 0x10, Ctrl 0x11, Space 0x20,
///     Escape 0x1B, Page Up 0x21, Page Down 0x22, Home 0x24, Enter 0x0D, digits 0x30 to 0x39. The World tab values
///     come from <c>WorldView3DControl.Input.cs</c> (OnRenderPanelKeyDown), <c>WorldView3DControl.xaml.cs</c>
///     (ClickMoveThresholdPixels 4) and <c>FlythroughCameraController.cs</c> (MouseSensitivity 0.003, scroll
///     normalization 120). Each rule that a plausible alternative could replace has a case that alternative fails.
/// </remarks>
public sealed class ViewportCameraInputPolicyTests
{
    /// <summary>The World tab profile constants are the donor's.</summary>
    [Fact]
    public void WorldTabConstantsAreTheDonors()
    {
        Assert.Equal(0.003, ViewportCameraInputPolicy.WorldTabLookRadiansPerPixel);
        Assert.Equal(4.0, ViewportCameraInputPolicy.WorldTabDragThreshold);
        Assert.Equal(120, ViewportCameraInputPolicy.WheelDetent);
    }

    /// <summary>
    ///     The World tab key table, including the walk-only meaning of E and Q and the R text-entry guard.
    /// </summary>
    /// <param name="key">The virtual-key code.</param>
    /// <param name="walking">Whether the camera walks.</param>
    /// <param name="mapped">Whether the host mapped the key.</param>
    /// <param name="textEntry">Whether a text field holds focus.</param>
    /// <param name="expected">The World tab's command.</param>
    [Theory]
    [InlineData(0x46, false, false, false, ViewportKeyCommand.ToggleWalk)]
    [InlineData(0x46, true, false, false, ViewportKeyCommand.ToggleWalk)]
    [InlineData(0x21, false, false, false, ViewportKeyCommand.IncreaseDrawDistance)]
    [InlineData(0x22, true, false, false, ViewportKeyCommand.DecreaseDrawDistance)]
    [InlineData(0x1B, false, false, false, ViewportKeyCommand.ClearSelection)]
    [InlineData(0x45, true, false, false, ViewportKeyCommand.PickCenter)]
    [InlineData(0x45, false, false, false, ViewportKeyCommand.None)]
    [InlineData(0x51, true, false, false, ViewportKeyCommand.SelectPrevious)]
    [InlineData(0x51, false, false, false, ViewportKeyCommand.None)]
    [InlineData(0x52, false, false, false, ViewportKeyCommand.Reframe)]
    [InlineData(0x52, false, false, true, ViewportKeyCommand.None)]
    [InlineData(0x24, false, false, true, ViewportKeyCommand.Reframe)]
    [InlineData(0x31, false, true, false, ViewportKeyCommand.Custom)]
    [InlineData(0x31, false, false, false, ViewportKeyCommand.None)]
    [InlineData(0x30, true, true, false, ViewportKeyCommand.Custom)]
    [InlineData(0x0D, false, true, false, ViewportKeyCommand.Custom)]
    [InlineData(0x0D, false, false, false, ViewportKeyCommand.None)]
    [InlineData(0x50, true, true, false, ViewportKeyCommand.Custom)]
    [InlineData(0x57, false, true, false, ViewportKeyCommand.None)]
    [InlineData(0x46, false, true, false, ViewportKeyCommand.ToggleWalk)]
    [InlineData(0x1B, false, true, false, ViewportKeyCommand.ClearSelection)]
    public void KeyTableMatchesTheWorldTab(int key, bool walking, bool mapped, bool textEntry,
        ViewportKeyCommand expected)
    {
        Assert.Equal(expected, ViewportCameraInputPolicy.KeyCommandFor(key, walking, mapped, textEntry));
    }

    /// <summary>Every command fires once per press except Escape, which the World tab repeats while held.</summary>
    [Fact]
    public void OnlyClearSelectionRepeats()
    {
        foreach (var command in Enum.GetValues<ViewportKeyCommand>())
        {
            var repeats = command is ViewportKeyCommand.ClearSelection or ViewportKeyCommand.None;
            Assert.Equal(!repeats, ViewportCameraInputPolicy.IsLatched(command));
        }
    }

    /// <summary>The held movement keys are the World tab's and the native scene input's, and nothing else.</summary>
    /// <param name="key">The virtual-key code.</param>
    /// <param name="movement">Whether the key moves or modifies movement.</param>
    [Theory]
    [InlineData(0x57, true)]
    [InlineData(0x41, true)]
    [InlineData(0x53, true)]
    [InlineData(0x44, true)]
    [InlineData(0x51, true)]
    [InlineData(0x45, true)]
    [InlineData(0x10, true)]
    [InlineData(0x11, true)]
    [InlineData(0x20, true)]
    [InlineData(0xA0, false)]
    [InlineData(0xA2, false)]
    [InlineData(0x26, false)]
    [InlineData(0x46, false)]
    [InlineData(0x52, false)]
    public void MovementKeysAreExactlyTheSharedSet(int key, bool movement)
    {
        Assert.Equal(movement, ViewportCameraInputPolicy.IsMovementKey(key));
    }

    /// <summary>Axes are (right, up, forward); opposite keys cancel and modifiers add no direction.</summary>
    [Fact]
    public void HeldKeysSumToTheMovementAxes()
    {
        Assert.Equal(new Vector3(0, 0, 1), ViewportCameraInputPolicy.MovementAxis(0x57));
        Assert.Equal(new Vector3(0, 0, -1), ViewportCameraInputPolicy.MovementAxis(0x53));
        Assert.Equal(new Vector3(1, 0, 0), ViewportCameraInputPolicy.MovementAxis(0x44));
        Assert.Equal(new Vector3(-1, 0, 0), ViewportCameraInputPolicy.MovementAxis(0x41));
        Assert.Equal(new Vector3(0, 1, 0), ViewportCameraInputPolicy.MovementAxis(0x45));
        Assert.Equal(new Vector3(0, -1, 0), ViewportCameraInputPolicy.MovementAxis(0x51));
        Assert.Equal(new Vector3(1, 0, 1), Sum(0x57, 0x44, 0x10));
        Assert.Equal(Vector3.Zero, Sum(0x57, 0x53));
        Assert.Equal(Vector3.Zero, Sum(0x41, 0x44, 0x45, 0x51));
        Assert.Equal(Vector3.Zero, Sum(0x10, 0x11, 0x20));
        Assert.True(ViewportCameraInputPolicy.IsBoostKey(0x10));
        Assert.True(ViewportCameraInputPolicy.IsSlowKey(0x11));
        Assert.True(ViewportCameraInputPolicy.IsJumpKey(0x20));
        Assert.False(ViewportCameraInputPolicy.IsBoostKey(0xA0));
        Assert.False(ViewportCameraInputPolicy.IsSlowKey(0x10));
        Assert.False(ViewportCameraInputPolicy.IsJumpKey(0x0D));
    }

    /// <summary>
    ///     Hosts may map digits, Enter and P (the World tab's toggles, warp and pose copy) but no input key.
    /// </summary>
    /// <param name="key">The virtual-key code.</param>
    /// <param name="reserved">Whether the input owns the key.</param>
    [Theory]
    [InlineData(0x57, true)]
    [InlineData(0x20, true)]
    [InlineData(0x46, true)]
    [InlineData(0x52, true)]
    [InlineData(0x24, true)]
    [InlineData(0x1B, true)]
    [InlineData(0x21, true)]
    [InlineData(0x22, true)]
    [InlineData(0x30, false)]
    [InlineData(0x39, false)]
    [InlineData(0x0D, false)]
    [InlineData(0x50, false)]
    [InlineData(0x70, false)]
    public void ReservedKeysAreMovementAndGenericCommands(int key, bool reserved)
    {
        Assert.Equal(reserved, ViewportCameraInputPolicy.IsReservedKey(key));
    }

    /// <summary>
    ///     A press moved exactly the limit is a click in the World tab and a drag in the native scene input; both rules
    ///     agree everywhere else.
    /// </summary>
    [Fact]
    public void DragRulesDifferOnlyExactlyAtTheLimit()
    {
        const double limit = 4;
        Assert.False(ViewportCameraInputPolicy.ExceedsDragThreshold(4, 0, limit));
        Assert.False(ViewportCameraInputPolicy.ExceedsDragThreshold(0, -4, limit));
        Assert.True(ViewportCameraInputPolicy.ReachesDragThreshold(4, 0, limit));
        Assert.False(ViewportCameraInputPolicy.IsWithinClickDistance(0, -4, limit));
        Assert.True(ViewportCameraInputPolicy.ExceedsDragThreshold(4.001, 0, limit));
        Assert.True(ViewportCameraInputPolicy.ReachesDragThreshold(4.001, 0, limit));
        Assert.True(ViewportCameraInputPolicy.ExceedsDragThreshold(3, 3, limit));
        Assert.False(ViewportCameraInputPolicy.ExceedsDragThreshold(3.999, 0, limit));
        Assert.False(ViewportCameraInputPolicy.ReachesDragThreshold(2.8, -2.8, limit));
        Assert.True(ViewportCameraInputPolicy.IsWithinClickDistance(2.8, -2.8, limit));
        Assert.False(ViewportCameraInputPolicy.ExceedsDragThreshold(double.NaN, 0, limit));
        Assert.False(ViewportCameraInputPolicy.IsWithinClickDistance(double.NaN, 0, limit));
    }

    /// <summary>
    ///     The World tab turns 0.003 radians per DIP at any viewport size; the native scene input's per-height gain
    ///     turns the same drag by half as much on a viewport twice as tall. Right turns right and down looks down in
    ///     both.
    /// </summary>
    [Fact]
    public void WorldTabLookIsResolutionIndependent()
    {
        var world = ViewportCameraInputPolicy.LookPerPixel(100, 50, 0.003);
        Assert.Equal(0.3f, world.X, 0.000001f);
        Assert.Equal(-0.15f, world.Y, 0.000001f);
        var small = ViewportCameraInputPolicy.LookPerHeight(100, 50, 2 * Math.PI, 600);
        var tall = ViewportCameraInputPolicy.LookPerHeight(100, 50, 2 * Math.PI, 1200);
        Assert.Equal(1.0471976f, small.X, 0.000001f);
        Assert.Equal(-0.5235988f, small.Y, 0.000001f);
        Assert.Equal(small.X / 2, tall.X, 0.000001f);
        Assert.Equal(small.Y / 2, tall.Y, 0.000001f);
        Assert.NotEqual(world.X, small.X, 0.1f);
    }

    /// <summary>One detent is one speed step or one dolly factor; sums of deltas convert in one step.</summary>
    [Fact]
    public void WheelDetentsConvertToStepsAndDolly()
    {
        Assert.Equal(1f, ViewportCameraInputPolicy.WheelSteps(120));
        Assert.Equal(-2f, ViewportCameraInputPolicy.WheelSteps(-240));
        Assert.Equal(0.5f, ViewportCameraInputPolicy.WheelSteps(60));
        Assert.Equal(0f, ViewportCameraInputPolicy.WheelSteps(0));
        Assert.Equal(0.8, ViewportCameraInputPolicy.DollyFactor(0.8, 120), 1e-12);
        Assert.Equal(1.5625, ViewportCameraInputPolicy.DollyFactor(0.8, -240), 1e-12);
        Assert.Equal(1.0, ViewportCameraInputPolicy.DollyFactor(0.8, 0), 1e-12);
    }

    /// <summary>
    ///     The button mask is the native scene input's, and only a single button resolves to its binding.
    /// </summary>
    [Fact]
    public void SingleButtonsResolveToTheirBindings()
    {
        Assert.Equal(1, ViewportCameraInputPolicy.ButtonMask(true, false, false, false));
        Assert.Equal(2, ViewportCameraInputPolicy.ButtonMask(false, true, false, false));
        Assert.Equal(4, ViewportCameraInputPolicy.ButtonMask(false, false, true, false));
        Assert.Equal(11, ViewportCameraInputPolicy.ButtonMask(true, true, false, true));
        const ViewportPointerBinding look = ViewportPointerBinding.Look;
        const ViewportPointerBinding back = ViewportPointerBinding.Back;
        const ViewportPointerBinding none = ViewportPointerBinding.None;
        const ViewportPointerBinding pan = ViewportPointerBinding.Pan;
        Assert.Equal(look, ViewportCameraInputPolicy.BindingFor(1, look, back, none));
        Assert.Equal(back, ViewportCameraInputPolicy.BindingFor(2, look, back, none));
        Assert.Equal(none, ViewportCameraInputPolicy.BindingFor(4, look, back, none));
        Assert.Equal(pan, ViewportCameraInputPolicy.BindingFor(4, look, pan, pan));
        Assert.Equal(none, ViewportCameraInputPolicy.BindingFor(3, look, back, none));
        Assert.Equal(none, ViewportCameraInputPolicy.BindingFor(8, look, back, none));
        Assert.Equal(none, ViewportCameraInputPolicy.BindingFor(0, look, back, none));
    }

    /// <summary>
    ///     Ctrl or Shift swaps look and pan only while orbiting with the option on, and never touches back.
    /// </summary>
    [Fact]
    public void ModifierSwapIsOrbitOnly()
    {
        Assert.True(ViewportCameraInputPolicy.SwapsLookAndPan(true, true, true));
        Assert.False(ViewportCameraInputPolicy.SwapsLookAndPan(false, true, true));
        Assert.False(ViewportCameraInputPolicy.SwapsLookAndPan(true, false, true));
        Assert.False(ViewportCameraInputPolicy.SwapsLookAndPan(true, true, false));
        Assert.Equal(ViewportPointerBinding.Pan, ViewportCameraInputPolicy.Swap(ViewportPointerBinding.Look, true));
        Assert.Equal(ViewportPointerBinding.Look, ViewportCameraInputPolicy.Swap(ViewportPointerBinding.Pan, true));
        Assert.Equal(ViewportPointerBinding.Back, ViewportCameraInputPolicy.Swap(ViewportPointerBinding.Back, true));
        Assert.Equal(ViewportPointerBinding.Look, ViewportCameraInputPolicy.Swap(ViewportPointerBinding.Look, false));
    }

    /// <summary>
    ///     A click lands in the closed rectangle of a laid-out surface, never outside or on an empty one.
    /// </summary>
    [Fact]
    public void InsideIsTheClosedRectangle()
    {
        Assert.True(ViewportCameraInputPolicy.IsInside(0, 0, 640, 480));
        Assert.True(ViewportCameraInputPolicy.IsInside(640, 480, 640, 480));
        Assert.False(ViewportCameraInputPolicy.IsInside(640.001, 10, 640, 480));
        Assert.False(ViewportCameraInputPolicy.IsInside(-0.001, 10, 640, 480));
        Assert.False(ViewportCameraInputPolicy.IsInside(1, 1, 0, 480));
        Assert.False(ViewportCameraInputPolicy.IsInside(double.NaN, 1, 640, 480));
        Assert.False(ViewportCameraInputPolicy.IsInside(1, 1, double.PositiveInfinity, 480));
    }

    /// <summary>Sums the axes of several held keys.</summary>
    /// <param name="keys">Virtual-key codes.</param>
    /// <returns>The summed movement axes.</returns>
    private static Vector3 Sum(params ReadOnlySpan<int> keys)
    {
        var sum = Vector3.Zero;
        foreach (var key in keys)
        {
            sum += ViewportCameraInputPolicy.MovementAxis(key);
        }

        return sum;
    }
}
