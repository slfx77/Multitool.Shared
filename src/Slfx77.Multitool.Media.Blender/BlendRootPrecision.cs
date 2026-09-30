// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Declares the output-root precision envelope that the importer verifies on the actual evaluated static root.</summary>
internal static class BlendRootPrecision
{
    /// <summary>Maximum component error divided by max(1, the stored root magnitude); identity requires exact preservation.</summary>
    internal const double MaximumNormalizedError = 1e-6;

    /// <summary>Builds a conditional evaluated-root enclosure without pretending Float32 manifest bits are native object TRS.</summary>
    /// <param name="document">The source units and up-axis declarations.</param>
    /// <param name="optionScale">The positive conversion scale.</param>
    /// <returns>A hierarchy output context; the importer must verify its component allowance before saving.</returns>
    /// <remarks>
    /// The ideal comparison here is the stored output matrix in the package. Precision of that matrix against requested
    /// real units/basis is separate. Blender decomposes this static matrix through object TRS; its evaluated result is
    /// checked component by component, rather than assuming an unverified decomposition error formula. This is a full
    /// static-value check, not a sampling certificate for animation. Later user edits are outside the saved-output claim.
    /// </remarks>
    internal static SceneHierarchyOutputTransform Context(ModelDocument document, double optionScale)
    {
        var root = BlenderPackageRootManifest.FromDocument(document, optionScale);
        var ideal = new SceneClockInterval[16];
        var actual = new SceneClockInterval[16];
        var errors = new double[16];
        var identity = true;
        double magnitude = 1;
        for (var index = 0; index < 16; index++)
        {
            var value = root.Matrix[index];
            if (!float.IsFinite(value)) throw new NotSupportedException("The Blender output root is not finite.");
#pragma warning disable S1244 // Identity is an exact structural matrix; approximate comparison would omit a real conversion error.
            identity &= value.Equals(index % 5 == 0 ? 1f : 0f);
#pragma warning restore S1244
            magnitude = Math.Max(magnitude, Math.Abs((double)value));
        }
        var allowance = identity ? 0 : Math.BitIncrement(magnitude * MaximumNormalizedError);
        for (var index = 0; index < 16; index++)
        {
            var value = root.Matrix[index];
            ideal[index] = SceneClockInterval.Exact(value);
            errors[index] = (index & 3) == 3 ? 0 : allowance;
            actual[index] = errors[index] <= 0 ? ideal[index] : SceneClockInterval.Around(value, errors[index]);
        }
        return new SceneHierarchyOutputTransform(new SceneAffineMatrixEnvelope(ideal),
            new SceneAffineMatrixEnvelope(actual), errors);
    }
}
