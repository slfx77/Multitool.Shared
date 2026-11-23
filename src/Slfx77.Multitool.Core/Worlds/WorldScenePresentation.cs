// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Maps;

namespace Slfx77.Multitool.Core.Worlds;

/// <summary>The loaded 3D scene of one world catalog entry, with how scene views identify and describe its elements.</summary>
/// <remarks>
///     A scene has no map inspection domain of its own; a presenter that picks elements supplies its own domain through
///     <see cref="Elements" />. Element identities (<see cref="WorldSceneInstance.Id" />) are shared with the entry's map
///     markers, which is how one selection follows a switch between the 2D and 3D views.
/// </remarks>
public sealed class WorldScenePresentation
{
    private readonly IWorldElementTargets? _elements;

    /// <summary>Pairs an entry with its loaded scene.</summary>
    /// <param name="entry">The catalog entry, which must offer a scene.</param>
    /// <param name="document">The entry's scene document.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException">The entry does not offer a scene.</exception>
    public WorldScenePresentation(WorldEntry entry, WorldSceneDocument document)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(document);
        if (!entry.HasScene3D)
        {
            throw new ArgumentException("The world catalog entry does not offer a 3D scene.", nameof(entry));
        }

        Entry = entry;
        Document = document;
    }

    /// <summary>Gets the catalog entry.</summary>
    public WorldEntry Entry { get; }

    /// <summary>Gets the scene document.</summary>
    public WorldSceneDocument Document { get; }

    /// <summary>
    ///     Gets the optional bridge from element identities to the scene picker's occurrences; its domain carries the
    ///     entry's source generation.
    /// </summary>
    /// <exception cref="ArgumentException">The bridge's domain belongs to another source generation.</exception>
    public IWorldElementTargets? Elements
    {
        get => _elements;
        init
        {
            if (value is not null && value.Domain.SourceGeneration != Entry.SourceGeneration)
            {
                throw new ArgumentException("The element bridge belongs to another source generation than its entry.",
                    nameof(Elements));
            }

            _elements = value;
        }
    }

    /// <summary>Gets the optional property lookup for a picked element, by element identity.</summary>
    public Func<ulong, MapInspectionDetails?>? DescribeElement { get; init; }
}
