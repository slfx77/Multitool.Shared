// SPDX-License-Identifier: 0BSD
namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>What a browser tile shows, which decides its camera and light.</summary>
public enum NativeSceneThumbnailSubject
{
    /// <summary>A prop or other object: true isometric with its front toward the lower left, lit evenly.</summary>
    Object,

    /// <summary>A figure: a shallow three-quarter view facing right, lit from in front.</summary>
    Character,

    /// <summary>A level or map: isometric from above, lit evenly.</summary>
    Level
}
