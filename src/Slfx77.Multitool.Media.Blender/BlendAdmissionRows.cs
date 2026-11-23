// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Constructs admission rows and formats bounded invariant report text consistently across feature classifiers.</summary>
internal static class BlendAdmissionRows
{
    private const int ClipLength = 512;

    /// <summary>
    ///     Constructs a fidelity row from the supplied element identity, feature, outcome, reason, text and optional
    ///     bound.
    /// </summary>
    internal static ModelFidelityRow Row(SceneElementRef target, string featureId, ModelFidelityOutcome outcome,
        string reasonCode,
        string description, ModelFidelityBounds? bounds = null)
    {
        return new ModelFidelityRow(target, featureId, outcome, reasonCode, description, bounds);
    }

    /// <summary>Formats an interpolated report description with the invariant culture.</summary>
    internal static string F(FormattableString text)
    {
        return FormattableString.Invariant(text);
    }

    /// <summary>Limits a report excerpt to its first 512 UTF-16 code units, adding an ellipsis only when truncated.</summary>
    internal static string Clip(string text)
    {
        return text.Length <= ClipLength ? text : text[..ClipLength] + "...";
    }
}
