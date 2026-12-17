// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Owns the native local rest operands that global bone matrices do not reconstruct bit for bit.</summary>
/// <remarks>Captured from the same freshly constructed FULL/local/unconnected, single-segment armature.
/// Local matrices contain bone.matrix and bone.head, before adding the stored parent length to Y.
/// The final importer must check these operands again; they are not an animation or inverse certificate.</remarks>
internal sealed class BlendDirectRigNativeRest
{
    internal BlendDirectRigNativeRest(IReadOnlyList<Matrix4x4> locals, IReadOnlyList<float> lengths)
    {
        ArgumentNullException.ThrowIfNull(locals);
        ArgumentNullException.ThrowIfNull(lengths);
        if (locals.Count is < 1 or > 4096 || lengths.Count != locals.Count)
        {
            throw new ArgumentException("Native direct bone operands must cover a bounded complete palette.", nameof(locals));
        }
        for (var joint = 0; joint < locals.Count; joint++)
        {
            if (!SceneValidation.IsFiniteAffine(locals[joint]) ||
                !float.IsFinite(lengths[joint]) || lengths[joint] <= 0)
            {
                throw new ArgumentException("Native direct bone operands must retain finite stored values.", nameof(locals));
            }
        }
        LocalMatrices = Array.AsReadOnly(locals.ToArray());
        Lengths = Array.AsReadOnly(lengths.ToArray());
    }

    internal IReadOnlyList<Matrix4x4> LocalMatrices { get; }
    internal IReadOnlyList<float> Lengths { get; }

    /// <summary>Reads optional additive v3 data; old measurements remain usable but cannot qualify native parenting.</summary>
    internal static BlendDirectRigNativeRest? Read(JsonElement skin, int count, CancellationToken token)
    {
        if (!skin.TryGetProperty("nativeParenting", out var native))
        {
            return null;
        }
        if (native.GetProperty("version").GetInt32() != 1 ||
            native.GetProperty("profile").GetString() != "FULL_LOCAL_UNCONNECTED" ||
            native.GetProperty("localMatrices").GetArrayLength() != count ||
            native.GetProperty("lengths").GetArrayLength() != count)
        {
            throw new InvalidDataException("Native direct bone operands have an unsupported profile or palette.");
        }
        var locals = new Matrix4x4[count];
        var lengths = new float[count];
        var matrixRows = native.GetProperty("localMatrices").EnumerateArray();
        var lengthRows = native.GetProperty("lengths").EnumerateArray();
        for (var joint = 0; joint < count; joint++)
        {
            token.ThrowIfCancellationRequested();
            matrixRows.MoveNext();
            lengthRows.MoveNext();
            locals[joint] = BlendDirectRigRest.ReadMatrix(matrixRows.Current);
            lengths[joint] = BlendDirectRigRest.ReadSingle(lengthRows.Current);
        }
        return new BlendDirectRigNativeRest(locals, lengths);
    }
}
