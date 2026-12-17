// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Worlds;

/// <summary>Which presentation of a world catalog entry a <see cref="WorldViewerHost" /> shows.</summary>
public enum WorldViewerMode
{
    /// <summary>The entry's two-dimensional map in the host's <see cref="WorldViewerHost.Map" />.</summary>
    Map2D,

    /// <summary>The entry's three-dimensional scene in the host's <see cref="WorldViewerHost.Scene" /> presenter.</summary>
    Scene3D
}
