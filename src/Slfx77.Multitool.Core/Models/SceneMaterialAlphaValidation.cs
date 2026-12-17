// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Checks the declared alpha members beside the portable alpha mode and cutoff.</summary>
/// <remarks>
///     A blend cutoff belongs to Blend, Additive and Subtractive materials and an exact mask edge to Mask materials; both
///     default to today's behavior and neither is inferred from source render state. Time and space are constant.
/// </remarks>
internal static class SceneMaterialAlphaValidation
{
    /// <summary>Finds the first invalid declared alpha member.</summary>
    /// <param name="material">The material being validated.</param>
    /// <returns>The failure message, or null when the declarations are valid.</returns>
    internal static string? Problem(SceneMaterial material)
    {
        ArgumentNullException.ThrowIfNull(material);
        if (material.BlendAlphaCutoff is { } cutoff)
        {
            if (material.AlphaMode is not (SceneAlphaMode.Blend or SceneAlphaMode.Additive or SceneAlphaMode.Subtractive))
            {
                return
                    "A blend alpha cutoff requires a Blend, Additive or Subtractive material; Opaque and Mask use the alpha cutoff.";
            }

            if (!float.IsFinite(cutoff) || cutoff is < 0 or > 1)
            {
                return "A blend alpha cutoff must be finite and within [0,1].";
            }
        }

        if (!Enum.IsDefined(material.MaskEdge))
        {
            return "Unknown mask edge.";
        }

        return material.MaskEdge != SceneMaskEdge.Smoothed && material.AlphaMode != SceneAlphaMode.Mask
            ? "An exact mask edge requires a Mask material."
            : null;
    }
}
