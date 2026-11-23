using System.Numerics;
using System.Text.Json.Serialization;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Retains one ordered source texture contribution and its explicit RGBA combination equations.</summary>
/// <remarks>
///     The swizzled sample is multiplied componentwise by Constant before it supplies the equations'
///     source input; the accumulated previous value supplies their destination input. RGB comes from ColorOp
///     and alpha from AlphaOp. ResultScale is applied afterward, followed only by the optional ClampResult.
///     Equation clamps remain independent and occur before ResultScale. Roles do not change this algebra.
///     Evaluation uses double intermediates and rounds only the final RGBA output to single precision; it does
///     not establish GPU quantization, filtering, color-space, lighting, or game-specific shader equivalence.
///     An optional coordinate generator replaces the binding's UV set with coordinates generated per view, an
///     optional per-vertex factor multiplies the sample after Constant, and an optional sample clamp then limits each
///     component of that product to [0, 1] before either equation reads it; the summary never projects such a layer
///     into an ordinary binding and reports it instead, so a consumer that consults the summary refuses or reports it.
///     A path that rebuilds the layer through the constructor without these members, or proves it without the summary,
///     drops them; docs/layered-materials.md lists the paths that still do.
/// </remarks>
public sealed record SceneTextureLayer
{
    /// <summary>Creates a source layer without deriving equations, channels, or clamps from its role.</summary>
    /// <param name="role">The layer's declared source purpose.</param>
    /// <param name="binding">The exact image, sampler, coordinate domain, and optional coordinate transform.</param>
    /// <param name="swizzle">The explicit selection of channels and constants from the sampled texture.</param>
    /// <param name="colorOp">The equation supplying RGB from the transformed sample and previous accumulation.</param>
    /// <param name="alphaOp">The independent equation supplying alpha from the same inputs.</param>
    /// <param name="resultScale">Finite signed or HDR component multipliers applied after the equations.</param>
    /// <param name="constant">Finite signed or HDR component multipliers applied after swizzle and before the equations.</param>
    /// <param name="clampResult">Whether to clamp the final scaled RGBA result to [0, 1].</param>
    /// <exception cref="ArgumentNullException">The swizzle or either equation is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     The role is undefined, a binding index is negative,
    ///     or a numeric parameter is nonfinite.
    /// </exception>
    /// <remarks>Document image/sampler bounds and primitive coordinate availability are checked by scene validation.</remarks>
    public SceneTextureLayer(SceneTextureLayerRole role, SceneTextureBinding binding,
        SceneTextureSwizzle swizzle, SceneBlendEquation colorOp, SceneBlendEquation alphaOp,
        Vector4 resultScale, Vector4 constant, bool clampResult = false)
    {
        if (!Enum.IsDefined(role))
        {
            throw new ArgumentOutOfRangeException(nameof(role));
        }

        ValidateBinding(binding);
        ArgumentNullException.ThrowIfNull(swizzle);
        ArgumentNullException.ThrowIfNull(colorOp);
        ArgumentNullException.ThrowIfNull(alphaOp);
        SceneBlendTerm.ValidateColor(resultScale, nameof(resultScale));
        SceneBlendTerm.ValidateColor(constant, nameof(constant));
        Role = role;
        Binding = binding;
        Swizzle = swizzle;
        ColorOp = colorOp;
        AlphaOp = alphaOp;
        ResultScale = resultScale;
        Constant = constant;
        ClampResult = clampResult;
    }

    /// <summary>Creates a source layer that also declares generated coordinates or a per-vertex factor.</summary>
    /// <param name="role">The layer's declared source purpose.</param>
    /// <param name="binding">
    ///     The exact image, sampler, coordinate domain, and optional coordinate transform; a generated layer binds
    ///     coordinate set 0 without a transform.
    /// </param>
    /// <param name="swizzle">The explicit selection of channels and constants from the sampled texture.</param>
    /// <param name="colorOp">The equation supplying RGB from the transformed sample and previous accumulation.</param>
    /// <param name="alphaOp">The independent equation supplying alpha from the same inputs.</param>
    /// <param name="resultScale">Finite signed or HDR component multipliers applied after the equations.</param>
    /// <param name="constant">Finite signed or HDR component multipliers applied after swizzle and before the equations.</param>
    /// <param name="clampResult">Whether to clamp the final scaled RGBA result to [0, 1].</param>
    /// <param name="coordinateGenerator">Optional coordinates generated per vertex and per view instead of a UV set.</param>
    /// <param name="vertexFactor">Optional per-vertex multiplier of the sample, applied after Constant.</param>
    /// <exception cref="ArgumentNullException">The swizzle or either equation is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     The role is undefined, a binding index is negative,
    ///     or a numeric parameter is nonfinite.
    /// </exception>
    /// <exception cref="ArgumentException">A generated layer's binding selects another coordinate set or a transform.</exception>
    /// <remarks>Scene validation checks the attribute streams the generator and the factor read on every primitive.</remarks>
    public SceneTextureLayer(SceneTextureLayerRole role, SceneTextureBinding binding,
        SceneTextureSwizzle swizzle, SceneBlendEquation colorOp, SceneBlendEquation alphaOp,
        Vector4 resultScale, Vector4 constant, bool clampResult,
        SceneTextureCoordinateGenerator? coordinateGenerator, SceneVertexAttributeSelection? vertexFactor)
        : this(role, binding, swizzle, colorOp, alphaOp, resultScale, constant, clampResult)
    {
        if (coordinateGenerator is not null && (binding.TextureCoordinateSet != 0 || binding.Transform is not null))
        {
            throw new ArgumentException(
                "A layer whose coordinates are generated binds coordinate set 0 without a transform.",
                nameof(binding));
        }

        CoordinateGenerator = coordinateGenerator;
        VertexFactor = vertexFactor;
    }

    /// <summary>
    ///     Creates a source layer that also declares generated coordinates, a per-vertex factor or a sample clamp.
    /// </summary>
    /// <param name="role">The layer's declared source purpose.</param>
    /// <param name="binding">
    ///     The exact image, sampler, coordinate domain, and optional coordinate transform; a generated layer binds
    ///     coordinate set 0 without a transform.
    /// </param>
    /// <param name="swizzle">The explicit selection of channels and constants from the sampled texture.</param>
    /// <param name="colorOp">The equation supplying RGB from the transformed sample and previous accumulation.</param>
    /// <param name="alphaOp">The independent equation supplying alpha from the same inputs.</param>
    /// <param name="resultScale">Finite signed or HDR component multipliers applied after the equations.</param>
    /// <param name="constant">
    ///     Finite signed or HDR component multipliers applied after swizzle and before the equations.
    /// </param>
    /// <param name="clampResult">Whether to clamp the final scaled RGBA result to [0, 1].</param>
    /// <param name="coordinateGenerator">
    ///     Optional coordinates generated per vertex and per view instead of a UV set.
    /// </param>
    /// <param name="vertexFactor">Optional per-vertex multiplier of the sample, applied after Constant.</param>
    /// <param name="clampSample">
    ///     Whether each component of the sample, after Constant and the per-vertex factor, is clamped to [0, 1] before
    ///     either equation reads it.
    /// </param>
    /// <exception cref="ArgumentNullException">The swizzle or either equation is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     The role is undefined, a binding index is negative,
    ///     or a numeric parameter is nonfinite.
    /// </exception>
    /// <exception cref="ArgumentException">
    ///     A generated layer's binding selects another coordinate set or a transform.
    /// </exception>
    /// <remarks>
    ///     Scene validation checks the attribute streams the generator and the factor read on every primitive; the
    ///     sample clamp reads none.
    /// </remarks>
    public SceneTextureLayer(SceneTextureLayerRole role, SceneTextureBinding binding,
        SceneTextureSwizzle swizzle, SceneBlendEquation colorOp, SceneBlendEquation alphaOp,
        Vector4 resultScale, Vector4 constant, bool clampResult,
        SceneTextureCoordinateGenerator? coordinateGenerator, SceneVertexAttributeSelection? vertexFactor,
        bool clampSample)
        : this(role, binding, swizzle, colorOp, alphaOp, resultScale, constant, clampResult, coordinateGenerator,
            vertexFactor)
    {
        ClampSample = clampSample;
    }

    /// <summary>The source purpose, which does not imply a combiner or renderer capability.</summary>
    public SceneTextureLayerRole Role { get; }

    /// <summary>The exact image, sampler, UV domain, and optional transform for this occurrence.</summary>
    public SceneTextureBinding Binding { get; }

    /// <summary>The channel selection applied before Constant multiplies the sample.</summary>
    public SceneTextureSwizzle Swizzle { get; }

    /// <summary>The equation supplying RGB; its alpha output is unused.</summary>
    public SceneBlendEquation ColorOp { get; }

    /// <summary>The equation supplying alpha; its RGB outputs are unused.</summary>
    public SceneBlendEquation AlphaOp { get; }

    /// <summary>The component multipliers applied after both equations and their optional clamps.</summary>
    public Vector4 ResultScale { get; }

    /// <summary>The component multipliers applied after swizzle and before either equation.</summary>
    public Vector4 Constant { get; }

    /// <summary>Whether the scaled result is clamped to [0, 1] after applying ResultScale.</summary>
    public bool ClampResult { get; }

    /// <summary>Coordinates generated per vertex and per view instead of the binding's UV set, or null.</summary>
    /// <remarks>Omitted from model dumps when null, so documents without generators dump as before.</remarks>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SceneTextureCoordinateGenerator? CoordinateGenerator { get; }

    /// <summary>A per-vertex multiplier of the sample, applied after Constant, or null.</summary>
    /// <remarks>Omitted from model dumps when null, so documents without vertex factors dump as before.</remarks>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SceneVertexAttributeSelection? VertexFactor { get; }

    /// <summary>
    ///     Whether each component of the sample, after Constant and the per-vertex factor, is clamped to [0, 1] before
    ///     either equation reads it.
    /// </summary>
    /// <remarks>
    ///     This is the saturation of a modulated texture term, such as Brotherhood of Steel's
    ///     Ce = min(255, floor(Te Cf / 128)) (V-ENV); ClampResult clamps the result instead. Omitted from model dumps
    ///     when false, so documents without sample clamps dump as before.
    /// </remarks>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool ClampSample { get; }

    /// <summary>Copies this layer with another binding, keeping every other member.</summary>
    /// <param name="binding">The replacement binding.</param>
    /// <returns>The copy.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The binding is intrinsically invalid.</exception>
    /// <exception cref="ArgumentException">The binding does not suit a generated layer.</exception>
    public SceneTextureLayer WithBinding(SceneTextureBinding binding)
    {
        return new SceneTextureLayer(Role, binding, Swizzle, ColorOp, AlphaOp, ResultScale, Constant, ClampResult,
            CoordinateGenerator, VertexFactor, ClampSample);
    }

    /// <summary>Combines one sampled texture value with the previously accumulated RGBA value.</summary>
    /// <param name="sampledTexture">Finite sampled RGBA before swizzle, in the declared combination domain.</param>
    /// <param name="accumulated">The finite previous RGBA result in the same numeric domain.</param>
    /// <returns>The analytically combined RGBA value rounded to single precision after all declared steps.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Any input component is nonfinite.</exception>
    /// <exception cref="InvalidDataException">An output is nonfinite or rounds to a nonfinite single.</exception>
    /// <exception cref="InvalidOperationException">The layer declares a per-vertex factor, whose value is required.</exception>
    public Vector4 Evaluate(Vector4 sampledTexture, Vector4 accumulated)
    {
        if (VertexFactor is not null)
        {
            throw new InvalidOperationException(
                "This layer multiplies its sample by a per-vertex factor; evaluate it with the factor's value.");
        }

        return Evaluate(sampledTexture, accumulated, 1, 1, 1, 1);
    }

    /// <summary>Combines one sampled texture value, multiplied by its per-vertex factor, with the accumulated value.</summary>
    /// <param name="sampledTexture">Finite sampled RGBA before swizzle, in the declared combination domain.</param>
    /// <param name="accumulated">The finite previous RGBA result in the same numeric domain.</param>
    /// <param name="vertexFactor">
    ///     The interpolated components <see cref="VertexFactor" /> selects, in lanes zero onward, after the stream's
    ///     normalization; the selection's sRGB decoding and scale are applied here and unselected lanes read as one.
    /// </param>
    /// <returns>The analytically combined RGBA value rounded to single precision after all declared steps.</returns>
    /// <exception cref="ArgumentOutOfRangeException">An input component that is used is nonfinite.</exception>
    /// <exception cref="InvalidDataException">An output is nonfinite or rounds to a nonfinite single.</exception>
    /// <exception cref="InvalidOperationException">The layer declares no per-vertex factor.</exception>
    public Vector4 Evaluate(Vector4 sampledTexture, Vector4 accumulated, Vector4 vertexFactor)
    {
        if (VertexFactor is not { } factor)
        {
            throw new InvalidOperationException("This layer declares no per-vertex factor; evaluate it without one.");
        }

        Span<double> lanes = stackalloc double[4];
        for (var lane = 0; lane < lanes.Length; lane++)
        {
            lanes[lane] = factor.Lane(vertexFactor, lane);
            if (!double.IsFinite(lanes[lane]))
            {
                throw new ArgumentOutOfRangeException(nameof(vertexFactor),
                    "A selected factor component is nonfinite.");
            }
        }

        return Evaluate(sampledTexture, accumulated, lanes[0], lanes[1], lanes[2], lanes[3]);
    }

    /// <summary>Applies swizzle, Constant, the factor lanes, the optional sample clamp and both equations.</summary>
    /// <param name="sampledTexture">Finite sampled RGBA before swizzle.</param>
    /// <param name="accumulated">The finite previous RGBA result.</param>
    /// <param name="red">The red factor lane; one without a factor, which leaves the product exact.</param>
    /// <param name="green">The green factor lane.</param>
    /// <param name="blue">The blue factor lane.</param>
    /// <param name="alpha">The alpha factor lane.</param>
    /// <returns>The combined RGBA value.</returns>
    private Vector4 Evaluate(Vector4 sampledTexture, Vector4 accumulated, double red, double green, double blue,
        double alpha)
    {
        var swizzled = Swizzle.Evaluate(sampledTexture);
        SceneBlendTerm.ValidateColor(accumulated, nameof(accumulated));
        ReadOnlySpan<double> source =
        [
            Factored(swizzled.X, Constant.X, red), Factored(swizzled.Y, Constant.Y, green),
            Factored(swizzled.Z, Constant.Z, blue), Factored(swizzled.W, Constant.W, alpha)
        ];
        ReadOnlySpan<double> destination = [accumulated.X, accumulated.Y, accumulated.Z, accumulated.W];
        return new Vector4(EvaluateComponent(source, destination, 0),
            EvaluateComponent(source, destination, 1), EvaluateComponent(source, destination, 2),
            EvaluateComponent(source, destination, 3));
    }

    /// <summary>
    ///     Multiplies one swizzled component by Constant and its factor lane, then applies the sample clamp.
    /// </summary>
    /// <param name="sample">The swizzled sample component.</param>
    /// <param name="constant">The matching component of Constant.</param>
    /// <param name="factor">The matching factor lane; one without a factor.</param>
    /// <returns>The equations' source component, in [0, 1] when the layer clamps its sample.</returns>
    private double Factored(float sample, float constant, double factor)
    {
        var value = (double)sample * constant * factor;
        return ClampSample ? Math.Clamp(value, 0, 1) : value;
    }

    /// <summary>Applies the selected equation, output scale, and optional final clamp to one component.</summary>
    /// <param name="source">The equations' source input: the sample after Constant, the factor and the clamp.</param>
    /// <param name="destination">The previous accumulation, stored as four finite doubles.</param>
    /// <param name="component">The zero-based RGBA output index.</param>
    /// <returns>The final finite single-precision component.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The component index is invalid.</exception>
    /// <exception cref="InvalidDataException">The result is nonfinite or cannot be represented as a finite single.</exception>
    private float EvaluateComponent(ReadOnlySpan<double> source, ReadOnlySpan<double> destination, int component)
    {
        var equation = component == 3 ? AlphaOp : ColorOp;
        var result = equation.EvaluateComponent(source, destination, component) *
                     SceneBlendTerm.GetComponent(ResultScale, component);
        if (!double.IsFinite(result))
        {
            throw new InvalidDataException("The texture layer produced a nonfinite result.");
        }

        return SceneBlendTerm.ToSingle(ClampResult ? Math.Clamp(result, 0, 1) : result);
    }

    /// <summary>Rejects intrinsically invalid bindings without consulting a document or normalizing UV transforms.</summary>
    /// <param name="binding">The image, sampler, coordinate selection, and transform to retain.</param>
    /// <exception cref="ArgumentOutOfRangeException">A binding index is negative or a transform parameter is nonfinite.</exception>
    private static void ValidateBinding(SceneTextureBinding binding)
    {
        if (binding.ImageIndex < 0 || binding.SamplerIndex < 0 || binding.TextureCoordinateSet < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(binding), "Texture binding indices must be nonnegative.");
        }

        if (binding.Transform is not { } transform)
        {
            return;
        }

        if (!float.IsFinite(transform.Offset.X) || !float.IsFinite(transform.Offset.Y) ||
            !float.IsFinite(transform.Scale.X) || !float.IsFinite(transform.Scale.Y) ||
            !float.IsFinite(transform.Rotation) || transform.TextureCoordinateOverride is < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(binding),
                "Texture transforms require finite parameters and a nonnegative coordinate override.");
        }
    }
}
