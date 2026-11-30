using System.Text.Json.Serialization;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Retains typed source raster and shader state independently of a portable material summary.</summary>
/// <remarks>
///     Null fields are undeclared, not inferred engine defaults. A writer must explicitly admit or lower
///     this state; its presence alone never claims an existing renderer can reproduce the source.
/// </remarks>
public sealed class SceneRenderState
{
    /// <summary>Retains independent immutable source states without reducing blending and alpha testing to one mode.</summary>
    /// <param name="blend">Separate RGB and alpha equations, including explicitly disabled state.</param>
    /// <param name="alphaTest">An independent alpha comparison which may coexist with blending.</param>
    /// <param name="depth">Depth testing, writing, comparison and source biases.</param>
    /// <param name="stencil">Source draw orientation and optional stencil test.</param>
    /// <param name="cull">The explicitly excluded faces.</param>
    /// <param name="frontFace">Source winding that defines the front face; required when culling one orientation.</param>
    /// <param name="drawOrder">Optional authored priority and sorting.</param>
    /// <param name="vertexColorUse">Optional RGB routing, neutral scale and independent alpha interpretation.</param>
    /// <param name="viewAngleOpacity">Optional view-angle ramp and its interpretation evidence.</param>
    /// <param name="viewDepthOffset">
    ///     Optional explicit view-depth adjustment, independent of raw depth-test and bias
    ///     declarations.
    /// </param>
    /// <param name="backFaceLighting">
    ///     Optional normal rule for back-facing fragments; undeclared keeps each consumer's reversed back-face
    ///     normal.
    /// </param>
    /// <exception cref="ArgumentException">An enum is undefined or orientation-specific culling lacks winding.</exception>
    public SceneRenderState(SceneBlendState? blend = null, SceneAlphaTest? alphaTest = null,
        SceneDepthState? depth = null, SceneStencilState? stencil = null, SceneCullMode? cull = null,
        SceneFaceWinding? frontFace = null, SceneDrawOrder? drawOrder = null,
        SceneVertexColorUse? vertexColorUse = null, SceneViewAngleOpacity? viewAngleOpacity = null,
        SceneViewDepthOffset? viewDepthOffset = null, SceneBackFaceLighting? backFaceLighting = null)
    {
        if (cull is { } mode && !Enum.IsDefined(mode))
        {
            throw new ArgumentOutOfRangeException(nameof(cull));
        }

        if (frontFace is { } winding && !Enum.IsDefined(winding))
        {
            throw new ArgumentOutOfRangeException(nameof(frontFace));
        }

        if (backFaceLighting is { } lighting && !Enum.IsDefined(lighting))
        {
            throw new ArgumentOutOfRangeException(nameof(backFaceLighting));
        }

        if (cull is SceneCullMode.Front or SceneCullMode.Back && frontFace is null)
        {
            throw new ArgumentException("Orientation-specific culling requires an explicit front-face winding.",
                nameof(frontFace));
        }

        Blend = blend;
        AlphaTest = alphaTest;
        Depth = depth;
        Stencil = stencil;
        Cull = cull;
        FrontFace = frontFace;
        DrawOrder = drawOrder;
        VertexColorUse = vertexColorUse;
        ViewAngleOpacity = viewAngleOpacity;
        ViewDepthOffset = viewDepthOffset;
        BackFaceLighting = backFaceLighting;
    }

    /// <summary>Separate source RGB/alpha equations, or no declaration.</summary>
    public SceneBlendState? Blend { get; }

    /// <summary>The independent alpha test, or no declaration.</summary>
    public SceneAlphaTest? AlphaTest { get; }

    /// <summary>The source depth behavior, or no declaration.</summary>
    public SceneDepthState? Depth { get; }

    /// <summary>The source stencil and orientation behavior, or no declaration.</summary>
    public SceneStencilState? Stencil { get; }

    /// <summary>The explicitly culled faces, or no declaration.</summary>
    public SceneCullMode? Cull { get; }

    /// <summary>The source front-face winding, before any coordinate lowering.</summary>
    public SceneFaceWinding? FrontFace { get; }

    /// <summary>Authored relative ordering, or no declaration.</summary>
    public SceneDrawOrder? DrawOrder { get; }

    /// <summary>Source vertex-color interpretation, or no declaration.</summary>
    public SceneVertexColorUse? VertexColorUse { get; }

    /// <summary>Source view-angle opacity interpretation, or no declaration.</summary>
    public SceneViewAngleOpacity? ViewAngleOpacity { get; }

    /// <summary>Explicit camera-dependent test-depth adjustment, or no declaration; backend admission remains separate.</summary>
    public SceneViewDepthOffset? ViewDepthOffset { get; }

    /// <summary>Which normal lights a back-facing fragment, or no declaration; backend admission remains separate.</summary>
    /// <remarks>Omitted from model dumps when null, so documents without it dump as before.</remarks>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SceneBackFaceLighting? BackFaceLighting { get; }
}
