// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.Core.Worlds;

/// <summary>The streamed content of one grid cell of a world scene, such as one exterior cell.</summary>
/// <remarks>
///     A chunk is built by the adapter when a view first needs it and may be cached by the adapter for the session, as
///     a renderer caches its per-cell placement lists. Collections are copied and bounded by <see cref="WorldLimits" />;
///     the owning document checks legend ordinals and water planes through <see cref="WorldSceneDocument.ValidateChunk" />
///     .
/// </remarks>
public sealed class WorldSceneChunk
{
    private readonly IReadOnlyList<WorldSceneBillboard> _billboards = Array.Empty<WorldSceneBillboard>();
    private readonly IReadOnlyList<WorldSceneInstance> _instances = Array.Empty<WorldSceneInstance>();
    private readonly IReadOnlyList<WorldSceneLight> _lights = Array.Empty<WorldSceneLight>();
    private readonly string? _terrainKey;
    private readonly IReadOnlyList<WorldSceneWaterPlane> _waterPlanes = Array.Empty<WorldSceneWaterPlane>();

    /// <summary>Creates an empty chunk for one grid cell; content is supplied through init-only properties.</summary>
    /// <param name="cell">The chunk's cell in the source's chunk grid.</param>
    public WorldSceneChunk(MapGridCell cell)
    {
        Cell = cell;
    }

    /// <summary>Gets the chunk's cell in the source's chunk grid.</summary>
    public MapGridCell Cell { get; }

    /// <summary>Gets the optional opaque content key of the cell's terrain, resolved like a model key.</summary>
    /// <exception cref="ArgumentException">The key is blank.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The key exceeds the text limit.</exception>
    public string? TerrainKey
    {
        get => _terrainKey;
        init
        {
            MapValidation.OptionalIdentifier(value, nameof(TerrainKey));
            _terrainKey = value;
        }
    }

    /// <summary>Gets optional document-space bounds of everything in the chunk, for culling before it loads its models.</summary>
    public Bounds3? Bounds { get; init; }

    /// <summary>Gets the copied placed models; empty by default.</summary>
    /// <exception cref="ArgumentNullException">The collection is null.</exception>
    /// <exception cref="ArgumentException">An instance is the uninitialized default value.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The collection exceeds the instance limit.</exception>
    public IReadOnlyList<WorldSceneInstance> Instances
    {
        get => _instances;
        init => _instances = WorldValidation.Instances(value, nameof(Instances));
    }

    /// <summary>Gets the copied billboards; empty by default.</summary>
    /// <exception cref="ArgumentNullException">The collection is null.</exception>
    /// <exception cref="ArgumentException">A billboard is the uninitialized default value.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The collection exceeds the billboard limit.</exception>
    public IReadOnlyList<WorldSceneBillboard> Billboards
    {
        get => _billboards;
        init => _billboards = WorldValidation.Billboards(value, nameof(Billboards));
    }

    /// <summary>Gets the copied lights; empty by default.</summary>
    /// <exception cref="ArgumentNullException">The collection is null.</exception>
    /// <exception cref="ArgumentException">A light is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The collection exceeds the light limit.</exception>
    public IReadOnlyList<WorldSceneLight> Lights
    {
        get => _lights;
        init => _lights = MapValidation.Copy(value, WorldLimits.MaximumLights, nameof(Lights));
    }

    /// <summary>Gets the copied water surfaces; empty by default.</summary>
    /// <exception cref="ArgumentNullException">The collection is null.</exception>
    /// <exception cref="ArgumentException">A water plane is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The collection exceeds the water plane limit.</exception>
    public IReadOnlyList<WorldSceneWaterPlane> WaterPlanes
    {
        get => _waterPlanes;
        init => _waterPlanes = MapValidation.Copy(value, WorldLimits.MaximumWaterPlanes, nameof(WaterPlanes));
    }
}
