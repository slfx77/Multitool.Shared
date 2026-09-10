namespace Slfx77.Multitool.Core.Models;

/// <summary>Supported morph interpolation; native next-key and cubic semantics require a later adapter.</summary>
public enum SceneInterpolation
{
    /// <summary>Interpolate neighboring weights linearly.</summary>
    Linear,

    /// <summary>Retain the previous key's weights until the next key.</summary>
    Step
}
