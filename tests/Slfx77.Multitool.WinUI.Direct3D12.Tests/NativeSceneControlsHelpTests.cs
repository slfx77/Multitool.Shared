// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Prevents a world overlay from advertising commands absent from its admitted camera or inspection domain.</summary>
public sealed class NativeSceneControlsHelpTests
{
    /// <summary>Every actual camera and inspection combination selects a complete localized prompt.</summary>
    /// <param name="mode">The already admitted navigation mode.</param>
    /// <param name="authored">Whether an authored camera currently owns the pose.</param>
    /// <param name="inspect">Whether the exact composed placement domain can be inspected.</param>
    /// <param name="expected">The complete prompt key.</param>
    [Theory]
    [InlineData(CameraMotionMode.Orbit, false, false, "WorldScene.ControlsHelp.Orbit")]
    [InlineData(CameraMotionMode.Orbit, false, true, "WorldScene.ControlsHelp.OrbitInspection")]
    [InlineData(CameraMotionMode.Fly, false, false, "WorldScene.ControlsHelp.Fly")]
    [InlineData(CameraMotionMode.Fly, false, true, "WorldScene.ControlsHelp.FlyInspection")]
    [InlineData(CameraMotionMode.Walk, false, false, "WorldScene.ControlsHelp.Walk")]
    [InlineData(CameraMotionMode.Walk, false, true, "WorldScene.ControlsHelp.WalkInspection")]
    [InlineData(CameraMotionMode.Orbit, true, false, "WorldScene.ControlsHelp.AuthoredCamera")]
    [InlineData(CameraMotionMode.Orbit, true, true, "SceneInspection.AuthoredCameraPrompt")]
    [InlineData(CameraMotionMode.Fly, true, false, "WorldScene.ControlsHelp.AuthoredCamera")]
    [InlineData(CameraMotionMode.Fly, true, true, "SceneInspection.AuthoredCameraPrompt")]
    [InlineData(CameraMotionMode.Walk, true, false, "WorldScene.ControlsHelp.AuthoredCamera")]
    [InlineData(CameraMotionMode.Walk, true, true, "SceneInspection.AuthoredCameraPrompt")]
    public void AdmittedCapabilitiesSelectExistingCompleteHelp(CameraMotionMode mode, bool authored, bool inspect,
        string expected)
    {
        var key = NativeSceneControlsHelp.ResourceKey(mode, authored, inspect);
        Assert.Equal(expected, key);
        var text = SharedStrings.Create().GetString(key);
        Assert.False(string.IsNullOrWhiteSpace(text));
        Assert.NotEqual(key, text);
    }

    /// <summary>The existing ordinary model preview keeps its original free and authored prompts.</summary>
    /// <param name="authored">Whether the model preview follows an authored camera.</param>
    /// <param name="expected">The original prompt key.</param>
    [Theory]
    [InlineData(false, "SceneInspection.Prompt")]
    [InlineData(true, "SceneInspection.AuthoredCameraPrompt")]
    public void OrdinaryPreviewHelpRemainsCompatible(bool authored, string expected)
    {
        Assert.Equal(expected, NativeSceneControlsHelp.DefaultResourceKey(authored));
    }

    /// <summary>An undefined motion mode cannot silently advertise walking or flight.</summary>
    [Fact]
    public void UndefinedMotionModeDoesNotAdvertiseControls()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            NativeSceneControlsHelp.ResourceKey((CameraMotionMode)(-1), true, true));
    }
}
