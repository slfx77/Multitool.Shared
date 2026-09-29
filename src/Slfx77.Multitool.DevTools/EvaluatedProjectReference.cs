namespace Slfx77.Multitool.DevTools;

/// <summary>Retains evaluated source-reference choices without executing framework negotiation targets.</summary>
/// <param name="Path">Absolute referenced project path.</param>
/// <param name="Framework">Explicit framework override, if evaluated metadata specifies one.</param>
/// <param name="ReferenceOutputAssembly">Whether the reference contributes a compile-time assembly.</param>
/// <param name="Aliases">Evaluated assembly aliases; empty means the ordinary global alias.</param>
/// <param name="UnsupportedMetadata">Metadata whose configuration effects cannot be reproduced by this bounded evaluator.</param>
internal sealed record EvaluatedProjectReference(
    string Path,
    string? Framework,
    bool ReferenceOutputAssembly,
    string[] Aliases,
    string? UnsupportedMetadata);
