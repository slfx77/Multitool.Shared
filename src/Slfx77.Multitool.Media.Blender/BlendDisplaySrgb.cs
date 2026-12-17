// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender;

/// <summary>The piecewise sRGB curves and the Standard view transform the display-space blend fits are judged with.</summary>
/// <remarks>
///     The curves mirror <c>_srgb_encode_value</c> and <c>_srgb_decode_value</c> in <c>Python/import_model.py</c>
///     (and the <c>mt_srgb_encode</c> / <c>mt_srgb_decode</c> Math-node chains the importer draws): both clamp negative
///     input
///     at zero and neither clamps above one. The importer sets Blender's Standard view, which shows the encoded value
///     clipped to [0, 1].
/// </remarks>
internal static class BlendDisplaySrgb
{
    /// <summary>
    ///     Linear to sRGB-encoded: <c>x &lt; 0.0031308 ? 12.92 x : 1.055 x^(1/2.4) - 0.055</c>, negative input clamped at
    ///     zero.
    /// </summary>
    /// <param name="linear">A scene-linear value.</param>
    /// <returns>The encoded value, unclamped above.</returns>
    public static double Encode(double linear)
    {
        var x = Math.Max(linear, 0);
        return x < 0.0031308 ? 12.92 * x : 1.055 * Math.Pow(x, 1 / 2.4) - 0.055;
    }

    /// <summary>
    ///     sRGB-encoded to linear: <c>x &lt; 0.04045 ? x / 12.92 : ((x + 0.055) / 1.055)^2.4</c>, negative input clamped
    ///     at zero.
    /// </summary>
    /// <param name="encoded">A display-encoded value.</param>
    /// <returns>The scene-linear value, unclamped above.</returns>
    public static double Decode(double encoded)
    {
        var x = Math.Max(encoded, 0);
        return x < 0.04045 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4);
    }

    /// <summary>What the Standard view shows for a scene-linear value: the encoded value clipped to [0, 1].</summary>
    /// <param name="linear">A scene-linear value.</param>
    /// <returns>The displayed value in [0, 1].</returns>
    public static double Display(double linear)
    {
        return Math.Clamp(Encode(linear), 0, 1);
    }
}
