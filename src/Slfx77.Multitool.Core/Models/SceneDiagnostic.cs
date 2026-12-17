using System.Text.Json.Serialization;
using Slfx77.Multitool.Core.Documents;

namespace Slfx77.Multitool.Core.Models;

/// <summary>An immutable scene observation with an invariant code, localized text and explicit presentation severity.</summary>
public sealed class SceneDiagnostic
{
    /// <summary>Retains an explicit warning without changing scene admission or substituting rendering behavior.</summary>
    /// <param name="code">A nonblank adapter-defined machine identifier, retained exactly.</param>
    /// <param name="message">An immutable raw or localized message using the shared document-text contract.</param>
    /// <exception cref="ArgumentException">The code is blank.</exception>
    /// <exception cref="ArgumentNullException">The message is null.</exception>
    [JsonConstructor]
    public SceneDiagnostic(string code, DocumentText message)
        : this(code, message, SceneDiagnosticSeverity.Warning)
    {
    }

    /// <summary>Retains the adapter's explicit severity without inferring it from its code or message.</summary>
    /// <param name="code">A nonblank invariant adapter identifier, retained exactly.</param>
    /// <param name="message">An immutable raw or localized display expression.</param>
    /// <param name="severity">Information, an actual limitation, or an error; independent of renderer admission.</param>
    /// <exception cref="ArgumentException">The code is blank.</exception>
    /// <exception cref="ArgumentNullException">The message is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The severity is not defined.</exception>
    public SceneDiagnostic(string code, DocumentText message, SceneDiagnosticSeverity severity)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentNullException.ThrowIfNull(message);
        if (!Enum.IsDefined(severity))
        {
            throw new ArgumentOutOfRangeException(nameof(severity));
        }

        Code = code;
        Message = message;
        Severity = severity;
    }

    /// <summary>Gets the invariant warning identifier, unaffected by display-language changes.</summary>
    public string Code { get; }

    /// <summary>Gets the immutable display expression; source strings remain raw unless explicitly marked as resources.</summary>
    public DocumentText Message { get; }

    /// <summary>Gets explicit presentation severity without changing the existing Code/Message JSON shape.</summary>
    /// <remarks>Legacy two-argument producers remain warnings until their adapter explicitly classifies information.</remarks>
    [JsonIgnore]
    public SceneDiagnosticSeverity Severity { get; }
}
