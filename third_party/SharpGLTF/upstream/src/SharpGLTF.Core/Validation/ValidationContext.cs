using System.Runtime.InteropServices;
using SharpGLTF.Schema2;
using TARGET = SharpGLTF.IO.JsonSerializable;

namespace SharpGLTF.Validation;

/// <summary>
///     Utility class used in the process of model validation.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly partial struct ValidationContext
{
    #region constructor

    public ValidationContext(ValidationResult result)
    {
        Guard.NotNull(result, nameof(result));
        Root = result.Root;
        _Mode = result.Mode;
        _Current = null;
    }

    internal ValidationContext(ValidationContext context, TARGET target)
    {
        Root = context.Root;
        _Mode = context._Mode;
        _Current = target;
    }

    #endregion

    #region data

    private readonly ValidationMode _Mode;

    #endregion

    #region properties

    public ModelRoot Root { get; }

    public bool TryFix => _Mode == ValidationMode.TryFix;

    #endregion

    #region API

    public ValidationContext GetContext(TARGET target)
    {
        return new ValidationContext(this, target);
    }

    #endregion
}
