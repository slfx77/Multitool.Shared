using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Locates admission rows by exact element target and a feature-id fragment, reporting every candidate on a miss.</summary>
/// <remarks>
///     The plan fixes targets and reason codes but not every feature-id spelling, so rows are matched by an ordinal,
///     case-insensitive fragment; a mismatch lists the actual feature ids so the spelling can be aligned in one edit.
/// </remarks>
internal static class BlendFidelityRows
{
    /// <summary>The document-level target.</summary>
    internal static SceneElementRef Document => new(SceneElementKind.Document);

    /// <summary>A primitive target.</summary>
    internal static SceneElementRef Primitive(int mesh = 0, int primitive = 0)
    {
        return new SceneElementRef(SceneElementKind.Primitive, mesh, primitive);
    }

    /// <summary>A morph-target target.</summary>
    internal static SceneElementRef Morph(int target, int mesh = 0, int primitive = 0)
    {
        return new SceneElementRef(SceneElementKind.MorphTarget, mesh, primitive, target);
    }

    /// <summary>A material target.</summary>
    internal static SceneElementRef Material(int index = 0)
    {
        return new SceneElementRef(SceneElementKind.Material, index);
    }

    /// <summary>An image target.</summary>
    internal static SceneElementRef Image(int index = 0)
    {
        return new SceneElementRef(SceneElementKind.Image, index);
    }

    /// <summary>A node target.</summary>
    internal static SceneElementRef Node(int index = 0)
    {
        return new SceneElementRef(SceneElementKind.Node, index);
    }

    /// <summary>A skin target.</summary>
    internal static SceneElementRef Skin(int index = 0)
    {
        return new SceneElementRef(SceneElementKind.Skin, index);
    }

    /// <summary>An animation target.</summary>
    internal static SceneElementRef Animation(int index = 0)
    {
        return new SceneElementRef(SceneElementKind.Animation, index);
    }

    /// <summary>Every row of one target in plan order.</summary>
    internal static IReadOnlyList<ModelFidelityRow> Of(ModelWritePlan plan, SceneElementRef target)
    {
        return plan.Fidelity.Rows.Where(row => row.Target == target).ToList();
    }

    /// <summary>Every row of one target whose feature id contains the fragment.</summary>
    internal static IReadOnlyList<ModelFidelityRow> Matching(ModelWritePlan plan, SceneElementRef target,
        string featureFragment)
    {
        return Of(plan, target)
            .Where(row => row.FeatureId.Contains(featureFragment, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    /// <summary>Exactly one row of the target matches the fragment.</summary>
    internal static ModelFidelityRow Single(ModelWritePlan plan, SceneElementRef target, string featureFragment)
    {
        var rows = Matching(plan, target, featureFragment);
        Assert.True(rows.Count == 1,
            Describe($"expected exactly one '{featureFragment}' row", plan, target, rows.Count));
        return rows[0];
    }

    /// <summary>At least one row of the target matches the fragment, and every match has the outcome.</summary>
    internal static IReadOnlyList<ModelFidelityRow> AllMatching(ModelWritePlan plan, SceneElementRef target,
        string featureFragment, ModelFidelityOutcome outcome)
    {
        var rows = Matching(plan, target, featureFragment);
        Assert.True(rows.Count > 0, Describe($"expected at least one '{featureFragment}' row", plan, target, 0));
        Assert.All(rows, row => Assert.True(row.Outcome == outcome,
            $"Row '{row.FeatureId}' is {row.Outcome?.ToString() ?? "pending"} ({row.ReasonCode}), expected {outcome}."));
        return rows;
    }

    /// <summary>The single row carrying a reason code for one target.</summary>
    internal static ModelFidelityRow ByReason(ModelWritePlan plan, SceneElementRef target, string reasonCode)
    {
        var rows = Of(plan, target).Where(row => StringComparer.Ordinal.Equals(row.ReasonCode, reasonCode)).ToList();
        Assert.True(rows.Count == 1,
            Describe($"expected exactly one row with reason '{reasonCode}'", plan, target, rows.Count));
        return rows[0];
    }

    /// <summary>Asserts an established outcome and, when given, the reason code.</summary>
    internal static void Expect(ModelFidelityRow row, ModelFidelityOutcome outcome, string? reasonCode = null)
    {
        Assert.True(row.Outcome == outcome,
            $"Row '{row.FeatureId}' is {row.Outcome?.ToString() ?? "pending"} ({row.ReasonCode}), expected {outcome}.");
        if (reasonCode is not null)
        {
            Assert.Equal(reasonCode, row.ReasonCode);
        }
    }

    /// <summary>
    ///     Formats an assertion failure with the expected match, target identity, count and all fidelity rows for that
    ///     target.
    /// </summary>
    /// <param name="expectation">Expected match description.</param>
    /// <param name="plan">Plan supplying the target rows.</param>
    /// <param name="target">Element whose rows are included.</param>
    /// <param name="found">Actual number of matching rows.</param>
    private static string Describe(string expectation, ModelWritePlan plan, SceneElementRef target, int found)
    {
        return
            $"{expectation} for {target.Kind}/{target.Index}/{target.PrimitiveIndex}/{target.MorphTargetIndex}; found {found}. " +
            $"Rows on that target: [{string.Join(", ", Of(plan, target).Select(row => row.FeatureId + "=" + (row.Outcome?.ToString() ?? "pending") + ":" + row.ReasonCode))}]";
    }
}
