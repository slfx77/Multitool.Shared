using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Processing.Tools;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Creates writers bound to an isolated settings store and a deterministic, Blender-free search.</summary>
/// <remarks>
///     Uses the writer's internal <c>SearchOptions</c> init seam (visible through the project's InternalsVisibleTo):
///     its <c>SearchPath</c>, <c>PathVariable</c> and <c>KnownInstallDirectories</c> replace the defaults, and the bag's
///     <c>blender</c> key still becomes <c>ExplicitPath</c> on top of them.
/// </remarks>
internal static class BlendTestWriter
{
    /// <summary>A search that consults neither PATH nor any known installation directory.</summary>
    internal static readonly ExternalToolSearchOptions NoDiscovery = new()
        { SearchPath = false, KnownInstallDirectories = [] };

    /// <summary>Creates a writer over the tree's isolated store.</summary>
    /// <param name="tree">The owning temporary tree.</param>
    /// <param name="search">Optional search defaults; discovery is disabled by default.</param>
    /// <returns>A writer that never reads the developer's shared store.</returns>
    internal static ModelBlendWriter Create(BlendTestTree tree, ExternalToolSearchOptions? search = null)
    {
        return new ModelBlendWriter(tree.Settings) { SearchOptions = search ?? NoDiscovery };
    }

    /// <summary>Creates conversion options for the blend format.</summary>
    /// <param name="scale">The meters-relative output multiplier.</param>
    /// <param name="overwrite">Whether outputs may replace files.</param>
    /// <param name="layers">The layer policy, default-on when null.</param>
    /// <param name="bag">The writer option bag.</param>
    /// <returns>Immutable options selecting the blend writer.</returns>
    internal static ModelConvertOptions Options(double scale = 1, bool overwrite = false,
        ModelLayerSelection? layers = null, IReadOnlyDictionary<string, string>? bag = null)
    {
        return new ModelConvertOptions("blend", scale, overwrite, layers, bag);
    }

    /// <summary>Runs preflight with an empty bag and no discovery, which yields the null-executable environment.</summary>
    /// <param name="writer">The writer under test.</param>
    /// <returns>An environment whose ExecutablePath is null.</returns>
    internal static async Task<ModelWriterEnvironment> NullEnvironmentAsync(ModelBlendWriter writer)
    {
        var environment = await writer.PreflightAsync(new Dictionary<string, string>(StringComparer.Ordinal),
            TestContext.Current.CancellationToken);
        Assert.Equal("blend", environment.Format);
        Assert.Null(environment.ExecutablePath);
        return environment;
    }

    /// <summary>Plans a document against the null-executable environment.</summary>
    /// <param name="tree">The owning temporary tree.</param>
    /// <param name="document">The synthetic document.</param>
    /// <param name="options">Optional conversion options.</param>
    /// <returns>The writer's plan.</returns>
    internal static async Task<ModelWritePlan> PlanAsync(BlendTestTree tree, ModelDocument document,
        ModelConvertOptions? options = null)
    {
        var writer = Create(tree);
        var environment = await NullEnvironmentAsync(writer);
        return writer.Plan(document, environment, options ?? Options(), TestContext.Current.CancellationToken);
    }
}
