using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>A normalized, unskinned vertex; source order and coincident vertices remain significant.</summary>
/// <param name="Position">Position in adapter-normalized model space.</param>
/// <param name="Normal">Authored unit normal in the same space, prepared by the adapter.</param>
/// <param name="Color">Linear RGBA vertex color.</param>
/// <param name="TexCoord">The first texture-coordinate set.</param>
public readonly record struct SceneVertex(Vector3 Position, Vector3 Normal, Vector4 Color, Vector2 TexCoord);
