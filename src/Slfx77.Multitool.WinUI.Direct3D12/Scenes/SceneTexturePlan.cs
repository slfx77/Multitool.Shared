namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Allocations for one source identity's color and data views.</summary>
/// <param name="Primary">The shared resource, using the requested color chain or sole requested data chain.</param>
/// <param name="Data">A separate linear-data chain only when both interpretations require generated lower levels.</param>
/// <remarks>Single-level views continue sharing one resource. A nonmipped sampler cannot read a generated lower level.</remarks>
internal readonly record struct SceneTexturePlan(SceneTextureAllocation Primary, SceneTextureAllocation? Data);
