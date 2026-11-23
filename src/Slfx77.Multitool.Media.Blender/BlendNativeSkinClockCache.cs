// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Retains at most one exact support and fourteen completed clock cells for one phase.</summary>
/// <remarks>
///     The phase guards nonconcurrent access and reserves every retained byte before publication.
///     Changing a window, binding or ordered support evicts the old entry. Only immutable pose/channel factors
///     are reused; points, weights, normals and their arithmetic are never cached. Cache evidence carries a
///     throwing work sentinel, so no earlier query callback or cancellation token can survive through it.
/// </remarks>
internal sealed class BlendNativeSkinClockCache
{
    internal const long BaseRetainedBytes = 4096;
    private const int MaximumCells = 14;

    private static readonly Action<int> UnboundWork = static _ =>
        throw new InvalidOperationException("Retained clock-cell evidence requires the current query work owner.");

    private readonly Cell?[] _cells = new Cell?[MaximumCells];
    private BlendArmatureSceneBinding? _binding;
    private int _count;
    private SceneSourcePoseSelection? _selection;
    private Support _support;
    private BlendNativeHierarchyWindow? _window;

    /// <summary>Finds an already complete cover without selecting, constructing or evicting evidence.</summary>
    internal bool ContainsCover(BlendArmatureSceneBinding binding, BlendNativeHierarchyWindow window,
        ReadOnlySpan<int> slots, ReadOnlySpan<BlendNativeSkinGroup> groups, int count,
        Action<int> charge, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (_selection is null)
        {
            return false;
        }

        charge(1);
        var phase = window.MotionOwner!;
        phase.RequireMotionWindow(window);
        token.ThrowIfCancellationRequested();
        if (!ReferenceEquals(binding, _binding) || !ReferenceEquals(window, _window) ||
            Support.Create(slots, groups) != _support)
        {
            return false;
        }

        var first = BitConverter.SingleToInt32Bits(window.SourcePose.StartSeconds);
        var last = BitConverter.SingleToInt32Bits(window.SourcePose.StopSeconds);
        for (var part = 0; part < count; part++)
        {
            charge(1);
            phase.RequireMotionWindow(window);
            token.ThrowIfCancellationRequested();
            var start = BitConverter.SingleToInt32Bits(BlendNativeSkinClockCells.Boundary(first, last, part, count));
            var stop = BitConverter.SingleToInt32Bits(BlendNativeSkinClockCells.Boundary(first, last, part + 1, count));
            var found = false;
            for (var index = 0; index < _count; index++)
            {
                if (_cells[index] is { } cell && cell.FirstBits == start && cell.LastBits == stop)
                {
                    found = true;
                    break;
                }
            }

            if (!found)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Reuses only exact ordered identities, or selects them under the unchanged persistent work owner.</summary>
    /// <remarks>
    ///     Four source lanes include duplicates and inactive slots. Destination joints retain order and
    ///     count; their weights are deliberately absent because channel preparation never consumes weights.
    ///     An unsupported selection or unavailable optional reservation keeps the existing streaming behavior.
    /// </remarks>
    internal SceneSourcePoseSelection? Select(BlendArmatureSceneBinding binding, BlendNativeHierarchyPhase phase,
        BlendNativeHierarchyWindow window, ReadOnlySpan<int> slots, ReadOnlySpan<BlendNativeSkinGroup> groups,
        Action<int> charge, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        phase.RequireMotionWindow(window);
        var support = Support.Create(slots, groups);
        charge(1);
        token.ThrowIfCancellationRequested();
        phase.RequireMotionWindow(window);
        if (_selection is not null && ReferenceEquals(binding, _binding) && ReferenceEquals(window, _window) &&
            support == _support)
        {
            return _selection.WithWorkOwner(charge, token);
        }

        Clear(phase);
        var selection =
            phase.SelectPositionAncestry(window, binding.StaticBounds.SkinIndex, slots, groups, charge, token);
        if (selection is null)
        {
            return null;
        }

        var working = BlendNativeHierarchyPhase.SelectedQueryBytes(selection.NodeIndices.Count);
        // Reuse the conservative complete selected-query bound for each retained cell (including factors
        // referenced by point witnesses); count template dictionaries and transient wrapper storage too.
        var retained = checked(BaseRetainedBytes + selection.NodeIndices.Count * 1024L + MaximumCells * working);
        if (phase.TryReserveClockCellStorage(retained, working, token))
        {
            try
            {
                var completed = selection.WithWorkOwner(UnboundWork, token);
                phase.RequireMotionWindow(window);
                token.ThrowIfCancellationRequested();
                _support = support;
                _binding = binding;
                _window = window;
                _selection = completed;
            }
            finally
            {
                if (_selection is null)
                {
                    phase.ReleaseClockCellStorage();
                }
            }
        }

        return selection;
    }

    /// <summary>Evicts one complete entry before another full window or support is prepared; work is never refunded.</summary>
    internal void Clear(BlendNativeHierarchyPhase phase)
    {
        _selection = null;
        _binding = null;
        _window = null;
        Array.Clear(_cells);
        _count = 0;
        phase.ReleaseClockCellStorage();
    }

    /// <summary>Returns immutable evidence with this query's observer/cancellation wrapper, never the earlier closure.</summary>
    internal bool TryGet(float first, float last, Action<int> charge, CancellationToken token,
        [NotNullWhen(true)] out SceneSourcePoseSelection? source,
        [NotNullWhen(true)] out BlendArmatureDestinationPalette? palette)
    {
        token.ThrowIfCancellationRequested();
        source = null;
        palette = null;
        if (_selection is null)
        {
            return false;
        }

        charge(1); // The bounded lookup is actual work even on a hit.
        _window!.MotionOwner!.RequireMotionWindow(_window);
        token.ThrowIfCancellationRequested();
        var firstBits = BitConverter.SingleToInt32Bits(first);
        var lastBits = BitConverter.SingleToInt32Bits(last);
        for (var index = 0; index < _count; index++)
        {
            var cell = _cells[index]!;
            if (cell.FirstBits != firstBits || cell.LastBits != lastBits)
            {
                continue;
            }

            var currentSource = cell.Source.WithWorkOwner(charge, token);
            var currentPalette = cell.Palette.WithWorkOwner(charge, token);
            token.ThrowIfCancellationRequested();
            source = currentSource;
            palette = currentPalette;
            return true;
        }

        token.ThrowIfCancellationRequested();
        return false;
    }

    /// <summary>Publishes a complete pair only after its original preparation and reservation succeed.</summary>
    internal void Retain(float first, float last, SceneSourcePoseSelection source,
        BlendArmatureDestinationPalette palette, Action<int> charge, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (_selection is null)
        {
            return;
        }

        if (_count >= MaximumCells || !ReferenceEquals(source.OriginalPose, _selection.OriginalPose))
        {
            throw new InvalidOperationException("A clock cache may retain only its fourteen original-window cells.");
        }

        charge(1);
        var retainedSource = source.WithWorkOwner(UnboundWork, token);
        var retainedPalette = palette.WithWorkOwner(UnboundWork, token);
        _window!.MotionOwner!.RequireMotionWindow(_window);
        token.ThrowIfCancellationRequested();
        _cells[_count++] = new Cell(BitConverter.SingleToInt32Bits(first), BitConverter.SingleToInt32Bits(last),
            retainedSource, retainedPalette);
    }

    private sealed record Cell(
        int FirstBits,
        int LastBits,
        SceneSourcePoseSelection Source,
        BlendArmatureDestinationPalette Palette);

    private readonly record struct Support(
        int Source0,
        int Source1,
        int Source2,
        int Source3,
        int Group0,
        int Group1,
        int Group2,
        int Group3,
        int GroupCount)
    {
        /// <summary>Captures exact ordering without canonicalizing inactive or repeated source slots.</summary>
        internal static Support Create(ReadOnlySpan<int> slots, ReadOnlySpan<BlendNativeSkinGroup> groups)
        {
            if (slots.Length != 4 || groups.Length > 4)
            {
                throw new ArgumentException("A clock support requires four source slots and at most four groups.");
            }

            return new Support(slots[0], slots[1], slots[2], slots[3],
                groups.Length > 0 ? groups[0].Joint : -1, groups.Length > 1 ? groups[1].Joint : -1,
                groups.Length > 2 ? groups[2].Joint : -1, groups.Length > 3 ? groups[3].Joint : -1, groups.Length);
        }
    }
}
