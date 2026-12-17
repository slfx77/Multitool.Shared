// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.Core.Worlds;

/// <summary>A renderer-agnostic description of one world's 3D scene, sharing its coordinate frame with the world's map.</summary>
/// <remarks>
///     The constructor fixes the frame: the same <see cref="MapCoordinateSpace" /> as the map document (which is what
///     lets a focus move between the 2D and 3D views), the world-up axis, the units and the bounds. Content is either
///     placed in the document (<see cref="Instances" />, <see cref="Billboards" />, <see cref="Lights" />,
///     <see cref="WaterPlanes" />), streamed by cell through <see cref="ChunkSource" />, or both (for example
///     always-loaded
///     persistent objects plus streamed cells). Models and sprites are referenced by key and never copied here; a
///     consumer renderer resolves the keys itself, and the shared default renderer resolves them through
///     <see cref="Content" />. A screen-space background image (<see cref="ScreenBackground" />, such as a game's sky
///     painted into the frame before the scene) is generic and drawn by the default view; what it depicts stays the
///     consumer's. Source-specific inputs that no generic renderer uses (weather, sky geometry, image space, per-object
///     material swaps) stay with the consumer renderer, which finds them through entry and element identities.
/// </remarks>
public sealed class WorldSceneDocument
{
    private readonly IReadOnlyList<WorldSceneBillboard> _billboards = Array.Empty<WorldSceneBillboard>();
    private readonly ICameraCollisionProvider? _collision;
    private readonly WorldSceneGroundCollision? _groundCollision;
    private readonly IReadOnlyList<WorldSceneInstance> _instances = Array.Empty<WorldSceneInstance>();
    private readonly IReadOnlyList<WorldSceneLight> _lights = Array.Empty<WorldSceneLight>();
    private readonly CameraMotionOptions? _motionOptions;
    private readonly double? _preferredAspectRatio;
    private readonly float? _verticalFieldOfViewRadians;
    private readonly SceneWalkBody? _walkBody;
    private readonly IReadOnlyList<WorldSceneWaterPlane> _waterPlanes = Array.Empty<WorldSceneWaterPlane>();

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
            {
                throw new ArgumentException("World up must not lie in the map plane.", nameof(worldUp));
            }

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
            {
                throw new ArgumentException("Water planes need a coordinate space with a world mapping.",
                    nameof(WaterPlanes));
            }

            _waterPlanes = copy;
        }
    }

    /// <summary>Gets the optional source of content streamed by cell; null when everything is placed in the document.</summary>
    public IWorldSceneChunkSource? ChunkSource { get; init; }

    /// <summary>Gets the optional camera pose to open the scene with, such as a door's destination or an overview.</summary>
    public CameraPose? StartPose { get; init; }

    /// <summary>
    ///     Gets the optional opening vertical field of view in radians; null uses
    ///     <see cref="WorldSceneCameraPlan.FieldOfViewRadians" />.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is non-finite or outside the open interval (0, pi).</exception>
    public float? VerticalFieldOfViewRadians
    {
        get => _verticalFieldOfViewRadians;
        init
        {
            if (value is { } angle && (!float.IsFinite(angle) || angle <= 0 || angle >= Math.PI))
            {
                throw new ArgumentOutOfRangeException(nameof(VerticalFieldOfViewRadians));
            }

            _verticalFieldOfViewRadians = value;
        }
    }

    /// <summary>Gets the optional source width/height ratio contained within the view; null fills the full surface.</summary>
    /// <remarks>
    ///     A renderer contains this ratio in a centered integer pixel rectangle with surrounding black bars, rather than
    ///     cropping the source view. Pixel rounding and input mapping use <see cref="SceneViewportFraming" />.
    ///     The allocated surface and its capture dimensions remain unchanged.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">The supplied ratio is nonfinite, zero or negative.</exception>
    public double? PreferredAspectRatio
    {
        get => _preferredAspectRatio;
        init
        {
            SceneViewportFraming.ValidateAspectRatio(value);
            _preferredAspectRatio = value;
        }
    }

    /// <summary>Gets the optional borrowed collision queries that admit walk mode; null limits a view to orbit and fly.</summary>
    /// <remarks>
    ///     A view that walks with them uses them alone, in place of collision over its shown geometry. A document declares
    ///     these or <see cref="GroundCollision" />, not both.
    /// </remarks>
    /// <exception cref="ArgumentException"><see cref="GroundCollision" /> is also set.</exception>
    public ICameraCollisionProvider? Collision
    {
        get => _collision;
        init
        {
            RequireOneCollision(value, _groundCollision, nameof(Collision));
            _collision = value;
        }
    }

    /// <summary>
    ///     Gets the optional ground-only collision source, such as a terrain walked as a floor and never as a wall, which a
    ///     view composes with collision over the rest of its shown geometry: the nodes of the source's layer set are left
    ///     out of the geometry collision, the floor is the higher of the source's ground and the geometry's support within
    ///     the walk body's step, and walls and ceilings are the geometry's, walked with the body
    ///     <see cref="ResolveWalkBody" /> returns (<see cref="WorldSceneGroundCollision" />,
    ///     <see cref="CompositeCameraCollisionProvider" />). Redguard's world documents walk their terrain this way: RG.EXE
    ///     stops Cyrus at the statics and objects on its terrain, never at the terrain. Null keeps a view's collision as it
    ///     was: <see cref="Collision" />, else the shown geometry alone.
    /// </summary>
    /// <exception cref="ArgumentException"><see cref="Collision" /> is also set.</exception>
    public WorldSceneGroundCollision? GroundCollision
    {
        get => _groundCollision;
        init
        {
            RequireOneCollision(_collision, value, nameof(GroundCollision));
            _groundCollision = value;
        }
    }

    /// <summary>Gets the optional provider resolving model and sprite keys for the shared default renderer.</summary>
    public IWorldSceneContentProvider? Content { get; init; }

    /// <summary>
    ///     Gets the optional screen-space background the default view draws first in every frame, over the whole viewport
    ///     and behind all geometry; null keeps the view's clear color.
    /// </summary>
    /// <remarks>
    ///     The view asks the source for an image each frame and stretches it over the viewport through
    ///     <see cref="ScreenBackgroundSampling.SourceIndex" />; it advances the source's frame counter at the source's rate
    ///     while the scene is shown (<see cref="IScreenBackgroundSource" />). The source is borrowed, never disposed, and
    ///     must hold immutable state only.
    /// </remarks>
    public IScreenBackgroundSource? ScreenBackground { get; init; }

    /// <summary>Gets the borrowed, pose-dependent palette light lens control for this scene.</summary>
    /// <remarks>A null control keeps the environment's authored depth scale. The scene does not dispose the control.</remarks>
    public IScenePaletteLightLensControl? PaletteLightLens { get; init; }

    /// <summary>
    ///     Gets optional motion options in this document's own units, which views use instead of the defaults they derive
    ///     from <see cref="Units" />: set them when the game's own walk metrics are known (Arena stands its eye 60 native
    ///     units above the floor, read from the executable, where the derived default would stand it above the 100-unit
    ///     walls).
    /// </summary>
    /// <exception cref="ArgumentException">
    ///     The options' world up is not this document's, or their eye height differs from <see cref="WalkBody" />'s.
    /// </exception>
    public CameraMotionOptions? MotionOptions
    {
        get => _motionOptions;
        init
        {
            if (value is not null && Vector3.Distance(value.WorldUp, WorldUp) > 1e-6f)
            {
                throw new ArgumentException("Motion options must use the document's world up.", nameof(MotionOptions));
            }

            RequireMatchingEyeHeight(value, _walkBody, nameof(MotionOptions));
            _motionOptions = value;
        }
    }

    /// <summary>
    ///     Gets the optional walk body in this document's own units, which a view's geometry collision walks with instead of
    ///     the body it derives from the motion options (see <see cref="ResolveWalkBody" />): set it, with
    ///     <see cref="MotionOptions" />, when the game's own body is known (Battlespire stands its eye 72 units above the
    ///     feet on spheres up to radius 16 and steps under 30, read from the executable, where the derived body steps 35% of
    ///     the eye height on a 24-unit radius). A view that uses <see cref="Collision" /> instead does not use it; beside a
    ///     <see cref="GroundCollision" /> it is the body of the geometry part.
    /// </summary>
    /// <exception cref="ArgumentException">The body's eye height differs from <see cref="MotionOptions" />' eye height.</exception>
    public SceneWalkBody? WalkBody
    {
        get => _walkBody;
        init
        {
            RequireMatchingEyeHeight(_motionOptions, value, nameof(WalkBody));
            _walkBody = value;
        }
    }

    /// <summary>
    ///     Gets whether the document's own collision admits walk mode: <see cref="Collision" />, else the
    ///     <see cref="GroundCollision" /> source, samples ground.
    /// </summary>
    public bool CanWalk => CameraMotion.CanUseMode(CameraMotionMode.Walk, _collision ?? _groundCollision?.Provider);

    /// <summary>Resolves the body a view's geometry collision walks with under the motion options the view uses.</summary>
    /// <param name="motion">The view's motion options: <see cref="MotionOptions" /> when set, else the defaults it derived.</param>
    /// <returns>
    ///     <see cref="WalkBody" /> when set; else the derived body: the options' eye height, a step of 35% of it, a 24-unit
    ///     radius, the options' ceiling headroom above the eye and a 0.05-unit contact retreat, the two unit lengths scaled
    ///     by the options' unit scale.
    /// </returns>
    /// <exception cref="ArgumentNullException">The motion options are null.</exception>
    /// <exception cref="ArgumentException">
    ///     <see cref="WalkBody" /> is set and its eye height differs from the options' eye height (a body given without
    ///     <see cref="MotionOptions" /> meets the derived defaults here).
    /// </exception>
    public SceneWalkBody ResolveWalkBody(CameraMotionOptions motion)
    {
        ArgumentNullException.ThrowIfNull(motion);
        if (_walkBody is null)
        {
            return new SceneWalkBody(motion.EyeHeight, motion.EyeHeight * .35f, 24f * motion.UnitScale,
                motion.CeilingHeadroom, .05f * motion.UnitScale);
        }

        RequireMatchingEyeHeight(motion, _walkBody, nameof(motion));
        return _walkBody;
    }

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
        {
            throw new InvalidDataException("A world scene chunk names a category that is not in the legend.");
        }

        if (chunk.WaterPlanes.Count > 0 && !Coordinates.HasWorldMapping)
        {
            throw new InvalidDataException("A world scene chunk has water but the scene has no world mapping.");
        }
    }

    /// <summary>Rejects a document that declares both a full collision and a ground collision.</summary>
    /// <param name="collision">The full collision, or null.</param>
    /// <param name="ground">The ground collision, or null.</param>
    /// <param name="parameter">The public name of the value being set.</param>
    /// <exception cref="ArgumentException">Both are present.</exception>
    private static void RequireOneCollision(ICameraCollisionProvider? collision, WorldSceneGroundCollision? ground,
        string parameter)
    {
        if (collision is not null && ground is not null)
        {
            throw new ArgumentException("A world scene declares a full collision or a ground collision, not both.",
                parameter);
        }
    }

    /// <summary>Rejects motion options and a walk body that stand the eye at different heights.</summary>
    /// <param name="motion">The motion options, or null.</param>
    /// <param name="body">The walk body, or null.</param>
    /// <param name="parameter">The public name of the value being set.</param>
    /// <exception cref="ArgumentException">Both are present and their eye heights differ by more than a relative 1e-5.</exception>
    private static void RequireMatchingEyeHeight(CameraMotionOptions? motion, SceneWalkBody? body, string parameter)
    {
        if (motion is null || body is null)
        {
            return;
        }

        if (Math.Abs(motion.EyeHeight - body.EyeHeight) > 1e-5f * Math.Max(1f, motion.EyeHeight))
        {
            throw new ArgumentException("The walk body must stand its eye at the motion options' eye height.",
                parameter);
        }
    }

    /// <summary>Rejects a category ordinal outside the legend.</summary>
    /// <param name="maximum">The largest ordinal used.</param>
    /// <param name="parameter">The public property name.</param>
    private void RequireCategories(int maximum, string parameter)
    {
        if (maximum >= Legend.Categories.Count)
        {
            throw new ArgumentException("A world scene element names a category that is not in the legend.",
                parameter);
        }
    }
}
