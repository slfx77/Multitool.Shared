using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Reads the fixture's default units back for manifest comparisons.</summary>
internal static class BlendPackageManifestTestExtensions
{
    /// <summary>The document's declared units, which the fixtures always supply.</summary>
    internal static SceneUnits NifDefaultUnits(this ModelDocument document)
    {
        return document.Units!;
    }
}
