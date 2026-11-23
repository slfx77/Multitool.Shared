namespace Slfx77.Multitool.Core.Models;

/// <summary>Retains face draw mode independently of optional stencil-test state.</summary>
public sealed class SceneStencilState
{
    /// <summary>Creates immutable face-selection and stencil state without inferring double-sided material behavior.</summary>
    /// <param name="drawMode">The retained projected face winding selection.</param>
    /// <param name="test">Explicit enabled or disabled stencil state, or null when no test state is declared.</param>
    /// <exception cref="ArgumentOutOfRangeException">The draw mode is undefined.</exception>
    public SceneStencilState(SceneStencilDrawMode drawMode, SceneStencilTest? test = null)
    {
        if (!Enum.IsDefined(drawMode))
        {
            throw new ArgumentOutOfRangeException(nameof(drawMode));
        }

        DrawMode = drawMode;
        Test = test;
    }

    /// <summary>The retained projected face winding selection.</summary>
    public SceneStencilDrawMode DrawMode { get; }

    /// <summary>Explicit enabled or disabled test state, or null when no test state is declared.</summary>
    public SceneStencilTest? Test { get; }
}
