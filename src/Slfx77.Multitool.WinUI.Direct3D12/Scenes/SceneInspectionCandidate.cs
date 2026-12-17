namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>
///     One conservatively admitted original node with its contiguous primitive range and existing inside-origin
///     priority.
/// </summary>
/// <param name="TargetIndex">Occurrence index in the stable inspection domain.</param>
/// <param name="NodeIndex">Original source node, independent of mesh reuse or display label.</param>
/// <param name="FirstInstance">First original posed primitive instance for this node.</param>
/// <param name="InstanceCount">Complete contiguous primitive count for this node.</param>
/// <param name="EnclosesOrigin">Whether current placed bounds contain the inspection ray origin.</param>
internal readonly record struct SceneInspectionCandidate(
    int TargetIndex,
    int NodeIndex,
    int FirstInstance,
    int InstanceCount,
    bool EnclosesOrigin);
