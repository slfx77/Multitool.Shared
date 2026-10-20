// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Worlds;

/// <summary>Classifies a world scene note for presentation, in the order of the scene diagnostic severities.</summary>
/// <remarks>
///     A host shows warnings, which explain something the viewer would otherwise miss, and keeps information out of the
///     view (owner request, October 2026: no verbose notes over the renderer). Values are appended only.
/// </remarks>
public enum WorldSceneNoteKind
{
    /// <summary>How the shown scene was prepared, such as lowered layer sets or skipped billboards; nothing drawn changed.</summary>
    Information = 0,

    /// <summary>A limitation the viewer sees, such as models that could not be loaded or a click that failed.</summary>
    Warning
}
