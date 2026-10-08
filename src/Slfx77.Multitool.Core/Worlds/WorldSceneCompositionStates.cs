// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Worlds;

/// <summary>What a <see cref="WorldSceneCompositionPlan" /> found that the shared default 3D view cannot show in full.</summary>
/// <remarks>
///     The first three states refuse the whole scene with a visible message; the others are notes shown beside a scene
///     that is otherwise drawn. Values are appended only.
/// </remarks>
[Flags]
public enum WorldSceneCompositionStates
{
    /// <summary>Every placed instance that passed the filters is composed.</summary>
    None = 0,

    /// <summary>More instances passed the filters than one composition admits; the scene is refused.</summary>
    TooManyPlacements = 1,

    /// <summary>The scene is streamed by cell and places nothing itself; the scene is refused until chunks stream.</summary>
    StreamedContentOnly = 2,

    /// <summary>No instance remains after filtering and nothing is streamed; the scene is refused as empty.</summary>
    Empty = 4,

    /// <summary>The scene also streams cells, which are not drawn yet; its placed instances are composed.</summary>
    StreamedContentSkipped = 8,

    /// <summary>The scene has billboards, which the default view does not draw yet.</summary>
    BillboardsSkipped = 16,

    /// <summary>The scene has lights, which the default view does not apply yet.</summary>
    LightsSkipped = 32,

    /// <summary>The scene has water planes, which the default view does not draw yet.</summary>
    WaterSkipped = 64,

    /// <summary>Several kept instances share an element identity; only the first of them can be selected.</summary>
    DuplicateElementIds = 128
}
