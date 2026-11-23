// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Core.Worlds;

/// <summary>
///     One source layer set as <see cref="WorldSceneLayerLowering" /> recorded it: its declaration and whether the
///     world view draws it.
/// </summary>
/// <remarks>
///     The declaration fields are copied from the <see cref="SceneLayerSet" /> unchanged, so a host can show what the
///     source declared (identity, label, member count, default state, exclusive group) beside the world policy's
///     decision. Immutable.
/// </remarks>
public sealed class WorldSceneLoweredLayerSet
{
    /// <summary>Records one set.</summary>
    /// <param name="id">The set's ordinal identity.</param>
    /// <param name="label">The set's display label.</param>
    /// <param name="sourceKind">The adapter's source classification.</param>
    /// <param name="memberCount">The number of node references the set declared, repetitions included.</param>
    /// <param name="defaultOn">The source-declared initial choice.</param>
    /// <param name="exclusiveGroup">The exclusive group, or null.</param>
    /// <param name="isDrawn">Whether the world view draws the set's members.</param>
    /// <param name="isViewerHidden">Whether the set is hidden because the viewer turned it off.</param>
    internal WorldSceneLoweredLayerSet(string id, string label, string sourceKind, int memberCount, bool defaultOn,
        string? exclusiveGroup, bool isDrawn, bool isViewerHidden = false)
    {
        Id = id;
        Label = label;
        SourceKind = sourceKind;
        MemberCount = memberCount;
        DefaultOn = defaultOn;
        ExclusiveGroup = exclusiveGroup;
        IsDrawn = isDrawn;
        IsViewerHidden = isViewerHidden;
    }

    /// <summary>Gets the set's ordinal identity, as declared.</summary>
    public string Id { get; }

    /// <summary>Gets the set's display label, as declared (possibly empty).</summary>
    public string Label { get; }

    /// <summary>Gets the adapter's source classification, as declared.</summary>
    public string SourceKind { get; }

    /// <summary>Gets the number of node references the set declared, repetitions included.</summary>
    public int MemberCount { get; }

    /// <summary>Gets the source-declared initial choice.</summary>
    public bool DefaultOn { get; }

    /// <summary>Gets the exclusive group the set belongs to, or null for a set without alternatives.</summary>
    public string? ExclusiveGroup { get; }

    /// <summary>
    ///     Gets whether the world view draws the set's members: every set without an exclusive group, and every
    ///     default-on alternative of a group, unless the viewer turned the set off. A hidden set's members keep their
    ///     nodes and are made invisible.
    /// </summary>
    public bool IsDrawn { get; }

    /// <summary>
    ///     Gets whether the set is hidden because the viewer turned it off (the hidden-set overload of
    ///     <see cref="WorldSceneLayerLowering.Lower(ModelDocument, string?, IReadOnlySet{string}?, CancellationToken)" />),
    ///     whatever the policy would have decided.
    /// </summary>
    public bool IsViewerHidden { get; }
}
