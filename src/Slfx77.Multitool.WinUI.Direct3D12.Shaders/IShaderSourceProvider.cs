namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>Supplies application shader text without requiring an application assembly or global resource registry.</summary>
/// <remarks>
///     Implementations define path and case rules and keep returned sources stable during a compilation.
///     Concurrent compilation requires a thread-safe provider. The compiler never disposes the provider.
/// </remarks>
public interface IShaderSourceProvider
{
    /// <summary>Resolves a root shader or an include relative to a canonical parent name.</summary>
    /// <param name="name">Requested shader name or the exact include directive operand.</param>
    /// <param name="includingSource">Canonical name of the including source, or null for a root request.</param>
    /// <returns>Source text and its canonical name for nested include resolution.</returns>
    /// <exception cref="FileNotFoundException">The caller cannot resolve the requested source.</exception>
    ShaderSource Load(string name, string? includingSource);
}
