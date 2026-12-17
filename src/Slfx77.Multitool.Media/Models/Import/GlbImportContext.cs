using System.Text.Json;
using SharpGLTF.Schema2;

namespace Slfx77.Multitool.Media.Models.Import;

/// <summary>Borrows the validated source graph while constructing one owned normalized document.</summary>
internal sealed class GlbImportContext
{
    /// <summary>Retains parsing state only for the duration of the synchronous import.</summary>
    internal GlbImportContext(ModelRoot model, JsonElement root, SceneGlbImportLimits limits,
        GlbImportBudget budget, CancellationToken cancellationToken)
    {
        Model = model;
        Root = root;
        Limits = limits;
        Budget = budget;
        CancellationToken = cancellationToken;
    }

    internal ModelRoot Model { get; }
    internal JsonElement Root { get; }
    internal SceneGlbImportLimits Limits { get; }
    internal GlbImportBudget Budget { get; }
    internal CancellationToken CancellationToken { get; }

    /// <summary>Checks cancellation at a bounded interval in tight scalar and vector loops.</summary>
    internal void Check(int index = 0)
    {
        if ((index & 1023) == 0)
        {
            CancellationToken.ThrowIfCancellationRequested();
        }
    }
}
