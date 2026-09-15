using Slfx77.Multitool.Core.Documents;

namespace Slfx77.Multitool.Core.Models;

/// <summary>An immutable scene warning with an invariant machine code and independently localized display text.</summary>
public sealed class SceneDiagnostic
{
    /// <summary>Retains an explicit warning without changing scene admission or substituting rendering behavior.</summary>
    /// <param name="code">A nonblank adapter-defined machine identifier, retained exactly.</param>
    /// <param name="message">An immutable raw or localized message using the shared document-text contract.</param>
    /// <exception cref="ArgumentException">The code is blank.</exception>
    /// <exception cref="ArgumentNullException">The message is null.</exception>
    public SceneDiagnostic(string code, DocumentText message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentNullException.ThrowIfNull(message);
        Code = code;
        Message = message;
    }

    /// <summary>Gets the invariant warning identifier, unaffected by display-language changes.</summary>
    public string Code { get; }

    /// <summary>Gets the immutable display expression; source strings remain raw unless explicitly marked as resources.</summary>
    public DocumentText Message { get; }
}
