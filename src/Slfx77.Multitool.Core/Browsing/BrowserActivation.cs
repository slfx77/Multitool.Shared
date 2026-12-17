// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Browsing;

/// <summary>What a double-click, double-tap or Enter key on a listed node does, decided by <see cref="BrowserActivator{TNode}.Classify" />.</summary>
public enum BrowserActivation
{
    /// <summary>Nothing: the node is neither a level nor playable media; a single click already previews it.</summary>
    None,

    /// <summary>Show the node's children: a folder, an archive or a multi-asset file, opened first when needed.</summary>
    Enter,

    /// <summary>Play the node in the preview: audio or video.</summary>
    Play
}
