// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Core.Worlds;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;

namespace Slfx77.Multitool.WinUI.Direct3D12.Worlds;

/// <summary>Settings of the shared default 3D world presenter; the defaults reproduce the World tab's camera.</summary>
public sealed class NativeWorldScenePresenterOptions
{
    private readonly Vector3 _background = new(.04f);
    private readonly double _dragThresholdDip = 4;
    private readonly IReadOnlyCollection<string> _hiddenLayerSets = [];
    private readonly CameraMotionMode _initialMode = CameraMotionMode.Fly;
    private readonly int _maximumPlacements = WorldSceneCompositionPlan.DefaultMaximumPlacements;
    private readonly double _orbitRadiansPerHeight = 2 * Math.PI;
    private readonly double _wheelFactorPerDetent = .8;

    /// <summary>Gets the immutable color contract used for every complete composition shown by this presenter.</summary>
    /// <remarks>The default preserves existing world rendering; display-space worlds require an application route.</remarks>
    public NativeSceneColorDomain ColorDomain { get; init; }

    /// <summary>Gets the exact depth representation shared by color rendering and integer inspection.</summary>
    public NativeSceneDepthFormat DepthFormat { get; init; }

    /// <summary>Creates an application route for the exact composed document on the existing native owner thread.</summary>
    /// <remarks>
    ///     The factory is retained without invocation during composition or CPU preparation. Each native presentation
    ///     receives a fresh resource-free owner, retired through the ordinary scene and source-generation lifetime.
    ///     It must return that exact document and cover every selected primitive for display-space output.
    /// </remarks>
    public Func<ModelDocument, INativeSceneDrawRoute>? DrawRouteFactory { get; init; }

    /// <summary>Creates an application route for a world scene and its exact composed model on the native owner thread.</summary>
    /// <remarks>
    ///     Set one route factory per presenter. Each invocation creates a fresh route with the lifetime described by
    ///     <see cref="DrawRouteFactory" />.
    /// </remarks>
    public Func<WorldSceneDocument, ModelDocument, INativeSceneDrawRoute>? SceneDrawRouteFactory { get; init; }

    /// <summary>Whether the presenter has an application draw route for its color, scheduling and texture policies.</summary>
    internal bool HasApplicationRoute => DrawRouteFactory is not null || SceneDrawRouteFactory is not null;

    /// <summary>Builds immutable scheduling data for each exact composed document inside its existing generation.</summary>
    /// <remarks>
    ///     The synchronous factory creates data only and acquires no source/native owner. Return null for a composition
    ///     without transparent placements; transparent admission still requires complete coverage.
    /// </remarks>
    public Func<ModelDocument, NativeSceneDrawSchedule?>? DrawScheduleFactory { get; init; }

    /// <summary>Creates resource-free application texture declarations for each exact composed document.</summary>
    /// <remarks>Return null when no additional texture uses are required; no native route is created here.</remarks>
    public Func<ModelDocument, NativeSceneTextureDeclarations?>? ApplicationTexturesFactory { get; init; }

    /// <summary>Gets stock display-blend declarations created against each actual composed world document.</summary>
    /// <remarks>Use the composed material ordinals; declarations from an input chunk are rejected by identity.</remarks>
    public Func<ModelDocument, NativeSceneDisplayBlends?>? DisplayBlendsFactory { get; init; }

    /// <summary>Resolves an authored linear framebuffer clear for the exact composed document.</summary>
    /// <remarks>The resource-free synchronous factory returns null to retain <see cref="Background" />.</remarks>
    public Func<ModelDocument, Vector3?>? BackgroundFactory { get; init; }

    /// <summary>
    ///     Gets the mode a scene opens in; default Fly, the World tab's. Walk falls back to Fly when the scene offers no
    ///     ground queries.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The mode is undefined.</exception>
    public CameraMotionMode InitialMode
    {
        get => _initialMode;
        init => _initialMode =
            Enum.IsDefined(value) ? value : throw new ArgumentOutOfRangeException(nameof(InitialMode));
    }

    /// <summary>Gets the most placements composed into one scene; default and largest 4,096.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is below 1 or above 4,096.</exception>
    public int MaximumPlacements
    {
        get => _maximumPlacements;
        init => _maximumPlacements = value is >= 1 and <= WorldSceneCompositionPlan.DefaultMaximumPlacements
            ? value
            : throw new ArgumentOutOfRangeException(nameof(MaximumPlacements));
    }

    /// <summary>Gets whether initially disabled objects are drawn; false by default, as in the World tab.</summary>
    public bool IncludeDisabled { get; init; }

    /// <summary>Gets whether editor helper geometry such as marker meshes is drawn; false by default.</summary>
    public bool IncludeHelpers { get; init; }

    /// <summary>Gets whether level-of-detail stand-ins are drawn beside the content they duplicate; false by default.</summary>
    public bool IncludeLodStandIns { get; init; }

    /// <summary>Gets the distance in DIPs that turns a click into a drag; default 4, the World tab's.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not positive and finite.</exception>
    public double DragThresholdDip
    {
        get => _dragThresholdDip;
        init => _dragThresholdDip = double.IsFinite(value) && value > 0
            ? value
            : throw new ArgumentOutOfRangeException(nameof(DragThresholdDip));
    }

    /// <summary>Gets the orbit and look rate in radians per viewport height; default two pi.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not positive and finite.</exception>
    public double OrbitRadiansPerHeight
    {
        get => _orbitRadiansPerHeight;
        init => _orbitRadiansPerHeight = double.IsFinite(value) && value > 0
            ? value
            : throw new ArgumentOutOfRangeException(nameof(OrbitRadiansPerHeight));
    }

    /// <summary>Gets the orbit distance factor per wheel detent, between 0 and 1; default 0.8.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not strictly between 0 and 1.</exception>
    public double WheelFactorPerDetent
    {
        get => _wheelFactorPerDetent;
        init => _wheelFactorPerDetent = double.IsFinite(value) && value is > 0 and < 1
            ? value
            : throw new ArgumentOutOfRangeException(nameof(WheelFactorPerDetent));
    }

    /// <summary>Gets the linear RGB clear color, each component in [0, 1]; default 0.04 gray.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A component is outside [0, 1] or not finite.</exception>
    public Vector3 Background
    {
        get => _background;
        init => _background = value.X is >= 0 and <= 1 && value.Y is >= 0 and <= 1 && value.Z is >= 0 and <= 1
            ? value
            : throw new ArgumentOutOfRangeException(nameof(Background));
    }

    /// <summary>
    ///     Gets whether scenes open with faithful magnification: hard texels up close, as the classic software renderers
    ///     drew them; false by default. Distant textures follow FilterDistantTextures. The
    ///     presenter's display settings change it while a scene is shown.
    /// </summary>
    public bool PointSampledTextures { get; init; }

    /// <summary>Gets whether scenes initially filter distant textures with display mipmaps; true by default.</summary>
    /// <remarks>This is a viewer setting; generic scene preparation and capture remain Declared by default.</remarks>
    public bool FilterDistantTextures { get; init; } = true;

    /// <summary>Gets whether this source requires its authored samplers and mip chains without display overrides.</summary>
    /// <remarks>
    ///     When true, both filtering overrides remain off and their existing controls are disabled. Defaults stay
    ///     unchanged.
    /// </remarks>
    public bool AuthoredFilteringRequired { get; init; }

    /// <summary>Gets whether a world's optional preferred aspect initially contains its view within black bars.</summary>
    /// <remarks>False preserves every existing caller. The application owns any control that changes this choice.</remarks>
    public bool UsePreferredAspectRatio { get; init; }

    /// <summary>
    ///     Gets the identities of the layer sets scenes open with turned off (for example a dungeon's ceilings); empty by
    ///     default, so every set is drawn as the world policy draws it. The presenter's Layers settings change them while
    ///     a scene is shown.
    /// </summary>
    /// <exception cref="ArgumentNullException">The value, or one of its identities, is null.</exception>
    public IReadOnlyCollection<string> HiddenLayerSets
    {
        get => _hiddenLayerSets;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            var copy = value.ToArray();
            if (copy.Any(static id => id is null))
            {
                throw new ArgumentNullException(nameof(HiddenLayerSets));
            }

            _hiddenLayerSets = Array.AsReadOnly(copy);
        }
    }

    /// <summary>Gets the element states left out of the composition.</summary>
    internal WorldElementStates ExcludedStates =>
        (IncludeDisabled ? WorldElementStates.None : WorldElementStates.Disabled) |
        (IncludeHelpers ? WorldElementStates.None : WorldElementStates.Helper) |
        (IncludeLodStandIns ? WorldElementStates.None : WorldElementStates.LodStandIn);

    /// <summary>Resolves and validates the current composition's clear without carrying appearance across sources.</summary>
    /// <param name="document">The exact immutable composition being prepared.</param>
    /// <returns>Finite linear RGB in the unit interval, or the configured ordinary fallback.</returns>
    /// <exception cref="ArgumentNullException">The composition is absent.</exception>
    /// <exception cref="InvalidOperationException">The factory returned invalid linear RGB.</exception>
    internal Vector3 ResolveBackground(ModelDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var value = BackgroundFactory?.Invoke(document) ?? Background;
        return value.X is >= 0 and <= 1 && value.Y is >= 0 and <= 1 && value.Z is >= 0 and <= 1
            ? value
            : throw new InvalidOperationException(
                "The background factory must return finite linear RGB in the unit interval.");
    }

    /// <summary>Validates the fixed route and color policy shared by every scene this presenter displays.</summary>
    internal void ValidateForPresenter()
    {
        if (DrawRouteFactory is not null && SceneDrawRouteFactory is not null)
        {
            throw new ArgumentException(
                $"Specify only one of {nameof(DrawRouteFactory)} and {nameof(SceneDrawRouteFactory)}.");
        }

        NativeSceneColorPolicy.ValidateProgram(ColorDomain, HasApplicationRoute);
    }

    /// <summary>Retains the ordinary composed source domain and defers application program creation until native preparation.</summary>
    /// <param name="document">The complete immutable composition already retained by the existing presenter.</param>
    /// <returns>A source-coordinate input that owns no additional source or native resource.</returns>
    /// <exception cref="ArgumentNullException">The composed document is absent.</exception>
    /// <exception cref="NotSupportedException">Display-space output lacks an application program.</exception>
    internal NativeSceneInput CreateInput(ModelDocument document)
    {
        return CreateInput(document, null);
    }

    /// <summary>Retains the scene and the exact composition together for deferred native route creation.</summary>
    /// <param name="document">The composed model.</param>
    /// <param name="scene">The world scene that supplied the composition. Required by a scene-aware factory.</param>
    /// <returns>A source-coordinate input with the configured scheduling, textures and display blends.</returns>
    internal NativeSceneInput CreateInput(ModelDocument document, WorldSceneDocument? scene)
    {
        ArgumentNullException.ThrowIfNull(document);
        _ = NativeSceneDepthPolicy.TargetFormat(DepthFormat);
        ValidateForPresenter();
        if (!HasApplicationRoute && (DrawScheduleFactory is not null || ApplicationTexturesFactory is not null))
        {
            throw new NotSupportedException("World scheduling or textures require an application route.");
        }

        Func<INativeSceneDrawRoute>? factory = null;
        if (SceneDrawRouteFactory is { } sceneFactory)
        {
            ArgumentNullException.ThrowIfNull(scene);
            factory = () => sceneFactory(scene, document);
        }
        else if (DrawRouteFactory is { } documentFactory)
        {
            factory = () => documentFactory(document);
        }

        var schedule = DrawScheduleFactory?.Invoke(document);
        var applicationTextures = ApplicationTexturesFactory?.Invoke(document);
        var displayBlends = DisplayBlendsFactory?.Invoke(document);
        return factory is null
            ? NativeSceneInput.CreateInSourceCoordinates(document, document.DefaultSceneIndex, depthFormat: DepthFormat,
                displayBlends: displayBlends)
            : NativeSceneInput.CreateInSourceCoordinates(document, factory,
                document.DefaultSceneIndex, ColorDomain, null, schedule, DepthFormat, applicationTextures,
                displayBlends);
    }
}
