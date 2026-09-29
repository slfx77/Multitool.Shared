using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>An unskinned vertex; source order and coincident vertices remain significant.</summary>
/// <param name="Position">Position in the document's declared coordinate domain.</param>
/// <param name="Normal">A finite direction; legacy consumers require a prepared unit normal.</param>
/// <param name="Color">
///     Finite RGBA color. Legacy consumers require linear values in [0,1]; exact source
///     color-space declarations and typed raw streams remain separate until explicit lowering.
/// </param>
/// <param name="TexCoord">The first texture-coordinate set.</param>
public readonly record struct SceneVertex(Vector3 Position, Vector3 Normal, Vector4 Color, Vector2 TexCoord);
