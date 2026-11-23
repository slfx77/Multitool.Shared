// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>Checks material display recipes against the fidelity rows carried in a Blender package.</summary>
internal static class BlenderPackageDisplayValidation
{
    /// <summary>
    ///     Checks (or derives) one display recipe per material against the document and the report's rows.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="fidelity">The report.</param>
    /// <param name="displayBlends">
    ///     The supplied recipes, whose rows the report must carry, or null to derive them (then a
    ///     material the report carries no row for is checked by its recipe alone).
    /// </param>
    /// <returns>The validated recipes in material order.</returns>
    /// <exception cref="ArgumentException">A count, recipe or row does not match.</exception>
    internal static BlendDisplayRecipe?[] Validate(ModelDocument document, ModelFidelityReport fidelity,
        IEnumerable<BlendDisplayRecipe?>? displayBlends)
    {
        var compiled = document.Materials.Select(static material =>
            material.RenderState?.Blend is { Enabled: true } blend
                ? BlendGraphCompiler.Compile(blend)
                : null).ToArray();
        var expected = compiled.Select(static recipe => recipe?.Display).ToArray();
        var displays = displayBlends?.ToArray() ?? expected;
        if (displays.Length != document.Materials.Count)
        {
            throw new ArgumentException("One optional display recipe is required per material.", nameof(displayBlends));
        }

        var materialRows = fidelity.Rows.Where(static row => row.Target.Kind == SceneElementKind.Material)
            .ToLookup(static row => row.Target.Index.GetValueOrDefault(-1));
        for (var index = 0; index < displays.Length; index++)
        {
            var display = displays[index];
            if (!Equals(display, expected[index]))
            {
                throw new ArgumentException("A display recipe does not match its material's blend state.",
                    nameof(displayBlends));
            }

            var rows = materialRows[index].ToArray();
            // the hand-built-report exemption belongs to the derived path only: supplied recipes are the plan's, and the
            // plan's report carries their rows
            if (display is null || (displayBlends is null && rows.Length == 0))
            {
                continue;
            }

            var material = document.Materials[index];
            ValidateDisplayRows(compiled[index]!, !(material.Source?.Unlit ?? material.Unlit), rows,
                nameof(displayBlends));
        }

        return displays;
    }

    /// <summary>Requires the rows a display recipe implies among one material's rows.</summary>
    /// <param name="recipe">The material's compiled recipe, whose display recipe is not null.</param>
    /// <param name="litSurface">Whether the material is lit.</param>
    /// <param name="rows">
    ///     Every row the report carries for the material, possibly none (then the renderState/blend row
    ///     is missing).
    /// </param>
    /// <param name="parameterName">The request parameter the exception names.</param>
    /// <exception cref="ArgumentException">A required row is missing, disagrees with the recipe, or contradicts it.</exception>
    private static void ValidateDisplayRows(BlendMaterialRecipe recipe, bool litSurface, ModelFidelityRow[] rows,
        string parameterName)
    {
        var display = recipe.Display!;
        var blendRows = rows.Where(static row => row.FeatureId == "renderState/blend").ToArray();
        if (blendRows is not [var blendRow] || blendRow.ReasonCode != display.ReasonCode ||
            blendRow.Outcome != display.Outcome ||
            blendRow.Bounds?.ObservedError != display.Bound)
        {
            throw new ArgumentException(
                "A display recipe requires exactly one planned renderState/blend row that agrees with it.",
                parameterName);
        }

        var lighting = rows.Where(static row => row.FeatureId == "renderState/blend/lighting").ToArray();
        if (!litSurface)
        {
            if (lighting.Length != 0)
            {
                throw new ArgumentException("An unlit surface carries no renderState/blend/lighting row.",
                    parameterName);
            }

            return;
        }

        var litRows = lighting.Where(static row => row.ReasonCode == BlendReasonCodes.BlendDisplayLit).ToArray();
        if (display.Lit is { Bound: not 0 } lit)
        {
            if (lighting is not [var litRow] || litRows.Length != 1 || litRow.Bounds?.ObservedError != lit.Bound)
            {
                throw new ArgumentException(
                    "A lit surface's lit curve requires exactly one planned blend-display-lit row with its bound.",
                    parameterName);
            }

            return;
        }

        if (litRows.Length != 0)
        {
            throw new ArgumentException("A blend-display-lit row requires a lit curve with a nonzero bound.",
                parameterName);
        }

        if (display.Lit is not null)
        {
            if (lighting.Length != 0)
            {
                throw new ArgumentException(
                    "An exact lit curve draws the lit closure, so no lighting row (blend-lit-fallback "
                    + "included) may stand beside it.", parameterName);
            }

            return;
        }

        // no lit route: the admission reports lost lighting unless the source term vanishes and the transmission does not
        // read the source color (BlendMaterialFidelity.AddBlendLightingRow)
        var lost = recipe.Emission.Take(3).Any(static term => term != BlendGraphTerm.Zero)
                   || recipe.Transmission.Take(3).Any(BlendDisplayApproximation.ReadsSourceColor);
        if (lost ? lighting is not [{ ReasonCode: BlendReasonCodes.BlendLitFallback }] : lighting.Length != 0)
        {
            throw new ArgumentException(
                "A lit surface without a lit route requires exactly the blend-lit-fallback row its terms imply.",
                parameterName);
        }
    }
}
