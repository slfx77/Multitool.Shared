// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Maps;

namespace Slfx77.Multitool.Core.Worlds;

/// <summary>One viewable place in a world catalog: a worldspace, an interior, a dungeon level, a mission or a zone.</summary>
/// <remarks>
///     The constructor takes what every entry has; optional details are init-only properties. Entries are listed in
///     the catalog's groups; <see cref="ParentId" /> nests an entry under another of the same group (levels under a
///     dungeon, exterior cells under their worldspace). Several entries may open the same map or scene document at a
///     different <see cref="DefaultFrame" />, as a cell opens its worldspace's map framed on that cell.
/// </remarks>
public sealed class WorldEntry
{
    private readonly long? _contentCount;
    private readonly MapRectangle? _defaultFrame;
    private readonly string? _detail;
    private readonly string? _parentId;
    private readonly string? _unavailableReason;

    /// <summary>Validates and retains the required fields of an entry.</summary>
    /// <param name="id">Nonblank stable identity, unique within the catalog and compared ordinally.</param>
    /// <param name="label">Display name, such as a worldspace's full name; may be empty.</param>
    /// <param name="kind">What the entry represents.</param>
    /// <param name="groupId">The identity of the catalog group listing the entry.</param>
    /// <param name="capabilities">The views the adapter can actually produce for the entry.</param>
    /// <param name="sourceGeneration">The nonnegative generation of the source that published the entry.</param>
    /// <exception cref="ArgumentNullException">The label is null.</exception>
    /// <exception cref="ArgumentException">An identifier is blank.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A value is undefined, negative or too long.</exception>
    public WorldEntry(string id, string label, WorldEntryKind kind, string groupId, WorldCapabilities capabilities,
        long sourceGeneration)
    {
        MapValidation.Identifier(id, nameof(id));
        MapValidation.Label(label, nameof(label));
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind));
        }

        MapValidation.Identifier(groupId, nameof(groupId));
        if ((capabilities & ~(WorldCapabilities.Map2D | WorldCapabilities.Scene3D)) != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(capabilities));
        }

        ArgumentOutOfRangeException.ThrowIfNegative(sourceGeneration);
        Id = id;
        Label = label;
        Kind = kind;
        GroupId = groupId;
        Capabilities = capabilities;
        SourceGeneration = sourceGeneration;
    }

    /// <summary>Gets the stable identity, for example a worldspace or cell FormID or a map file name.</summary>
    public string Id { get; }

    /// <summary>Gets the display name.</summary>
    public string Label { get; }

    /// <summary>Gets what the entry represents.</summary>
    public WorldEntryKind Kind { get; }

    /// <summary>Gets the identity of the catalog group listing the entry.</summary>
    public string GroupId { get; }

    /// <summary>Gets the views the adapter can produce.</summary>
    public WorldCapabilities Capabilities { get; }

    /// <summary>Gets the generation of the source that published the entry; a host rejects entries from another one.</summary>
    public long SourceGeneration { get; }

    /// <summary>Gets whether a two-dimensional map can be produced.</summary>
    public bool HasMap2D => (Capabilities & WorldCapabilities.Map2D) != 0;

    /// <summary>Gets whether a three-dimensional scene can be produced.</summary>
    public bool HasScene3D => (Capabilities & WorldCapabilities.Scene3D) != 0;

    /// <summary>Gets the identity of the entry this one is nested under, or null for a top-level entry.</summary>
    /// <exception cref="ArgumentException">The identity is blank or names this entry.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The identity exceeds the text limit.</exception>
    public string? ParentId
    {
        get => _parentId;
        init
        {
            MapValidation.OptionalIdentifier(value, nameof(ParentId));
            if (string.Equals(value, Id, StringComparison.Ordinal))
            {
                throw new ArgumentException("A world catalog entry cannot be its own parent.", nameof(ParentId));
            }

            _parentId = value;
        }
    }

    /// <summary>Gets optional secondary text shown and searched with the label, such as an editor ID or a file name.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The text exceeds the text limit.</exception>
    public string? Detail
    {
        get => _detail;
        init
        {
            if (value is not null)
            {
                MapValidation.Label(value, nameof(Detail));
            }

            _detail = value;
        }
    }

    /// <summary>
    ///     Gets optional text saying why the entry opens nothing, such as "random dungeons are not generated" or a
    ///     decoder's refusal; catalogs show it with an entry whose <see cref="Capabilities" /> are none, in place of the
    ///     generic "no map linked".
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The text exceeds the text limit.</exception>
    public string? UnavailableReason
    {
        get => _unavailableReason;
        init
        {
            if (value is not null)
            {
                MapValidation.Label(value, nameof(UnavailableReason));
            }

            _unavailableReason = value;
        }
    }

    /// <summary>Gets the entry's own grid cell when it is one cell of a gridded world, for grid labels and sorting.</summary>
    public MapGridCell? GridCell { get; init; }

    /// <summary>
    ///     Gets an optional nonnegative count of what the entry contains (cells of a worldspace, objects of a cell),
    ///     shown with the entry and available for sorting.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The count is negative.</exception>
    public long? ContentCount
    {
        get => _contentCount;
        init => _contentCount = value is null or >= 0
            ? value
            : throw new ArgumentOutOfRangeException(nameof(ContentCount));
    }

    /// <summary>
    ///     Gets the coordinate frame of the entry's documents when known before loading, so a host can tell whether a
    ///     focus can carry over from another entry; the loaded documents remain authoritative.
    /// </summary>
    public MapCoordinateSpace? Coordinates { get; init; }

    /// <summary>
    ///     Gets the map rectangle to frame when the entry opens, overriding the document's own bounds; its center is
    ///     the entry's default focus.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The rectangle is uninitialized.</exception>
    public MapRectangle? DefaultFrame
    {
        get => _defaultFrame;
        init
        {
            if (value is { } frame)
            {
                MapValidation.Rectangle(frame, nameof(DefaultFrame));
            }

            _defaultFrame = value;
        }
    }
}
