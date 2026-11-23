// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Selects localized help from the current camera and inspection authority, without issuing commands.</summary>
internal static class NativeSceneControlsHelp
{
    /// <summary>Gets the unchanged model-preview prompt, also used for an inspectable authored world camera.</summary>
    /// <param name="authoredCamera">Whether the current source follows an authored camera.</param>
    /// <returns>The existing shared model-preview help key.</returns>
    internal static string DefaultResourceKey(bool authoredCamera)
    {
        return authoredCamera ? "SceneInspection.AuthoredCameraPrompt" : "SceneInspection.Prompt";
    }

    /// <summary>Gets the help key for the exact admitted camera mode and selectable placement domain.</summary>
    /// <param name="mode">The actual input mode, after any unsupported walking fallback.</param>
    /// <param name="authoredCamera">Whether an authored camera currently prevents free navigation.</param>
    /// <param name="canInspect">Whether the current composed world contains selectable placements.</param>
    /// <returns>A complete shared-catalog help key, including inspection only when it is available.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The camera mode is undefined.</exception>
    internal static string ResourceKey(CameraMotionMode mode, bool authoredCamera, bool canInspect)
    {
        if (!Enum.IsDefined(mode))
        {
            throw new ArgumentOutOfRangeException(nameof(mode));
        }

        if (authoredCamera)
        {
            return canInspect ? DefaultResourceKey(true) : "WorldScene.ControlsHelp.AuthoredCamera";
        }

        return (mode, canInspect) switch
        {
            (CameraMotionMode.Orbit, false) => "WorldScene.ControlsHelp.Orbit",
            (CameraMotionMode.Orbit, true) => "WorldScene.ControlsHelp.OrbitInspection",
            (CameraMotionMode.Fly, false) => "WorldScene.ControlsHelp.Fly",
            (CameraMotionMode.Fly, true) => "WorldScene.ControlsHelp.FlyInspection",
            (CameraMotionMode.Walk, false) => "WorldScene.ControlsHelp.Walk",
            (CameraMotionMode.Walk, true) => "WorldScene.ControlsHelp.WalkInspection",
            _ => throw new ArgumentOutOfRangeException(nameof(mode))
        };
    }
}
