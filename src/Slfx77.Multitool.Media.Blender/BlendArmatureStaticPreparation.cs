// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Diagnostics.CodeAnalysis;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using A = Slfx77.Multitool.Media.Blender.BlendArmatureDestinationArithmetic;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Prepares source-associated conditional rest domains and derived bind-helper storage bounds without running Blender.</summary>
/// <remarks>
/// The rest reference follows import_model.py _animation_skin_rest: binary64 inverse, proper Gram-Schmidt,
/// and identity for singular, zero-axis or unsafe references. The local pivoted reference is not a claim of
/// NumPy/LAPACK or Blender edit-bone parity. Every actual post-edit-mode rest and stored helper must pass the
/// importer's static bounds guard. The fixed rest width is that guard's condition, not an a priori numerical
/// error certificate. The helper enclosure covers the entire admitted rest box and the original exact inverse
/// bind. No source bind, rest selection, geometry or final position/normal allowance is replaced here.
/// </remarks>
internal static class BlendArmatureStaticPreparation
{
    private const int MaximumJoints = 65_536;
    private const long MaximumWorkingBytes = 256L * 1024 * 1024;
    private const double RestRelativeAllowance = 1e-6;
    private const double RestHeadroom = (double)float.MaxValue / 16;
    private static readonly BlendMatrixEnvelope Identity = BlendMatrixEnvelope.FromMatrix(Matrix4x4.Identity);

    /// <summary>Builds every original joint's conditional rest and whole-box helper bounds under one admitted node layout.</summary>
    /// <param name="layout">Exact original source association; its ordinary and direct nodes have identity child residuals.</param>
    /// <param name="skinIndex">The unchanged original skin index.</param>
    /// <param name="optionScale">The finite positive package scale associated with subsequent importer checks.</param>
    /// <param name="token">Cancels bounded validation and construction before any result is published.</param>
    /// <param name="chargeWork">Optional persistent accounting, charged before the joint traversal and allocations.</param>
    /// <returns>A complete immutable conditional recipe; original source matrices remain untouched.</returns>
    /// <exception cref="ArgumentException">Source skin identity, palette, bind interpretation or stored matrix domain is invalid.</exception>
    /// <exception cref="NotSupportedException">A bounded complete helper domain cannot remain finite or memory admission fails.</exception>
    internal static BlendArmatureStaticBounds Prepare(BlendNativeHierarchyLayout layout, int skinIndex,
        double optionScale, CancellationToken token, Action<int>? chargeWork = null)
    {
        ArgumentNullException.ThrowIfNull(layout);
        token.ThrowIfCancellationRequested();
        var source = layout.Source;
        var skin = RequireSkin(layout, skinIndex);
        if (!double.IsFinite(optionScale) || optionScale <= 0) throw new ArgumentOutOfRangeException(nameof(optionScale));
        var count = skin.JointNodeIndices.Count;
        chargeWork?.Invoke(count);
        token.ThrowIfCancellationRequested();
        RequireJoints(layout, skin, token);
        var rests = new SceneAffineMatrixEnvelope[count];
        var helpers = new SceneAffineMatrixEnvelope[count];
        Span<double> inverseBind = stackalloc double[16];
        Span<double> reference = stackalloc double[16];
        for (var joint = 0; joint < count; joint++)
        {
            token.ThrowIfCancellationRequested();
            ReadInverseBind(skin, joint, inverseBind);
            ReferenceRest(inverseBind, reference);
            rests[joint] = RestEnvelope(reference);
            helpers[joint] = HelperEnvelope(inverseBind, rests[joint], token);
        }
        token.ThrowIfCancellationRequested();
        var result = BlendArmatureStaticBounds.Create(source, skinIndex, optionScale, rests, helpers, token);
        token.ThrowIfCancellationRequested();
        return result;
    }

    /// <summary>Reserves final recipe endpoints, envelopes, palette lists and fixed reference scratch before construction.</summary>
    /// <param name="jointCount">Original nonempty palette count, capped at 65,536.</param>
    /// <returns>Conservative peak live bytes, including the completed conditional recipe.</returns>
    /// <exception cref="NotSupportedException">The complete palette or memory domain exceeds its bounded allowance.</exception>
    internal static long EstimateWorkingBytes(int jointCount)
    {
        if (jointCount is < 1 or > MaximumJoints)
            throw new NotSupportedException("Static armature preparation requires one to 65,536 original joints.");
        var bytes = 16_384L + jointCount * 3072L;
        if (bytes > MaximumWorkingBytes)
            throw SceneBoundResourceFailure.Create("Static armature preparation exceeds its 256 MiB working allowance.");
        return bytes;
    }

    /// <summary>Reserves the returned immutable recipe after constant-time source, palette-count and bind-mode admission.</summary>
    /// <param name="layout">The exact admitted source layout, without duplicating its node or clip validation.</param>
    /// <param name="skinIndex">The unchanged original skin identity.</param>
    /// <returns>Conservative retained bytes; <see cref="EstimateWorkingBytes"/> separately includes temporary construction space.</returns>
    internal static long EstimateRetainedBytes(BlendNativeHierarchyLayout layout, int skinIndex)
    {
        ArgumentNullException.ThrowIfNull(layout);
        var skin = RequireSkin(layout, skinIndex);
        return BlendArmatureStaticBounds.EstimateRetainedBytes(skin.JointNodeIndices.Count);
    }

    /// <summary>Admits the bounded original palette shape before proportional work or allocations.</summary>
    private static SceneSkin RequireSkin(BlendNativeHierarchyLayout layout, int skinIndex)
    {
        var source = layout.Source;
        layout.RequireSource(source);
        if ((uint)skinIndex >= (uint)source.Skins.Count) throw new ArgumentOutOfRangeException(nameof(skinIndex));
        var skin = source.Skins[skinIndex];
        var count = skin.JointNodeIndices.Count;
        _ = EstimateWorkingBytes(count);
        if (skin.BindMode is not (SceneSkinBindMode.InverseBind or SceneSkinBindMode.JointLocalIdentity) ||
            (skin.BindMode == SceneSkinBindMode.InverseBind && skin.InverseBindMatrices.Count != count) ||
            (skin.BindMode == SceneSkinBindMode.JointLocalIdentity && skin.InverseBindMatrices.Count != 0 &&
                skin.InverseBindMatrices.Count != count))
            throw new ArgumentException("Static armature preparation requires the original complete inverse-bind or joint-local identity palette.", nameof(layout));
        return skin;
    }

    /// <summary>Requires exact unique original node identities before constructing either palette.</summary>
    private static void RequireJoints(BlendNativeHierarchyLayout layout, SceneSkin skin, CancellationToken token)
    {
        var used = new HashSet<int>();
        foreach (var joint in skin.JointNodeIndices)
        {
            token.ThrowIfCancellationRequested();
            if ((uint)joint >= (uint)layout.NodeCount || !used.Add(joint))
                throw new ArgumentException("Static armature preparation requires unique present original joint nodes.", nameof(skin));
        }
    }

    /// <summary>Reads exact source Float32 lanes, validating even the retained optional identity-mode matrices.</summary>
    [SuppressMessage("Sonar", "S1244", Justification = "Affine borders and joint-local identity binds require exact zero/one structural constants; tolerances would admit a different transform.")]
    private static void ReadInverseBind(SceneSkin skin, int joint, Span<double> destination)
    {
        var matrix = skin.InverseBindMatrices.Count == 0 ? Matrix4x4.Identity : skin.InverseBindMatrices[joint];
        for (var row = 0; row < 4; row++)
            for (var column = 0; column < 4; column++)
            {
                var value = matrix[row, column];
                if (!float.IsFinite(value) || (column == 3 && !value.Equals(row == 3 ? 1f : 0f)))
                    throw new ArgumentException("An original inverse bind must contain finite affine stored Float32 lanes.", nameof(skin));
                if (skin.BindMode == SceneSkinBindMode.JointLocalIdentity && !value.Equals(row == column ? 1f : 0f))
                    throw new ArgumentException("Retained joint-local identity binds must remain exact identities.", nameof(skin));
                if (skin.BindMode == SceneSkinBindMode.JointLocalIdentity)
                    destination[row * 4 + column] = row == column ? 1 : 0;
                else destination[row * 4 + column] = value;
            }
    }

    /// <summary>Chooses the importer's reference rest policy without asserting a bitwise match to its inverse implementation.</summary>
    private static void ReferenceRest(ReadOnlySpan<double> inverseBind, Span<double> rest)
    {
        Span<double> bindPose = stackalloc double[16];
        if (!InvertReference(inverseBind, bindPose) || !WithinHeadroom(bindPose))
        {
            SetIdentity(rest);
            return;
        }
        ProperRigidReference(bindPose, rest);
        if (!WithinHeadroom(rest) || !HelperWithinHeadroom(inverseBind, rest)) SetIdentity(rest);
    }

    /// <summary>Computes a fixed-size partial-pivot binary64 inverse reference in the importer's column-vector space.</summary>
    /// <remarks>
    /// No epsilon or condition-number cutoff declares a nonsingular source singular. An exact zero computed pivot
    /// follows the reference singular fallback; nonfinite arithmetic follows the unsafe-reference fallback. A nearly
    /// singular NumPy/reference disagreement is not silently certified: the actual stored rest still must fit its
    /// declared narrow domain. This reference calculation never substitutes for the native runtime inverse enclosure.
    /// </remarks>
    private static bool InvertReference(ReadOnlySpan<double> source, Span<double> destination)
    {
        Span<double> augmented = stackalloc double[32];
        augmented.Clear();
        for (var row = 0; row < 4; row++)
        {
            for (var column = 0; column < 4; column++) augmented[row * 8 + column] = source[column * 4 + row];
            augmented[row * 8 + 4 + row] = 1;
        }
        for (var column = 0; column < 4; column++)
        {
            var pivotRow = column;
            for (var row = column + 1; row < 4; row++)
                if (Math.Abs(augmented[row * 8 + column]) > Math.Abs(augmented[pivotRow * 8 + column])) pivotRow = row;
            var pivot = augmented[pivotRow * 8 + column];
            if (!double.IsFinite(pivot) || pivot.Equals(0d)) return false;
            if (pivotRow != column)
                for (var entry = 0; entry < 8; entry++)
                    (augmented[column * 8 + entry], augmented[pivotRow * 8 + entry]) =
                        (augmented[pivotRow * 8 + entry], augmented[column * 8 + entry]);
            for (var entry = 0; entry < 8; entry++) augmented[column * 8 + entry] /= pivot;
            for (var row = 0; row < 4; row++)
            {
                if (row == column) continue;
                var factor = augmented[row * 8 + column];
                for (var entry = 0; entry < 8; entry++)
                    augmented[row * 8 + entry] -= factor * augmented[column * 8 + entry];
            }
        }
        for (var row = 0; row < 4; row++)
            for (var column = 0; column < 4; column++)
            {
                var value = augmented[column * 8 + 4 + row];
                if (!double.IsFinite(value)) return false;
                destination[row * 4 + column] = value;
            }
        return true;
    }

    /// <summary>Retains translation and builds a proper rotation from the first two bind axes, including zero-axis fallback.</summary>
    private static void ProperRigidReference(ReadOnlySpan<double> bind, Span<double> rest)
    {
        SetIdentity(rest);
        var firstLength = Math.Sqrt(Dot(bind, 0, bind, 0));
        if (!double.IsFinite(firstLength) || firstLength.Equals(0d)) return;
        for (var axis = 0; axis < 3; axis++) rest[axis] = bind[axis] / firstLength;
        var projection = Dot(rest, 0, bind, 4);
        for (var axis = 0; axis < 3; axis++) rest[4 + axis] = bind[4 + axis] - projection * rest[axis];
        var secondLength = Math.Sqrt(Dot(rest, 4, rest, 4));
        if (!double.IsFinite(secondLength) || secondLength.Equals(0d))
        {
            SetIdentity(rest);
            return;
        }
        for (var axis = 0; axis < 3; axis++) rest[4 + axis] /= secondLength;
        rest[8] = rest[1] * rest[6] - rest[2] * rest[5];
        rest[9] = rest[2] * rest[4] - rest[0] * rest[6];
        rest[10] = rest[0] * rest[5] - rest[1] * rest[4];
        for (var axis = 0; axis < 3; axis++) rest[12 + axis] = bind[12 + axis];
    }

    /// <summary>Computes one ordered binary64 three-component reference dot product.</summary>
    private static double Dot(ReadOnlySpan<double> first, int firstOffset, ReadOnlySpan<double> second, int secondOffset) =>
        first[firstOffset] * second[secondOffset] + first[firstOffset + 1] * second[secondOffset + 1] +
        first[firstOffset + 2] * second[secondOffset + 2];

    /// <summary>Tests the importer's finite maximum-Float32/16 reference storage headroom.</summary>
    private static bool WithinHeadroom(ReadOnlySpan<double> matrix)
    {
        foreach (var value in matrix)
            if (!double.IsFinite(value) || Math.Abs(value) > RestHeadroom) return false;
        return true;
    }

    /// <summary>Tests the importer's absolute-product extent in transposed row-vector order, without cancellation.</summary>
    private static bool HelperWithinHeadroom(ReadOnlySpan<double> inverseBind, ReadOnlySpan<double> rest)
    {
        for (var row = 0; row < 4; row++)
            for (var column = 0; column < 4; column++)
            {
                double sum = 0;
                for (var term = 0; term < 4; term++) sum += Math.Abs(rest[row * 4 + term]) * Math.Abs(inverseBind[term * 4 + column]);
                if (!double.IsFinite(sum) || sum > RestHeadroom) return false;
            }
        return true;
    }

    /// <summary>Supplies the fixed importer-enforced candidate width on every nonborder lane, including identity references.</summary>
    private static SceneAffineMatrixEnvelope RestEnvelope(ReadOnlySpan<double> reference)
    {
        var lanes = new B[16];
        for (var lane = 0; lane < lanes.Length; lane++)
        {
            if ((lane & 3) == 3)
            {
                lanes[lane] = B.Exact(lane == 15 ? 1 : 0);
                continue;
            }
            var center = (float)reference[lane];
            if (!float.IsFinite(center)) throw new NotSupportedException("The Blender rest reference exceeds finite Float32 storage.");
            var allowance = Math.BitIncrement(RestRelativeAllowance * Math.Max(1, Math.Abs((double)center)));
            lanes[lane] = B.Around(center, allowance);
        }
        return new SceneAffineMatrixEnvelope(lanes);
    }

    /// <summary>Encloses NumPy's binary64 helper over the entire rest box, then both actual Float32 storage boundaries.</summary>
    /// <remarks>
    /// In scene row order helper = R*IB. Gamma8 bounds any four-term binary64 multiply/sum association, including
    /// FMA; actual operands are finite Float32 values, so nonzero products do not underflow binary64. The admitted
    /// layout has exact identity record.child_inverse. Its mathutils multiplication consequently has one nonzero
    /// term per output lane, making the reused identity C-product enclosure equivalent for every nonzero normal
    /// stored value while retaining possible signed-zero and subnormal flushing outcomes. No arbitrary mathutils
    /// matrix multiplication is certified by that identity-specific equivalence.
    /// </remarks>
    private static SceneAffineMatrixEnvelope HelperEnvelope(ReadOnlySpan<double> inverseBind,
        SceneAffineMatrixEnvelope rest, CancellationToken token)
    {
        var stored = new B[16];
        var gammaEight = Math.BitIncrement(8d / (9_007_199_254_740_992d - 8));
        for (var row = 0; row < 4; row++)
        {
            token.ThrowIfCancellationRequested();
            for (var column = 0; column < 4; column++)
            {
                var sum = B.Exact(0);
                var magnitude = B.Exact(0);
                for (var term = 0; term < 4; term++)
                {
                    var left = rest.Components[row * 4 + term];
                    var right = inverseBind[term * 4 + column];
                    sum += left * B.Exact(right);
                    magnitude += B.Exact(left.Magnitude()) * B.Exact(Math.Abs(right));
                }
                var error = (B.Exact(gammaEight) * B.Exact(magnitude.High)).High;
                var rounded = B.FromBounds(Math.BitDecrement(sum.Low - error), Math.BitIncrement(sum.High + error));
                stored[row * 4 + column] = A.Store(rounded);
            }
        }
        var helper = A.Product(new BlendMatrixEnvelope(stored), Identity, token);
        return new SceneAffineMatrixEnvelope(helper.Components);
    }

    /// <summary>Writes a complete identity reference without retaining any previous partial inversion or normalization.</summary>
    private static void SetIdentity(Span<double> matrix)
    {
        matrix.Clear();
        for (var axis = 0; axis < 4; axis++) matrix[axis * 5] = 1;
    }
}
