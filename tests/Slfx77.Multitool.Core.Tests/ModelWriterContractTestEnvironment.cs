using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Retains fixture preflight evidence without resolving or starting an executable.</summary>
internal sealed class ModelWriterContractTestEnvironment : ModelWriterEnvironment
{
    /// <summary>Copies the exact fixture writer settings through the production environment contract.</summary>
    /// <param name="format">The declared writer format.</param>
    /// <param name="options">The borrowed settings.</param>
    /// <param name="requiresExecutable">Whether the fixture requires an external tool for writing.</param>
    /// <param name="executablePath">An already resolved path, or null when no tool was located.</param>
    internal ModelWriterContractTestEnvironment(string format = "glb",
        IReadOnlyDictionary<string, string>? options = null,
        bool requiresExecutable = false, string? executablePath = null)
        : base(format, options, executablePath, requiresExecutable: requiresExecutable)
    {
    }
}
