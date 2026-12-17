namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>One caller-owned immutable source text and its canonical name for diagnostics and relative includes.</summary>
/// <param name="Name">Canonical name understood by the caller's provider; not an implicit filesystem path.</param>
/// <param name="Text">Complete HLSL or include text retained for the duration of compilation.</param>
public sealed record ShaderSource(string Name, string Text);
