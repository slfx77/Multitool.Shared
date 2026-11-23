// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Owns conditional bounds for actual stored bone rests and bind-helper parent inverses in one original skin.</summary>
/// <remarks>
///     These supplied envelopes do not predict edit-bone projection or NumPy arithmetic. The importer must
///     check every actual stored matrix before saving. Original source identity is retained locally; serialized skin,
///     joint and scale associations must match the emitted package. No writer admission is widened by constructing this
///     owner. Packages carrying these conditions require version fourteen, which older importers reject.
/// </remarks>
public sealed class BlendArmatureStaticBounds
{
    private const int MaximumJoints = 65_536;

    /// <summary>Retains private palette lists and derives immutable exact endpoint arrays after complete validation.</summary>
    [SuppressMessage("Sonar", "S107",
        Justification =
            "Retains exact source/scale identity and independently measured bone, helper and root factors.")]
    private BlendArmatureStaticBounds(ModelDocument source, int skinIndex, double optionScale, int[] joints,
        SceneAffineMatrixEnvelope[] rests, SceneAffineMatrixEnvelope[] helpers,
        SceneAffineMatrixEnvelope? evaluatedRoot, BlendArmatureRestChannels? restChannels, CancellationToken token)
    {
        Source = source;
        SkinIndex = skinIndex;
        OptionScale = optionScale;
        JointNodeIndices = Array.AsReadOnly(joints);
        RestMatrices = Array.AsReadOnly(rests);
        HelperParentInverses = Array.AsReadOnly(helpers);
        (RestMinimum, RestMaximum) = Endpoints(rests, token);
        (HelperMinimum, HelperMaximum) = Endpoints(helpers, token);
        EvaluatedRootEnvelope = evaluatedRoot;
        EvaluatedRoot = evaluatedRoot is null
            ? null
            : Array.AsReadOnly(evaluatedRoot.Components.Select(static lane => lane.Low).ToArray());
        RestChannelOwner = restChannels;
    }

    /// <summary>The exact original immutable source; source payloads are never duplicated into the recipe.</summary>
    [JsonIgnore]
    public ModelDocument Source { get; }

    /// <summary>The unchanged original skin index.</summary>
    public int SkinIndex { get; }

    /// <summary>The exact positive option scale used by the package whose static construction is guarded.</summary>
    public double OptionScale { get; }

    /// <summary>Owned original node identities in exact skin-palette order.</summary>
    public IReadOnlyList<int> JointNodeIndices { get; }

    /// <summary>Immutable complete affine bounds for the actual post-edit-mode bone.matrix_local values.</summary>
    [JsonIgnore]
    public IReadOnlyList<SceneAffineMatrixEnvelope> RestMatrices { get; }

    /// <summary>Immutable complete affine bounds for actual bind-helper matrix_parent_inverse values after storage.</summary>
    [JsonIgnore]
    public IReadOnlyList<SceneAffineMatrixEnvelope> HelperParentInverses { get; }

    /// <summary>Owned row-major lower rest endpoints, without additional rounding during serialization.</summary>
    public IReadOnlyList<IReadOnlyList<double>> RestMinimum { get; }

    /// <summary>Owned row-major upper rest endpoints in the same exact original joint order.</summary>
    public IReadOnlyList<IReadOnlyList<double>> RestMaximum { get; }

    /// <summary>Owned row-major lower helper parent-inverse endpoints.</summary>
    public IReadOnlyList<IReadOnlyList<double>> HelperMinimum { get; }

    /// <summary>Owned row-major upper helper parent-inverse endpoints.</summary>
    public IReadOnlyList<IReadOnlyList<double>> HelperMaximum { get; }

    /// <summary>Optional actual evaluated root storage; version sixteen requires its exact final importer recheck.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<double>? EvaluatedRoot { get; }

    /// <summary>The same immutable exact root used by destination hierarchy and armature preparation.</summary>
    [JsonIgnore]
    internal SceneAffineMatrixEnvelope? EvaluatedRootEnvelope { get; }

    /// <summary>Optional exact true-rest chan_mat storage; version seventeen requires its final evaluated bitwise recheck.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<IReadOnlyList<double>>? RestChannels => RestChannelOwner?.Stored;

    /// <summary>Exact layout-associated runtime matrices, never used as animated phase evidence.</summary>
    [JsonIgnore]
    internal BlendArmatureRestChannels? RestChannelOwner { get; }

    /// <summary>
    ///     Conservative retained endpoint, envelope, palette and wrapper bytes, counting shared immutable matrices
    ///     independently.
    /// </summary>
    [JsonIgnore]
    public long RetainedBytes => EstimateRetainedBytes(JointNodeIndices.Count);

    /// <summary>Admits the palette domain and reserves its immutable matrices and serialized endpoints before allocation.</summary>
    /// <param name="jointCount">The nonempty original palette size.</param>
    /// <returns>Conservative retained bytes counting borrowed immutable envelopes independently.</returns>
    /// <exception cref="NotSupportedException">The palette exceeds the supported one through 65,536 joint domain.</exception>
    internal static long EstimateRetainedBytes(int jointCount)
    {
        if (jointCount is < 1 or > MaximumJoints)
        {
            throw new NotSupportedException("Static Blender armature bounds require 1 through 65,536 original joints.");
        }

        return 5120L + jointCount * 3072L;
    }

    /// <summary>Admits and owns exact conditional matrix domains without constructing a replacement bone rest.</summary>
    /// <param name="source">The original immutable document.</param>
    /// <param name="skinIndex">Its exact skin index.</param>
    /// <param name="optionScale">The finite positive requested package scale.</param>
    /// <param name="restMatrices">One finite affine actual-rest envelope per original joint.</param>
    /// <param name="helperParentInverses">One finite affine actual-helper envelope in the same joint order.</param>
    /// <param name="token">Cancels validation, copying and endpoint publication.</param>
    /// <returns>An immutable complete conditional static recipe, with no source or animated skin fidelity claim.</returns>
    /// <exception cref="ArgumentNullException">A required owner or palette is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The skin, scale or stored Float32 endpoint domain is invalid.</exception>
    /// <exception cref="ArgumentException">Palettes disagree, an entry is null, or original joints are absent or repeated.</exception>
    /// <exception cref="NotSupportedException">The original palette exceeds the bounded nonempty joint domain.</exception>
    /// <exception cref="OperationCanceledException">Cancellation prevents publication of a partial owner.</exception>
    public static BlendArmatureStaticBounds Create(ModelDocument source, int skinIndex, double optionScale,
        IReadOnlyList<SceneAffineMatrixEnvelope> restMatrices,
        IReadOnlyList<SceneAffineMatrixEnvelope> helperParentInverses, CancellationToken token = default)
    {
        return Create(source, skinIndex, optionScale, restMatrices, helperParentInverses, null, token);
    }

    /// <summary>Retains measured root storage with the same exact source, scale and immutable original-order skin receipt.</summary>
    internal static BlendArmatureStaticBounds Create(ModelDocument source, int skinIndex, double optionScale,
        IReadOnlyList<SceneAffineMatrixEnvelope> restMatrices,
        IReadOnlyList<SceneAffineMatrixEnvelope> helperParentInverses,
        SceneAffineMatrixEnvelope? evaluatedRoot, CancellationToken token)
    {
        return Create(source, skinIndex, optionScale, restMatrices, helperParentInverses, evaluatedRoot, null, token);
    }

    /// <summary>Retains complete measured rest channels alongside their original skin, scale and static root conditions.</summary>
    [SuppressMessage("Sonar", "S107", Justification =
        "Keeps exact source/skin/scale identity and independent rest/helper/root/channel conditions explicit.")]
    internal static BlendArmatureStaticBounds Create(ModelDocument source, int skinIndex, double optionScale,
        IReadOnlyList<SceneAffineMatrixEnvelope> restMatrices,
        IReadOnlyList<SceneAffineMatrixEnvelope> helperParentInverses,
        SceneAffineMatrixEnvelope? evaluatedRoot, BlendArmatureRestChannels? restChannels, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(restMatrices);
        ArgumentNullException.ThrowIfNull(helperParentInverses);
        token.ThrowIfCancellationRequested();
        if ((uint)skinIndex >= (uint)source.Skins.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(skinIndex));
        }

        if (!double.IsFinite(optionScale) || optionScale <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(optionScale));
        }

        if (evaluatedRoot is not null)
        {
            _ = BlendRootPrecision.Context(source, optionScale, evaluatedRoot);
        }

        var sourceJoints = source.Skins[skinIndex].JointNodeIndices;
        if (sourceJoints.Count is < 1 or > MaximumJoints)
        {
            throw new NotSupportedException("Static Blender armature bounds require 1 through 65,536 original joints.");
        }

        if (restMatrices.Count != sourceJoints.Count || helperParentInverses.Count != sourceJoints.Count)
        {
            throw new ArgumentException("Static Blender armature bound palettes must match every original joint.");
        }

        if (restChannels is not null && (evaluatedRoot is null || restChannels.Matrices.Count != sourceJoints.Count))
        {
            throw new ArgumentException("Measured rest channels require their measured root and every original joint.",
                nameof(restChannels));
        }

        restChannels?.RequireSource(source, skinIndex, optionScale);
        var joints = new int[sourceJoints.Count];
        var used = new HashSet<int>();
        for (var joint = 0; joint < joints.Length; joint++)
        {
            token.ThrowIfCancellationRequested();
            var node = sourceJoints[joint];
            if ((uint)node >= (uint)source.Nodes.Count || !used.Add(node))
            {
                throw new ArgumentException(
                    "Static Blender armature bounds require unique present original joint nodes.", nameof(source));
            }

            joints[joint] = node;
        }

        var rests = CopyMatrices(restMatrices, nameof(restMatrices), token);
        var helpers = CopyMatrices(helperParentInverses, nameof(helperParentInverses), token);
        var result = new BlendArmatureStaticBounds(source, skinIndex, optionScale, joints, rests, helpers,
            evaluatedRoot, restChannels, token);
        token.ThrowIfCancellationRequested();
        return result;
    }

    /// <summary>Requires the same exact source, original skin and requested scale before a writer consumes these bounds.</summary>
    /// <param name="source">The unchanged original document.</param>
    /// <param name="skinIndex">The original skin identity.</param>
    /// <param name="optionScale">The exact requested package scale.</param>
    /// <exception cref="ArgumentException">The source association, skin index or scale differs.</exception>
    public void RequireSource(ModelDocument source, int skinIndex, double optionScale)
    {
        if (!ReferenceEquals(Source, source) || SkinIndex != skinIndex ||
            BitConverter.DoubleToInt64Bits(OptionScale) != BitConverter.DoubleToInt64Bits(optionScale))
        {
            throw new ArgumentException(
                "Static Blender armature bounds belong to their exact original source, skin and output scale.",
                nameof(source));
        }
    }

    /// <summary>Copies the palette while requiring a nonempty finite Float32 storage image in every unchanged affine lane.</summary>
    private static SceneAffineMatrixEnvelope[] CopyMatrices(IReadOnlyList<SceneAffineMatrixEnvelope> matrices,
        string parameterName, CancellationToken token)
    {
        var copy = new SceneAffineMatrixEnvelope[matrices.Count];
        for (var joint = 0; joint < copy.Length; joint++)
        {
            token.ThrowIfCancellationRequested();
            var matrix = matrices[joint] ??
                         throw new ArgumentException("A static armature bound matrix is null.", parameterName);
            foreach (var lane in matrix.Components)
            {
                if (lane.Low < -float.MaxValue || lane.High > float.MaxValue)
                {
                    throw new ArgumentOutOfRangeException(parameterName,
                        "Static armature endpoints exceed finite Float32 storage.");
                }

                var low = (float)lane.Low;
                var high = (float)lane.High;
                if (low < lane.Low)
                {
                    low = MathF.BitIncrement(low);
                }

                if (high > lane.High)
                {
                    high = MathF.BitDecrement(high);
                }

                if (low > high)
                {
                    throw new ArgumentOutOfRangeException(parameterName,
                        "A static armature lane contains no stored Float32 value.");
                }
            }

            copy[joint] = matrix;
        }

        return copy;
    }

    /// <summary>Snapshots both exact interval endpoints in the package's canonical row-vector order.</summary>
    private static (IReadOnlyList<IReadOnlyList<double>> Low, IReadOnlyList<IReadOnlyList<double>> High)
        Endpoints(SceneAffineMatrixEnvelope[] matrices, CancellationToken token)
    {
        var low = new IReadOnlyList<double>[matrices.Length];
        var high = new IReadOnlyList<double>[matrices.Length];
        for (var joint = 0; joint < matrices.Length; joint++)
        {
            token.ThrowIfCancellationRequested();
            var minimum = new double[16];
            var maximum = new double[16];
            for (var lane = 0; lane < minimum.Length; lane++)
            {
                minimum[lane] = matrices[joint].Components[lane].Low;
                maximum[lane] = matrices[joint].Components[lane].High;
            }

            low[joint] = Array.AsReadOnly(minimum);
            high[joint] = Array.AsReadOnly(maximum);
        }

        return (Array.AsReadOnly(low), Array.AsReadOnly(high));
    }
}
