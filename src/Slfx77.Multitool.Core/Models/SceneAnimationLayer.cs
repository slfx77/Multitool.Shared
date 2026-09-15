namespace Slfx77.Multitool.Core.Models;

/// <summary>One independently timed source clip contributing normal, nonadditive animation weight.</summary>
/// <param name="ClipIndex">The exact source animation index; repeated indices can sample different times.</param>
/// <param name="TimeSeconds">Finite nonnegative clip-local time, with no implicit looping or clamping.</param>
/// <param name="Weight">Finite nonnegative weight; zero retains identity but contributes no channels.</param>
public readonly record struct SceneAnimationLayer(int ClipIndex, float TimeSeconds, float Weight = 1);
