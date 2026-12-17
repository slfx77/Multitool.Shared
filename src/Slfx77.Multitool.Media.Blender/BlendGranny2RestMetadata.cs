// SPDX-License-Identifier: 0BSD

using System.Text;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Retains original raw rest declarations independently of the matrix selected for native execution.</summary>
internal static class BlendGranny2RestMetadata
{
    /// <summary>Encodes one fixed-size source frame without normalization, decomposition or Float32 number conversion.</summary>
    /// <param name="frame">Original flags, precision and sixteen finite component encodings.</param>
    /// <param name="token">Cancels before encoding and before returning the complete source metadata.</param>
    /// <returns>A source-only object under one KiB, with signed-zero and quaternion amplitude bits unchanged.</returns>
    /// <exception cref="InvalidDataException">The original frame or fixed metadata extent is invalid.</exception>
    internal static string Create(SceneGranny2Frame frame, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if ((int)frame.Components is < 0 or > 7 || !Enum.IsDefined(frame.Precision))
        {
            throw new InvalidDataException(
                "Raw Granny 2 rest metadata requires original component flags and precision.");
        }

        var p = frame.Transform.Translation;
        var q = frame.Transform.Rotation;
        var s = frame.Transform.ScaleShear;
        ReadOnlySpan<float> values =
        [
            p.X, p.Y, p.Z, q.X, q.Y, q.Z, q.W,
            s.M11, s.M12, s.M13, s.M21, s.M22, s.M23, s.M31, s.M32, s.M33
        ];
        using var stream = new MemoryStream(512);
        using var writer = new Utf8JsonWriter(stream);
        writer.WriteStartObject();
        writer.WriteNumber("version", 1);
        writer.WriteString("policy", "GRANNY2_2_4_0_10_NATIVE_FRAME");
        writer.WriteString("execution", "sourceMetadataOnly");
        writer.WriteString("matrixConvention", "RowVector");
        writer.WriteString("scalarEncoding", "Float32Int32Bits");
        writer.WriteNumber("components", (int)frame.Components);
        writer.WriteString("precision", frame.Precision.ToString());
        writer.WriteStartArray("frameBits");
        foreach (var value in values)
        {
            token.ThrowIfCancellationRequested();
            if (!float.IsFinite(value))
            {
                throw new InvalidDataException("Raw Granny 2 rest components must be finite.");
            }

            writer.WriteNumberValue(BitConverter.SingleToInt32Bits(value));
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
        writer.Flush();
        if (stream.Length > 1024)
        {
            throw new InvalidDataException("Raw Granny 2 rest metadata exceeds its fixed one KiB extent.");
        }

        token.ThrowIfCancellationRequested();
        return Encoding.UTF8.GetString(stream.GetBuffer(), 0, (int)stream.Length);
    }
}
