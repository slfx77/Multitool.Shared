// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;
using static Slfx77.Multitool.Media.Blender.Tests.BlendTestDocuments;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>
///     The package's display record (display-blend design 4.3): the writer decides, the importer draws, and the
///     request refuses a display recipe that disagrees with its material or with the plan's rows, or a report that lacks a
///     row its recipes imply.
/// </summary>
public sealed class BlendDisplayPackageTests
{
    private static readonly SceneBlendTerm SourceAlpha = Term(0, 1, SceneBlendInput.SourceAlpha);
    private static readonly SceneBlendTerm InverseSourceAlpha = Term(1, -1, SceneBlendInput.SourceAlpha);
    private static readonly SceneBlendTerm SourceColor = Term(0, 1, SceneBlendInput.SourceColor);
    private static readonly SceneBlendTerm One = Term(1, 0, SceneBlendInput.Zero);
    private static readonly SceneBlendTerm Zero = Term(0, 0, SceneBlendInput.Zero);
    private static readonly string[] FitProperties = ["kind", "x1", "x2", "tmax", "frac", "guard"];

    /// <summary>
    ///     An enabled affine blend carries its display record through the manifest's JSON: family, fit, bound and lit
    ///     curve with the tokens display_blend_math reads (the generic linear curve included); a disabled, a non-affine and a
    ///     portable-only material carry none.
    /// </summary>
    [Fact]
    public void ManifestCarriesTheDisplayRecord()
    {
        var over = LitBlended(Pair(SourceAlpha, InverseSourceAlpha, clamp: true));
        var additive = LitBlended(Pair(SourceAlpha, One, clamp: true));
        var disabled =
            Blended(new SceneBlendState(new SceneBlendEquation(One, Zero), new SceneBlendEquation(One, Zero), false));
        var nonAffine = Blended(Pair(One, One, SceneBlendOperation.Max));
        var portable = new SceneMaterial("portable", Vector4.One, alphaMode: SceneAlphaMode.Blend);
        var premultiplied = LitBlended(Pair(One, InverseSourceAlpha, clamp: true));
        var plan = Plan(Single(materials: [over, additive, disabled, nonAffine, portable, premultiplied]));
        var request = BlenderPackageRequest.FromPlan(plan, plan.Recipe.ImagePacking);
        var layout = BlenderPackageManifestBuilder.Build(request, TestContext.Current.CancellationToken);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(layout.Manifest,
            BlenderPackageJsonContext.Default.BlenderPackageManifest);
        var restored = JsonSerializer.Deserialize(bytes, BlenderPackageJsonContext.Default.BlenderPackageManifest)!;

        var display = restored.Materials[0].RenderState!.Blend!.Display!;
        Assert.Equal("over", display.Family);
        Assert.Equal(new BlenderPackageBlendDisplayFitManifest("anchored", 0.1004, 0.7991, null, 1.25, 0.6905, 0.0625),
            display.Fit);
        Assert.InRange(display.Bound * 255, 14.1854 - 0.01, 14.1854 + 0.01);
        Assert.Equal(new BlenderPackageBlendDisplayLitManifest("power", 1.5, null, null, null, null, null, null, null,
            null, null,
            display.Lit!.Bound), display.Lit);
        var additiveLit = restored.Materials[1].RenderState!.Blend!.Display!.Lit!;
        Assert.Equal("scaled-power", additiveLit.Form);
        Assert.Equal((1.44203, 1.86099, 2d, 8d, 0.56066, 1d), (additiveLit.S!.Value, additiveLit.P!.Value,
            additiveLit.Mmax!.Value,
            additiveLit.Tmax!.Value, additiveLit.Q!.Value, additiveLit.R!.Value));
        Assert.Null(restored.Materials[2].RenderState!.Blend!.Display);
        Assert.Null(restored.Materials[3].RenderState!.Blend!.Display);
        Assert.Null(restored.Materials[4].RenderState);
        var linear = restored.Materials[5].RenderState!.Blend!.Display!;
        Assert.Equal("other", linear.Family);
        Assert.Equal(
            new BlenderPackageBlendDisplayLitManifest("linear", 1, null, null, null, null, null, 1, 1, 0, -1,
                linear.Lit!.Bound),
            linear.Lit);
        Assert.InRange(linear.Lit.Bound * 255, 80.1618 - 1e-3, 80.1618 + 1e-3);

        var json = Encoding.UTF8.GetString(bytes);
        using var parsed = JsonDocument.Parse(bytes);
        var emitted = parsed.RootElement.GetProperty("materials")[0].GetProperty("renderState")
            .GetProperty("blend").GetProperty("display");
        Assert.Equal("over", emitted.GetProperty("family").GetString());
        var fit = emitted.GetProperty("fit");
        Assert.Equal(FitProperties, fit.EnumerateObject().Select(static property => property.Name));
        Assert.Equal("anchored", fit.GetProperty("kind").GetString());
        Assert.Equal((0.1004, 0.7991, 1.25, 0.6905, 0.0625),
            (fit.GetProperty("x1").GetDouble(), fit.GetProperty("x2").GetDouble(),
                fit.GetProperty("tmax").GetDouble(), fit.GetProperty("frac").GetDouble(),
                fit.GetProperty("guard").GetDouble()));
        Assert.Contains(
            "\"lit\":{\"form\":\"linear\",\"p\":1,\"m\":1,\"tau\":1,\"mAlpha\":0,\"tauAlpha\":-1,\"bound\":", json,
            StringComparison.Ordinal);
        Assert.Equal(
            plan.Fidelity.Rows.Single(row => row.Target.Index == 0 && row.FeatureId == "renderState/blend").Bounds!
                .ObservedError,
            display.Bound);
    }

    /// <summary>
    ///     Control, like the bind-projection guard: a request whose display recipe has X1 changed from the one its
    ///     material and row imply is rejected; the unchanged recipe is accepted.
    /// </summary>
    [Fact]
    public void ChangedDisplayRecipeIsRejected()
    {
        var plan = Plan(Single(materials: [Blended(Pair(SourceAlpha, InverseSourceAlpha, clamp: true))]));
        var recipe = plan.Recipe.Materials[0]!.Display!;
        _ = new BlenderPackageRequest(plan.Document, plan.Options, plan.Fidelity, plan.Recipe.ImagePacking, null,
            [recipe]);
        var changed = recipe with { Fit = recipe.Fit with { X1 = recipe.Fit.X1 + 0.05 } };
        var error = Assert.Throws<ArgumentException>(() =>
            new BlenderPackageRequest(plan.Document, plan.Options, plan.Fidelity, plan.Recipe.ImagePacking, null,
                [changed]));
        Assert.Equal("displayBlends", error.ParamName);
        Assert.Throws<ArgumentException>(() =>
            new BlenderPackageRequest(plan.Document, plan.Options, plan.Fidelity, plan.Recipe.ImagePacking, null,
                [null]));
    }

    /// <summary>
    ///     Control: a report whose renderState/blend row carries another bound than the recipe, or whose lit row
    ///     carries another lit bound, is rejected even when the recipes are derived from the document.
    /// </summary>
    [Fact]
    public void DisagreeingRowIsRejected()
    {
        var plan = Plan(Single(materials: [LitBlended(Pair(SourceAlpha, InverseSourceAlpha, clamp: true))]));
        foreach (var feature in new[] { "renderState/blend", "renderState/blend/lighting" })
        {
            var rows = plan.Fidelity.Rows.Select(row =>
                row.FeatureId == feature && row.Target.Kind == SceneElementKind.Material
                    ? new ModelFidelityRow(row.Target, row.FeatureId, row.Outcome, row.ReasonCode, row.Description,
                        BlendFidelityBounds.Color(row.Bounds!.ObservedError!.Value + 1d / 255))
                    : row).ToList();
            var report = new ModelFidelityReport(rows, TestContext.Current.CancellationToken);
            Assert.Throws<ArgumentException>(() =>
                new BlenderPackageRequest(plan.Document, plan.Options, report, plan.Recipe.ImagePacking));
        }

        _ = new BlenderPackageRequest(plan.Document, plan.Options, plan.Fidelity, plan.Recipe.ImagePacking);
    }

    /// <summary>
    ///     Review finding 5 (and review fixes 2, finding 3): a report that describes a material must carry the rows
    ///     its recipe implies, as bind projections require theirs. Each case removes, replaces or adds one row of an otherwise
    ///     planned report and is rejected (paramName displayBlends), through the public constructor (recipes derived) and
    ///     through the plan's recipes:
    ///     <list type="bullet">
    ///         <item>a display blend without its renderState/blend row;</item>
    ///         <item>a lit curve without its blend-display-lit row;</item>
    ///         <item>
    ///             a lit curve beside a blend-lit-fallback row in place of its lit row (the report would contradict the drawn
    ///             lit
    ///             route; a report holds one row per element and feature);
    ///         </item>
    ///         <item>
    ///             the exact lit curve (lit ONE/ZERO, replace) beside an added blend-lit-fallback row: the one case where a
    ///             fallback row truly stands beside a lit curve, rejected only by the exact-curve check;
    ///         </item>
    ///         <item>a lit surface that loses its lighting without its blend-lit-fallback row;</item>
    ///         <item>
    ///             a lit surface that loses nothing (lit ZERO/INV_SRC_ALPHA: the source term vanishes and the transmission
    ///             reads
    ///             only the source alpha) with an added blend-lit-fallback row, rejected only by the nothing-is-lost check;
    ///         </item>
    ///         <item>an unlit surface carrying a lighting row.</item>
    ///     </list>
    ///     Controls: every planned report is accepted, and so is a hand-built report that carries no row for the material
    ///     through the public constructor (the derived path; see
    ///     <see cref="PlanRecipesRequireTheirRowsEvenWhenAMaterialHasNone" /> for the supplied path).
    /// </summary>
    [Fact]
    public void ReportMustCarryTheRowsTheRecipesImply()
    {
        var token = TestContext.Current.CancellationToken;
        var litOver = Plan(Single(materials: [LitBlended(Pair(SourceAlpha, InverseSourceAlpha, clamp: true))]));
        var litLost = Plan(Single(materials: [LitBlended(Pair(SourceColor, One, clamp: true))]));
        var unlitOver = Plan(Single(materials: [Blended(Pair(SourceAlpha, InverseSourceAlpha, clamp: true))]));
        var litReplace = Plan(Single(materials: [LitBlended(Pair(One, Zero, clamp: true))]));
        var litNothingLost = Plan(Single(materials: [LitBlended(Pair(Zero, InverseSourceAlpha, clamp: true))]));
        foreach (var plan in new[] { litOver, litLost, unlitOver, litReplace, litNothingLost })
        {
            _ = new BlenderPackageRequest(plan.Document, plan.Options, plan.Fidelity, plan.Recipe.ImagePacking);
            _ = BlenderPackageRequest.FromPlan(plan, plan.Recipe.ImagePacking);
            _ = new BlenderPackageRequest(plan.Document, plan.Options, new ModelFidelityReport([], token),
                plan.Recipe.ImagePacking);
        }

        var lighting = litOver.Fidelity.Rows.Single(row => row.FeatureId == "renderState/blend/lighting");
        Assert.Equal(BlendReasonCodes.BlendDisplayLit, lighting.ReasonCode);
        var fallback = new ModelFidelityRow(lighting.Target, lighting.FeatureId, ModelFidelityOutcome.Degraded,
            BlendReasonCodes.BlendLitFallback,
            "lighting is lost");
        Rejected(litOver, rows => rows.Where(row => row.FeatureId != "renderState/blend"));
        Rejected(litOver, rows => rows.Where(row => row.FeatureId != "renderState/blend/lighting"));
        Rejected(litOver, rows => rows.Select(row => ReferenceEquals(row, lighting) ? fallback : row));
        Assert.Equal(BlendReasonCodes.BlendLitFallback,
            litLost.Fidelity.Rows.Single(row => row.FeatureId == "renderState/blend/lighting").ReasonCode);
        Rejected(litLost, rows => rows.Where(row => row.FeatureId != "renderState/blend/lighting"));
        var unlitBlend = unlitOver.Fidelity.Rows.Single(row => row.FeatureId == "renderState/blend");
        Rejected(unlitOver, rows => rows.Append(new ModelFidelityRow(unlitBlend.Target, "renderState/blend/lighting",
            ModelFidelityOutcome.Degraded, BlendReasonCodes.BlendDisplayLit, "lit",
            BlendFidelityBounds.Color(36.4189 / 255))));
        // review fixes 2, finding 3: the two branches no other case reaches, each with the plan's report accepted above
        foreach (var plan in new[] { litReplace, litNothingLost })
        {
            Assert.DoesNotContain(plan.Fidelity.Rows, row => row.FeatureId == "renderState/blend/lighting");
            var blendRow = plan.Fidelity.Rows.Single(row => row.FeatureId == "renderState/blend");
            Rejected(plan, rows => rows.Append(new ModelFidelityRow(blendRow.Target, "renderState/blend/lighting",
                ModelFidelityOutcome.Degraded, BlendReasonCodes.BlendLitFallback, "lighting is lost")));
        }

        Assert.Equal(0, litReplace.Recipe.Materials[0]!.Display!.Lit!.Bound);
        Assert.Null(litNothingLost.Recipe.Materials[0]!.Display!.Lit);
    }

    /// <summary>
    ///     Review fixes 2, finding 2: when the recipes are supplied (<c>FromPlan</c>, or the internal constructor with
    ///     the plan's recipes), the report must carry their rows even for a material it says nothing about. A lit
    ///     SRC_ALPHA/INV_SRC_ALPHA plan whose report drops every row of material 0 would otherwise draw the over fit and the
    ///     lit
    ///     curve with neither loss reported. Rejected with paramName displayBlends through both supplied paths. Control: the
    ///     public constructor, which derives the recipes, keeps accepting that hand-built report (the exemption belongs to the
    ///     derived path alone), and the plan's own report is accepted through <c>FromPlan</c>.
    /// </summary>
    [Fact]
    public void PlanRecipesRequireTheirRowsEvenWhenAMaterialHasNone()
    {
        var plan = Plan(Single(materials: [LitBlended(Pair(SourceAlpha, InverseSourceAlpha, clamp: true))]));
        Assert.Contains(plan.Fidelity.Rows,
            row => row.Target.Kind == SceneElementKind.Material && row.Target.Index == 0);
        var report = new ModelFidelityReport(plan.Fidelity.Rows
                .Where(row => row.Target.Kind != SceneElementKind.Material || row.Target.Index != 0).ToList(),
            TestContext.Current.CancellationToken);
        Assert.Equal("displayBlends", Assert.Throws<ArgumentException>(() =>
            BlenderPackageRequest.FromPlan(plan, plan.Recipe.ImagePacking, report)).ParamName);
        Assert.Equal("displayBlends", Assert.Throws<ArgumentException>(() =>
            new BlenderPackageRequest(plan.Document, plan.Options, report, plan.Recipe.ImagePacking, null,
                plan.Recipe.Materials.Select(static recipe => recipe?.Display))).ParamName);
        _ = new BlenderPackageRequest(plan.Document, plan.Options, report, plan.Recipe.ImagePacking);
        _ = BlenderPackageRequest.FromPlan(plan, plan.Recipe.ImagePacking);
    }

    /// <summary>Asserts a report edited from a plan's is rejected through both constructors.</summary>
    /// <param name="plan">The plan.</param>
    /// <param name="edit">The edit of the plan's rows.</param>
    private static void Rejected(BlendWritePlan plan,
        Func<IEnumerable<ModelFidelityRow>, IEnumerable<ModelFidelityRow>> edit)
    {
        var report = new ModelFidelityReport(edit(plan.Fidelity.Rows).ToList(), TestContext.Current.CancellationToken);
        Assert.Equal("displayBlends", Assert.Throws<ArgumentException>(() =>
            new BlenderPackageRequest(plan.Document, plan.Options, report, plan.Recipe.ImagePacking)).ParamName);
        Assert.Equal("displayBlends", Assert.Throws<ArgumentException>(() =>
            BlenderPackageRequest.FromPlan(plan, plan.Recipe.ImagePacking, report)).ParamName);
    }

    /// <summary>A lit material whose only declared state is the blend.</summary>
    /// <param name="blend">The blend.</param>
    /// <returns>The material.</returns>
    private static SceneMaterial LitBlended(SceneBlendState blend)
    {
        return new SceneMaterial("lit", Vector4.One, unlit: false) { RenderState = new SceneRenderState(blend) };
    }
}
