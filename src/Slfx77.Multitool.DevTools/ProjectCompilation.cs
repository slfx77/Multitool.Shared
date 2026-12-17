using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Slfx77.Multitool.DevTools;

/// <summary>Owns a single captured project/framework source compilation before or after source-reference linking.</summary>
/// <param name="Project">Evaluated source, framework and dependency inputs.</param>
/// <param name="Path">Repository-relative project report path.</param>
/// <param name="Id">Stable project/framework graph identity.</param>
/// <param name="Trees">Authored trees included in method coverage; generated support trees remain compilation-only.</param>
/// <param name="FileHashes">Raw-byte hashes captured from the same reads that produced the authored trees.</param>
/// <param name="Compilation">Immutable in-memory compilation; no assembly emission or project build occurs.</param>
internal sealed record ProjectCompilation(
    EvaluatedProject Project,
    string Path,
    string Id,
    IReadOnlyList<SyntaxTree> Trees,
    IReadOnlyDictionary<string, string> FileHashes,
    CSharpCompilation Compilation);
