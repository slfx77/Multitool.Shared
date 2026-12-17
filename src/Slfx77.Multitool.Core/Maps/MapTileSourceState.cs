// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Maps;

/// <summary>What an <see cref="IMapTileSourceStatus" /> reports about the content behind a source's tiles.</summary>
public enum MapTileSourceState
{
    /// <summary>The content exists; tiles load as views request them.</summary>
    Ready,

    /// <summary>The content is still being built, so the layer may stay empty or partly drawn until it is ready.</summary>
    Building,

    /// <summary>The content could not be built; <see cref="IMapTileSourceStatus.Message" /> says why.</summary>
    Failed
}
