// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.Core.Worlds;

/// <summary>A renderer-agnostic description of one world's 3D scene, sharing its coordinate frame with the world's map.</summary>
/// <remarks>
///     The constructor fixes the frame: the same <see cref="MapCoordinateSpace" /> as the map document (which is what
///     lets a focus move between the 2D and 3D views), the world-up axis, the units and the bounds. Content is either
///     placed in the document (<see cref="Instances" />, <see cref="Billboards" />, <see cref="Lights" />,
///     <see cref="WaterPlanes" />), streamed by cell through <see cref="ChunkSource" />, or both (for example always-loaded
///     persistent objects plus streamed cells). Models and sprites are referenced by key and never copied here; a
///     consumer renderer resolves the keys itself, and the shared default renderer resolves them through
///     <see cref="Content" />. Source-specific inputs that no generic renderer uses (weather, sky, image space, per-object
///     material swaps) stay with the consumer renderer, which finds them through entry and element identities.
/// </remarks>
public sealed class WorldSceneDocument
{
    private readonly IReadOnlyList<WorldSceneBillboard> _billboards = Array.Empty<WorldSceneBillboard>();
    private readonly IReadOnlyList<WorldSceneInstance> _instances = Array.Empty<WorldSceneInstance>();
    private readonly IReadOnlyList<WorldSceneLight> _lights = Array.Empty<WorldSceneLight>();
    private readonly IReadOnlyList<WorldSceneWaterPlane> _waterPlanes = Array.Empty<WorldSceneWaterPlane>();
    private readonly CameraMotionOptions? _motionOptions;

    /// <summary>Validates and retains the scene's frame.</summary>
    /// <param name="coordinates">The coordinate space shared with the world's map document.</param>
    /// <param name="worldUp">Finite nonzero up direction in document coordinates; normalized here.</param>
    /// <param name="units">The document unit declaration, as for a model document; no scaling is applied.</param>
    /// <param name="bounds">The document-space bounds of the whole scene, for framing and far-plane choice.</param>
    /// <param name="legend">The categories elements refer to by ordinal; null for none.</param>
    /// <exception cref="ArgumentNullException">A required argument is null.</exception>
    /// <exception cref="ArgumentException">World up lies in the map plane of a mapped coordinate space.</exception>
    /// <exception cref="ArgumentOutOfRangeException">World up is zero-length or non-finite.</exception>
    public WorldSceneDocument(MapCoordinateSpace coordinates, Vector3 worldUp, SceneUnits units, Bounds3 bounds,
        MapLegend? legend = null)
    {
        ArgumentNullException.ThrowIfNull(coordinates);
        ArgumentNullException.ThrowIfNull(units);
        ArgumentNullException.ThrowIfNull(bounds);
        var up = CameraMath.Unit(worldUp.X, worldUp.Y, worldUp.Z, nameof(worldUp));
        if (coordinates.HasWorldMapping)
        {
            var horizontal = coordinates.HorizontalAxis!.Value;
            var vertical = coordinates.VerticalAxis!.Value;
            var normal = CameraMath.Unit((double)vertical.Y * horizontal.Z - (double)vertical.Z * horizontal.Y,
                (double)vertical.Z * horizontal.X - (double)vertical.X * horizontal.Z,
                (double)vertical.X * horizontal.Y - (double)vertical.Y * horizontal.X, nameof(coordinates));
            if (Math.Abs(CameraMath.Dot(up, normal)) <= 1e-6)
                throw new ArgumentException("World up must not lie in the map plane.", nameof(worldUp));
            MapPlaneNormal = normal;
        }

        Coordinates = coordinates;
        WorldUp = up;
        Units = units;
        Bounds = bounds;
        Legend = legend ?? MapLegend.Empty;
    }

    /// <summary>Gets the coordinate space shared with the world's map document.</summary>
    public MapCoordinateSpace Coordinates { get; }

    /// <summary>Gets the normalized up direction, the walk and gravity axis.</summary>
    public Vector3 WorldUp { get; }

    /// <summary>Gets the document unit declaration.</summary>
    public SceneUnits Units { get; }

    /// <summary>Gets document units per meter, the reciprocal of <see cref="SceneUnits.MetersPerUnit" />.</summary>
    /// <remarks>Hosts derive camera speeds and eye height from it; check the units' provenance before trusting it.</remarks>
    public double UnitsPerMeter => 1 / Units.MetersPerUnit;

    /// <summary>Gets the document-space bounds of the whole scene.</summary>
    public Bounds3 Bounds { get; }

    /// <summary>Gets the categories elements refer to; <see cref="MapLegend.Empty" /> when none was supplied.</summary>
    public MapLegend Legend { get; }

    /// <summary>
    ///     Gets the unit normal <c>cross(VerticalAxis, HorizontalAxis)</c> of a mapped coordinate space, the direction
    ///     water heights are measured along; null without a world mapping.
    /// </summary>
    public Vector3? MapPlaneNormal { get; }

    /// <summary>Gets the copied placed models, drawn whenever the scene is shown; empty by default.</summary>
    /// <exception cref="ArgumentNullException">The collection is null.</exception>
    /// <exception cref="ArgumentException">An instance is uninitialized or names a category outside the legend.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The collection exceeds the instance limit.</exception>
    public IReadOnlyList<WorldSceneInstance> Instances
    {
        get => _instances;
        init
        {
            var copy = WorldValidation.Instances(value, nameof(Instances));
            RequireCategories(WorldValidation.MaximumCategory(copy, []), nameof(Instances));
            _instances = copy;
        }
    }

    /// <summary>Gets the copied billboards; empty by default.</summary>
    /// <exception cref="ArgumentNullException">The collection is null.</exception>
    /// <exception cref="ArgumentException">A billboard is uninitialized or names a category outside the legend.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The collection exceeds the billboard limit.</exception>
    public IReadOnlyList<WorldSceneBillboard> Billboards
    {
        get => _billboards;
        init
        {
            var copy = WorldValidation.Billboards(value, nameof(Billboards));
            RequireCategories(WorldValidation.MaximumCategory([], copy), nameof(Billboards));
            _billboards = copy;
        }
    }

    /// <summary>Gets the copied lights, including the ambient and directional light of an interior; empty by default.</summary>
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
    /// <exception cref="ArgumentException">A plane is null, or planes are given without a world mapping.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The collection exceeds the water plane limit.</exception>
    public IReadOnlyList<WorldSceneWaterPlane> WaterPlanes
    {
        get => _waterPlanes;
        init
        {
            var copy = MapValidation.Copy(value, WorldLimits.MaximumWaterPlanes, nameof(WaterPlanes));
            if (copy.Count > 0 && !Coordinates.HasWorldMapping)
                throw new ArgumentException("Water planes need a coordinate space with a world mapping.",
                    nameof(WaterPlanes));
            _waterPlanes = copy;
        }
    }

    /// <summary>Gets the optional source of content streamed by cell; null when everything is placed in the document.</summary>
    public IWorldSceneChunkSource? ChunkSource { get; init; }

    /// <summary>Gets the optional camera pose to open the scene with, such as a door's destination or an overview.</summary>
    public CameraPose? StartPose { get; init; }

    /// <summary>Gets the optional borrowed collision queries that admit walk mode; null limits a view to orbit and fly.</summary>
    public ICameraCollisionProvider? Collision { get; init; }

    /// <summary>Gets the optional provider resolving model and sprite keys for the shared default renderer.</summary>
    public IWorldSceneContentProvider? Content { get; init; }

    /// <summary>
    ///     Gets optional motion options in this document's own units, which views use instead of the defaults they derive
    ///     from <see cref="Units" />: set them when the game's own walk metrics are known (Arena stands its eye 60 native
    ///     units above the floor, read from the executable, where the derived default would stand it above the 100-unit
    ///     walls).
    /// </summary>
    /// <exception cref="ArgumentException">The options' world up is not this document's.</exception>
    public CameraMotionOptions? MotionOptions
    {
        get => _motionOptions;
        init
        {
            if (value is not null && Vector3.Distance(value.WorldUp, WorldUp) > 1e-6f)
                throw new ArgumentException("Motion options must use the document's world up.", nameof(MotionOptions));
            _motionOptions = value;
        }
    }

    /// <summary>Gets whether walk mode is available, which requires collision with ground sampling.</summary>
    public bool CanWalk => CameraMotion.CanUseMode(CameraMotionMode.Walk, Collision);

    /// <summary>Checks a streamed chunk against this document's legend and frame before a view uses it.</summary>
    /// <param name="chunk">A chunk loaded from <see cref="ChunkSource" />.</param>
    /// <exception cref="ArgumentNullException">The chunk is null.</exception>
    /// <exception cref="InvalidDataException">
    ///     An element names a category outside the legend, or the chunk has water without a world mapping.
    /// </exception>
    public void ValidateChunk(WorldSceneChunk chunk)
    {
        ArgumentNullException.ThrowIfNull(chunk);
        if (WorldValidation.MaximumCategory(chunk.Instances, chunk.Billboards) >= Legend.Categories.Count)
            throw new InvalidDataException("A world scene chunk names a category that is not in the legend.");
        if (chunk.WaterPlanes.Count > 0 && !Coordinates.HasWorldMapping)
            throw new InvalidDataException("A world scene chunk has water but the scene has no world mapping.");
    }

    /// <summary>Rejects a category ordinal outside the legend.</summary>
    /// <param name="maximum">The largest ordinal used.</param>
    /// <param name="parameter">The public property name.</param>
    private void RequireCategories(int maximum, string parameter)
    {
        if (maximum >= Legend.Categories.Count)
            throw new ArgumentException("A world scene element names a category that is not in the legend.",
                parameter);
    }
}
