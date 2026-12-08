// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>Where a scene preview shows its message (<see cref="ScenePreviewMessage" />).</summary>
public enum ScenePreviewMessagePlacement
{
    /// <summary>No message is set; nothing is shown and no room is taken.</summary>
    Hidden,

    /// <summary>Nothing is presented, so the message lies where the picture would be, centred in the viewport's place.</summary>
    InPlaceOfPicture,

    /// <summary>A picture or the map is shown, so the message lies below it and never over it.</summary>
    BelowPicture
}
