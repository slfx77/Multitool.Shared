// SPDX-License-Identifier: 0BSD

using System.Collections.ObjectModel;
using System.Globalization;
using System.Numerics;
using System.Text;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Purely classifies every feature instance of a document for the Blender writer, one row per instance.</summary>
/// <remarks>
///     Admission never decodes pixels, reads files or starts Blender. Rows are keyed by exact element index
///     and an ordinal feature id; display names never participate in identity. Every Approximated row carries an
///     observed error established at plan time within its bound, as the shared row constructor requires.
/// </remarks>
internal static class BlendAdmission
{
    private const double IntegerMorphLimit = 1 << 24;
    private const int ClipLength = 512;

    /// <summary>
    ///     The shared sentence of every Degraded billboard row, matching its
    ///     <see cref="BlendFidelityBounds.BillboardOrientation" /> bound.
    /// </summary>
    private const string UnfacedCard =
        "The card does not reproduce the declared facing, so its orientation can be up to 180 degrees from a camera-facing card (the conservative worst case, stated as the bound); it is not visually lossless while the facing rule is missing or unsupported.";

    private static readonly SceneElementRef DocumentTarget = new(SceneElementKind.Document);

    /// <summary>Plans the document and returns the plan holding the same document, environment and options references.</summary>
    /// <param name="document">The structurally validated read-once document.</param>
    /// <param name="environment">The Blender preflight result; a null executable path does not block planning.</param>
    /// <param name="options">The immutable common options.</param>
    /// <param name="cancellationToken">Cancels traversal.</param>
    /// <returns>The plan with its fidelity report and typed recipe.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="InvalidDataException">The document needs more rows or text than the shared report accepts.</exception>
    /// <exception cref="NotSupportedException">
    ///     A source material still requires reader preparation or a new typed
    ///     animation collection has no implemented Blender conversion.
    /// </exception>
    public static BlendWritePlan Plan(ModelDocument document, BlendWriterEnvironment environment,
        ModelConvertOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(options);
        cancellationToken.ThrowIfCancellationRequested();
        SceneValidation.RequirePreparedMaterials(document, cancellationToken);
        var nativeLayout = BlendNativeAdmission.TryCreateLayout(document, cancellationToken);
        var preparation = new BlendGrannySrtPreparation();
        var nativeAnimation = nativeLayout is null
            ? RequireSupportedAnimation(document, cancellationToken, preparation)
            : BlendAnimationAdmission.ValidateForNativePreparation(document, nativeLayout, preparation,
                cancellationToken);

        var rows = new List<ModelFidelityRow>();
        var metersPerUnit = document.Units?.MetersPerUnit ?? 1;
        var rootScale = metersPerUnit * options.Scale;
        ComputeRoot(document, rootScale, out var rootMatrix, out var rootAxis, out var rootRadians);
        AddDocumentRows(document, options, rootScale, rootAxis, rootRadians, rows, cancellationToken);
        var packing = AddImageRows(document, rows, cancellationToken);
        AddSamplerRows(document, rows, cancellationToken);
        var materials = AddMaterialRows(document, options, packing, rows, cancellationToken);
        var lanes = BlendSkinLaneLowering.Create(document, cancellationToken);
        var laneEvidence = nativeLayout is null
            ? BlendSkinLaneDisplacement.Measure(document, lanes, nativeAnimation, options.Layers, cancellationToken)
            : new Dictionary<(int Mesh, int Primitive), SceneSkinLaneEvidence>();
        AddMeshRows(document, options.Scale, rootScale, lanes, laneEvidence, rows, cancellationToken);
        var bindProjections = nativeLayout is null
            ? AddSkinRows(document, options, rootScale, nativeAnimation, lanes, rows, cancellationToken)
            : BlendNativeFidelity.AddSkins(document, rows, cancellationToken);
        if (nativeLayout is null) AddAnimatedWeightRows(document, nativeAnimation, rows, cancellationToken);
        var linearTargets = SceneLinearRestFidelity.Targets(document, cancellationToken);
        AddNodeRows(document, nativeAnimation, options.Scale, rows, nativeLayout, linearTargets, cancellationToken);
        BlendCameraProjection.AddRows(document, rootScale, rows, cancellationToken);
        BlendReflectedFaceAdmission.AddRows(document, rows, rootMatrix, cancellationToken);
        rows.AddRange(SceneBillboardSourceScaleFidelity.CreateRows(document, cancellationToken));
        // The same shared rows the GLB writer reports: each target's object TRS is its written components.
        rows.AddRange(SceneLinearRestFidelity.CreateRows(SceneLinearRestFidelity.Measure(document, cancellationToken),
            document.Units is null ? null : rootScale, cancellationToken));
        AddAnimationRows(document, rows, preparation, nativeLayout, cancellationToken);
        if (nativeLayout is not null) BlendNativeFidelity.AddPhases(document, rows, cancellationToken);
        AddPaletteRows(document, rows, cancellationToken);

        if (rows.Count > ModelFidelityReport.MaximumRows)
            throw new InvalidDataException(FormattableString.Invariant(
                $"The Blender plan needs {rows.Count} fidelity rows, above the shared limit of {ModelFidelityReport.MaximumRows}."));
        ModelFidelityReport report;
        try
        {
            report = new ModelFidelityReport(rows, cancellationToken);
        }
        catch (ArgumentException error)
        {
            throw new InvalidDataException(
                "The Blender plan's fidelity rows exceed the shared report budget: " + error.Message, error);
        }

        var recipe = new BlendRecipe(rootMatrix, rootScale, rootAxis, rootRadians, packing, materials, bindProjections,
            preparation);
        return new BlendWritePlan(document, environment, options, report, recipe, nativeLayout, cancellationToken);
    }

    /// <summary>Returns an ordinary resolved report and refuses native work that requires write-time evidence.</summary>
    /// <param name="plan">The admitted plan.</param>
    /// <param name="environment">The exact environment the plan was made with.</param>
    /// <param name="cancellationToken">Cancels source material preparation checks before resolution.</param>
    /// <returns>The report whose rows keep their planned identities.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException">The environment is not the plan's environment.</exception>
    /// <exception cref="InvalidOperationException">The plan requires native evidence unavailable to pure resolution.</exception>
    /// <exception cref="NotSupportedException">
    ///     A source material still requires reader preparation or a new typed
    ///     animation collection has no implemented Blender conversion.
    /// </exception>
    public static ModelFidelityReport Resolve(BlendWritePlan plan, BlendWriterEnvironment environment,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(environment);
        if (!ReferenceEquals(plan.Environment, environment))
            throw new ArgumentException("The plan was admitted against a different preflight environment.",
                nameof(environment));
        SceneValidation.RequirePreparedMaterials(plan.Document, cancellationToken);
        if (plan.NativeLayout is not null)
            throw new InvalidOperationException(
                "Native Blender fidelity requires write-time measured static factors and complete geometry preparation. The pure resolver cannot launch Blender or create preparation files.");
        RequireSupportedAnimation(plan.Document, cancellationToken, plan.Recipe.GrannySrtPreparation);
        if (plan.Fidelity.PendingCount != 0)
            throw new InvalidOperationException(
                "The Blender plan carries pending rows, which this cut has no resolver for.");
        return plan.Fidelity;
    }

    /// <summary>Resolves a native write from its complete owned recipe without modifying the pending plan.</summary>
    /// <param name="plan">The exact source, environment and fixed feature identities selected during planning.</param>
    /// <param name="completedRecipe">Measured static owners and complete geometry under the unchanged plan cache.</param>
    /// <param name="cancellationToken">Cancels validation before returning the complete report.</param>
    /// <returns>The same report identities with only native pending rows replaced.</returns>
    internal static ModelFidelityReport Resolve(BlendWritePlan plan, BlendRecipe completedRecipe,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(completedRecipe);
        if (plan.NativeLayout is null) return Resolve(plan, plan.BlendEnvironment, cancellationToken);
        SceneValidation.RequirePreparedMaterials(plan.Document, cancellationToken);
        completedRecipe.RequireNativeSource(plan.Document, plan.Options.Scale, cancellationToken);
        BlendAnimationAdmission.Validate(plan.Document, cancellationToken, completedRecipe.GrannySrtPreparation,
            completedRecipe.NativeGeometryResult ??
            throw new InvalidOperationException("Native resolution requires complete geometry evidence."));
        return BlendNativeFidelity.Resolve(plan, completedRecipe, cancellationToken);
    }

    /// <summary>Admits complete native numeric clips and refuses unsupported typed collections before publication.</summary>
    /// <param name="document">The immutable source; unsupported legacy clips retain explicit dropped rows.</param>
    /// <param name="cancellationToken">Cancels numeric and metadata admission.</param>
    /// <param name="preparation">Optional bounded owner for successful source conversions.</param>
    /// <returns>Whether a complete native clip selects animated bind preparation.</returns>
    /// <exception cref="NotSupportedException">An animation cannot be represented within the native payload limits.</exception>
    internal static bool RequireSupportedAnimation(ModelDocument document, CancellationToken cancellationToken,
        BlendGrannySrtPreparation? preparation = null)
    {
        return BlendAnimationAdmission.Validate(document, cancellationToken, preparation);
    }

    /// <summary>Computes the root scale and the exact source-up-to-+Z rotation.</summary>
    private static void ComputeRoot(ModelDocument document, double scale, out Matrix4x4 matrix,
        out Vector3 axis, out double radians)
    {
        axis = Vector3.Zero;
        radians = 0;
        var rotation = Matrix4x4.Identity;
        if (document.SourceBasis?.Up is { } declared)
        {
            double ux = declared.X, uy = declared.Y, uz = declared.Z;
            var length = Math.Sqrt(ux * ux + uy * uy + uz * uz);
            ux /= length;
            uy /= length;
            uz /= length;
            var cx = uy;
            var cy = -ux;
            var sin = Math.Sqrt(cx * cx + cy * cy);
            if (sin < 1e-12)
            {
                if (uz < 0)
                {
                    axis = Vector3.UnitX;
                    radians = Math.PI;
                }
            }
            else
            {
                axis = new Vector3((float)(cx / sin), (float)(cy / sin), 0);
                radians = Math.Atan2(sin, uz);
            }

            rotation = radians == 0
                ? Matrix4x4.Identity
                : ExactCardinalRotation(declared) ?? Matrix4x4.CreateFromAxisAngle(axis, (float)radians);
        }

        matrix = Matrix4x4.CreateScale((float)scale) * rotation;
    }

    /// <summary>Returns the exact quarter- or half-turn matrix for a cardinal up direction, or null otherwise.</summary>
    private static Matrix4x4? ExactCardinalRotation(Vector3 up)
    {
        if (up.X == 0 && up.Z == 0 && up.Y > 0) return Rows(1, 0, 0, 0, 0, 1, 0, -1, 0);
        if (up.X == 0 && up.Z == 0 && up.Y < 0) return Rows(1, 0, 0, 0, 0, -1, 0, 1, 0);
        if (up.Y == 0 && up.Z == 0 && up.X > 0) return Rows(0, 0, 1, 0, 1, 0, -1, 0, 0);
        if (up.Y == 0 && up.Z == 0 && up.X < 0) return Rows(0, 0, -1, 0, 1, 0, 1, 0, 0);
        if (up.X == 0 && up.Y == 0 && up.Z < 0) return Rows(1, 0, 0, 0, -1, 0, 0, 0, -1);
        return null;
    }

    /// <summary>Builds a rotation from three exact rows in the row-vector convention.</summary>
    private static Matrix4x4 Rows(float m11, float m12, float m13, float m21, float m22, float m23,
        float m31, float m32, float m33)
    {
        return new Matrix4x4(m11, m12, m13, 0, m21, m22, m23, 0, m31, m32, m33, 0, 0, 0, 0, 1);
    }

    /// <summary>Appends document-wide lighting, units, basis, source-carrier and layer-set fidelity rows.</summary>
    /// <remarks>Reports the selected output scale and root rotation without changing the source document.</remarks>
    private static void AddDocumentRows(ModelDocument document, ModelConvertOptions options, double rootScale,
        Vector3 rootAxis, double rootRadians, List<ModelFidelityRow> rows, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (document.ReflectedFaces is { } reflected)
            rows.Add(Row(new SceneElementRef(SceneElementKind.Document), "reflectedFaces",
                ModelFidelityOutcome.Metadata,
                BlendReasonCodes.ReflectedFacesDeclaration,
                F(
                    $"The declared {reflected.Rule} rule ({reflected.Provenance}) is retained in mt_reflected_faces. Evidence excerpt: {Clip(reflected.Evidence ?? "(none)")}. The complete evidence is retained verbatim in the package. Visibility conversion is classified per node and primitive instance, separately from normal and shading behavior.")));
        var lit = 0;
        var lambert = 0;
        var specular = 0;
        foreach (var material in document.Materials)
        {
            // The exact source response is authoritative: SceneMaterial.FromSource lowers a Phong or Blinn-Phong
            // source to the portable metallic-roughness model, so reading the portable field would report it Exact.
            var source = material.Source;
            if (source?.Unlit ?? material.Unlit) continue;
            lit++;
            switch (source?.LightingModel ?? material.LightingModel)
            {
                case SceneLightingModel.Lambert: lambert++; break;
                case SceneLightingModel.Phong or SceneLightingModel.BlinnPhong: specular++; break;
            }
        }

        if (specular > 0)
            rows.Add(Row(DocumentTarget, "lightingModel", ModelFidelityOutcome.Degraded,
                BlendReasonCodes.LightingSpecularModel,
                F(
                    $"{specular} of {lit} lit materials declare a Phong or Blinn-Phong response, which has no exact Principled form; glossiness maps to roughness by sqrt(2/(g+2)) and the exact source values stay in mt_material_source.")));
        else if (lambert > 0)
            rows.Add(Row(DocumentTarget, "lightingModel", ModelFidelityOutcome.Converted,
                BlendReasonCodes.LightingLambert,
                F($"{lambert} of {lit} lit materials are Lambert: Principled with roughness 1 and specular level 0.")));
        else
            rows.Add(Row(DocumentTarget, "lightingModel", ModelFidelityOutcome.Exact,
                BlendReasonCodes.LightingMetallicRoughness,
                lit == 0
                    ? "No lit material; every surface is unlit."
                    : F($"All {lit} lit materials use the metallic-roughness model Principled reproduces.")));

        var units = document.Units;
        rows.Add(Row(DocumentTarget, "units", ModelFidelityOutcome.Converted, BlendReasonCodes.UnitsRoot,
            F(
                $"Root scale {rootScale:R} = {units?.MetersPerUnit ?? 1:R} m/unit ({units?.Provenance ?? SceneValueProvenance.Unknown}{(units is null ? ", legacy fallback" : "")}) x output scale {options.Scale:R}, applied once on the root empty and rounded to float32 ({(float)rootScale:R}).")));

        var basis = document.SourceBasis;
        var rotationText = rootRadians == 0
            ? "identity rotation"
            : F($"{rootRadians * 180 / Math.PI:R} degrees about ({rootAxis.X:R}, {rootAxis.Y:R}, {rootAxis.Z:R})");
        var upText = basis?.Up is { } up ? F($"source up ({up.X:R}, {up.Y:R}, {up.Z:R})") : "no declared source up";
        if (basis?.Handedness == SceneHandedness.LeftHanded)
            rows.Add(Row(DocumentTarget, "basis", ModelFidelityOutcome.Degraded, BlendReasonCodes.BasisLeftHanded,
                F(
                    $"{upText} to +Z by {rotationText}; the declared left-handed basis needs a reflection the root rotation does not apply.")));
        else
            rows.Add(Row(DocumentTarget, "basis", ModelFidelityOutcome.Converted, BlendReasonCodes.BasisRoot,
                F(
                    $"{upText} to +Z by {rotationText} on the root empty ({basis?.Provenance ?? SceneValueProvenance.Unknown}); the scene stays metric at unit scale 1.")));

        rows.Add(Row(DocumentTarget, "sourceIdentity", ModelFidelityOutcome.Metadata, BlendReasonCodes.SourceIdentity,
            F(
                $"Format '{Clip(document.SourceFormat)}', name '{Clip(document.Name)}', identity {(document.SourceIdentity is null ? "(none)" : "'" + Clip(document.SourceIdentity) + "'")} carried as mt_source_format, mt_name and mt_source_identity.")));

        rows.Add(Row(DocumentTarget, "sourceCarrier", ModelFidelityOutcome.Metadata, BlendReasonCodes.SourceCarrier,
            "Version 1 persistent source texts retain the original immutable ModelDocument snapshot and every package member byte. Independent saved-file readback compares recovered source values and bytes to a separate original document dump; this metadata retention does not certify native geometry or rendering."));

        foreach (var layer in document.LayerSets)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var feature = "layerSets/" + layer.Id;
            if (feature.Length > 1024)
                throw new InvalidDataException("A layer-set identity is too long for a fidelity row.");
            rows.Add(Row(DocumentTarget, feature, ModelFidelityOutcome.Exact, BlendReasonCodes.LayerSetCollection,
                F(
                    $"Collection mt_layer:{Clip(layer.Id)} with {layer.Members.Count} members, default {(layer.DefaultOn ? "on" : "off")}{(layer.ExclusiveGroup is null ? "" : ", exclusive group '" + Clip(layer.ExclusiveGroup) + "'")}; visibility follows the {options.Layers.Mode} layer selection.")));
        }
    }

    /// <summary>Reports every typed palette as source metadata that the version 1 source carrier retains.</summary>
    /// <remarks>
    ///     Every package writes the immutable source snapshot, and the importer keeps every package member in
    ///     persistent texts, so the declaration is retained rather than omitted. The interchange omission row of
    ///     <see cref="ScenePaletteFidelity" /> stays with writers that have no source carrier.
    /// </remarks>
    private static void AddPaletteRows(ModelDocument document, List<ModelFidelityRow> rows,
        CancellationToken cancellationToken)
    {
        for (var index = 0; index < document.Palettes.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            rows.Add(Row(new SceneElementRef(SceneElementKind.Palette, index), "source/palette",
                ModelFidelityOutcome.Metadata, BlendReasonCodes.PaletteSourceCarrier,
                "The typed palette declaration (original bytes, expanded entries, interpretation and transparency rules, and auxiliary tables) remains at its original index in the immutable source snapshot that the version 1 source carrier retains. Blender has no native palette datablock and none is reconstructed. Image appearance has separate rows; no palette-cycling behavior or visual error bound is inferred."));
        }
    }

    /// <summary>Selects packing for every image and appends its content, format and pixel-qualification rows.</summary>
    /// <returns>One packing choice per source image, in source order; no pixels are decoded and no payload is written here.</returns>
    private static ReadOnlyCollection<BlenderPackageImagePacking> AddImageRows(ModelDocument document,
        List<ModelFidelityRow> rows, CancellationToken cancellationToken)
    {
        var packing = new BlenderPackageImagePacking[document.Images.Count];
        for (var index = 0; index < document.Images.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var image = document.Images[index];
            var target = new SceneElementRef(SceneElementKind.Image, index);
            if (image.Source is not { } source)
            {
                packing[index] = BlenderPackageImagePacking.LegacyPng;
                rows.Add(Row(target, "packing", ModelFidelityOutcome.Exact, BlendReasonCodes.ImageLegacyPng,
                    F(
                        $"Legacy PNG image '{Clip(image.Name)}' ({image.ByteLength} bytes) packed unchanged and loaded with images.load then pack().")));
                continue;
            }

            if (source.Original is not { } original)
            {
                if (source.Derivation?.Payload is { } produced)
                {
                    packing[index] = BlenderPackageImagePacking.Derivation;
                    rows.Add(Row(target, "packing", ModelFidelityOutcome.Converted, BlendReasonCodes.ImageDerived,
                        F(
                            $"Produced image '{Clip(image.Name)}' from recipe '{Clip(source.Derivation.Recipe)}' packed as its {Clip(produced.Container)} payload ({produced.ByteLength} bytes).")));
                }
                else
                {
                    packing[index] = BlenderPackageImagePacking.Missing;
                    rows.Add(Row(target, "missing", ModelFidelityOutcome.Degraded, BlendReasonCodes.ImageMissing,
                        F(
                            $"Image '{Clip(image.Name)}' ({Clip(source.Container)}) has no content: {Clip(source.MissingReason ?? "no reason recorded")}. Its bindings keep mt_native and build no image node.")));
                }

                continue;
            }

            var readable = IsBlenderReadableContainer(original.Container);
            if (source.Descriptor.IsCube == true)
            {
                packing[index] = readable || source.StandardPayload is null
                    ? BlenderPackageImagePacking.Original
                    : BlenderPackageImagePacking.StandardPayload;
                rows.Add(Row(target, "packing", ModelFidelityOutcome.Degraded, BlendReasonCodes.ImageCubeMap,
                    F($"Cube map '{Clip(image.Name)}' ({Clip(original.Container)}) is packed but not wired in cut 1.")));
            }
            else if (BlendImageFormatAdmission.Select(source, cancellationToken) is { } imageFormat)
            {
                packing[index] = imageFormat.Packing;
                var fallback = imageFormat.Packing == BlenderPackageImagePacking.StandardPayload;
                if (imageFormat.Packing == BlenderPackageImagePacking.Derivation)
                {
                    rows.Add(Row(target, "packing", ModelFidelityOutcome.Approximated,
                        "image-bc5-snorm-float32",
                        "The adapter's source-bound signed BC5 Float32 derivation is packed as FLOAT EXR; original DDS bytes remain in the source snapshot. The 2^-25 bound applies only to decoded R/G components against the declared canonical rational BC5 palette, not to hardware decoding or rendered normal direction.",
                        new ModelFidelityBounds("BC5 signed decoded component versus canonical rational palette", "signed-component",
                            BlendSnormImageAdmission.ComponentBound, BlendSnormImageAdmission.ComponentBound)));
                    rows.Add(Row(target, "nativePixels", ModelFidelityOutcome.Degraded,
                        BlendReasonCodes.ImagePixelsUnqualified, imageFormat.Detail));
                    if (source.Descriptor.MipLevels.Count > 1)
                        rows.Add(Row(target, "mipLevels", ModelFidelityOutcome.Degraded, "image-bc5-authored-mips-retained",
                            "Only source level zero is packed as FLOAT EXR. Authored lower levels remain in the original DDS snapshot; Blender filtering and regenerated mip levels do not reproduce the authored chain. Sampling error is unbounded."));
                    continue;
                }
                rows.Add(Row(target, "packing", fallback ? ModelFidelityOutcome.Converted : ModelFidelityOutcome.Exact,
                    fallback ? BlendReasonCodes.ImageStandardPayload : BlendReasonCodes.ImageOriginal,
                    fallback
                        ? F(
                            $"The reader's supplied HALF EXR of '{Clip(image.Name)}' is packed; its original DDS remains in the source snapshot. Note: {Clip(source.StandardPayload!.Note)}; evidence: {Clip(source.StandardPayload.Evidence)}.")
                        : F(
                            $"Original {Clip(original.Container)} bytes of '{Clip(image.Name)}' ({original.ByteLength} bytes, sha256 {original.Sha256}) are retained unchanged; byte retention does not qualify native pixels.")));
                rows.Add(Row(target, "nativePixels", ModelFidelityOutcome.Degraded,
                    fallback ? BlendReasonCodes.ImagePixelsUnqualified : BlendReasonCodes.ImageFormatUnsupported,
                    imageFormat.Detail));
            }
            else if (readable)
            {
                packing[index] = BlenderPackageImagePacking.Original;
                rows.Add(Row(target, "packing", ModelFidelityOutcome.Exact, BlendReasonCodes.ImageOriginal,
                    F(
                        $"Original {Clip(original.Container)} bytes of '{Clip(image.Name)}' ({original.ByteLength} bytes, sha256 {original.Sha256}) packed unchanged.")));
            }
            else if (source.StandardPayload is { } standard)
            {
                packing[index] = BlenderPackageImagePacking.StandardPayload;
                rows.Add(Row(target, "packing", ModelFidelityOutcome.Converted, BlendReasonCodes.ImageStandardPayload,
                    F(
                        $"Original {Clip(original.Container)} of '{Clip(image.Name)}' is not loadable; the reader's lossless {Clip(standard.Payload.Container)} payload is packed ({Clip(standard.Note)}; evidence: {Clip(standard.Evidence)}).")));
            }
            else if (source.Derivation?.Payload is { } recovery)
            {
                packing[index] = BlenderPackageImagePacking.Derivation;
                rows.Add(Row(target, "packing", ModelFidelityOutcome.Degraded, BlendReasonCodes.ImageRecovery,
                    F(
                        $"Original {Clip(original.Container)} of '{Clip(image.Name)}' is not loadable; the recovery output of recipe '{Clip(source.Derivation.Recipe)}' is packed as {Clip(recovery.Container)}{(source.Derivation.Reason is null ? "" : " (" + Clip(source.Derivation.Reason) + ")")}.")));
            }
            else
            {
                packing[index] = BlenderPackageImagePacking.Original;
                rows.Add(Row(target, "packing", ModelFidelityOutcome.Degraded,
                    BlendReasonCodes.ImageContainerUnsupported,
                    F(
                        $"Original {Clip(original.Container)} of '{Clip(image.Name)}' is packed, but Blender's image loader does not read that container and no lossless substitute exists.")));
            }
        }

        return Array.AsReadOnly(packing);
    }

    /// <summary>Whether a container label is a loader candidate; this does not qualify its encoded format or pixels.</summary>
    /// <param name="container">The reader's exact container label.</param>
    /// <returns>True for dds, png and tga, compared without case and with an optional leading dot.</returns>
    internal static bool IsBlenderReadableContainer(string container)
    {
        var label = container.Trim().TrimStart('.');
        return label.Equals("dds", StringComparison.OrdinalIgnoreCase) ||
               label.Equals("png", StringComparison.OrdinalIgnoreCase) ||
               label.Equals("tga", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Appends per-sampler wrap and filter rows, retaining anisotropy requests as metadata.</summary>
    private static void AddSamplerRows(ModelDocument document, List<ModelFidelityRow> rows,
        CancellationToken cancellationToken)
    {
        for (var index = 0; index < document.Samplers.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var sampler = document.Samplers[index];
            var target = new SceneElementRef(SceneElementKind.Sampler, index);
            rows.Add(Row(target, "wrap", ModelFidelityOutcome.Exact, BlendReasonCodes.SamplerWrapGroup,
                F($"Wrap U {sampler.WrapU}, V {sampler.WrapV} through the per-axis mt_sampler node group.")));
            var (outcome, reason, text) = ClassifyFilter(sampler);
            rows.Add(Row(target, "filter", outcome, reason,
                F($"Minification {sampler.MinFilter}, magnification {sampler.MagFilter}: {text}")));
            if (sampler.Anisotropy is { } anisotropy)
                rows.Add(Row(target, "filter/anisotropy", ModelFidelityOutcome.Metadata,
                    BlendReasonCodes.SamplerAnisotropyMetadata,
                    F(
                        $"Authored anisotropy maximum {anisotropy.Maximum?.ToString(CultureInfo.InvariantCulture) ?? "unspecified"} is retained in mt_samplers and the original source snapshot. The image-node projection does not apply this request. Appearance loss is unbounded; rendered fidelity remains unqualified.")));
        }
    }

    /// <summary>Classifies paired minification and magnification filters as linear, closest or metadata-only.</summary>
    /// <returns>The outcome, reason code and explanation for the image node interpolation rule.</returns>
    private static (ModelFidelityOutcome, string, string) ClassifyFilter(SceneSampler sampler)
    {
        // <summary>Recognizes Automatic and Linear as the filter values projected to linear image interpolation.</summary>
        static bool IsLinear(SceneTextureFilter filter)
        {
            return filter is SceneTextureFilter.Automatic or SceneTextureFilter.Linear;
        }

        if (IsLinear(sampler.MinFilter) && IsLinear(sampler.MagFilter))
            return (ModelFidelityOutcome.Exact, BlendReasonCodes.SamplerFilterLinear, "linear image interpolation.");
        if (sampler.MinFilter == SceneTextureFilter.Nearest && sampler.MagFilter == SceneTextureFilter.Nearest)
            return (ModelFidelityOutcome.Exact, BlendReasonCodes.SamplerFilterClosest, "closest image interpolation.");
        return (ModelFidelityOutcome.Metadata, BlendReasonCodes.SamplerFilterMetadata,
            "the image node has one interpolation and no mip control, so the declared filters are kept in mt_sampler.");
    }

    /// <summary>Appends material, render-state and texture-binding rows and plans supported framebuffer blend graphs.</summary>
    /// <returns>One nullable blend recipe per source material, preserving material indices.</returns>
    private static ReadOnlyCollection<BlendMaterialRecipe?> AddMaterialRows(ModelDocument document,
        ModelConvertOptions options,
        ReadOnlyCollection<BlenderPackageImagePacking> packing, List<ModelFidelityRow> rows,
        CancellationToken cancellationToken)
    {
        var recipes = new BlendMaterialRecipe?[document.Materials.Count];
        for (var index = 0; index < document.Materials.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var material = document.Materials[index];
            BlendSnormImageAdmission.RequireNormalLayers(document, material, packing);
            var target = new SceneElementRef(SceneElementKind.Material, index);
            rows.Add(Row(target, "sourceCarrier", ModelFidelityOutcome.Metadata, BlendReasonCodes.MaterialSourceCarrier,
                "The original material and its image/sampler mappings remain in the immutable document snapshot at their original indices. Native material owners use fake users, including unused resources; no triangle binding is invented."));
            if (BlendTransmission.IsDeclared(material))
            {
                var limitation = BlendTransmission.Limitation(material);
                rows.Add(Row(target, "transmission",
                    limitation is null ? ModelFidelityOutcome.Converted : ModelFidelityOutcome.Degraded,
                    limitation is null
                        ? BlendReasonCodes.OrdinaryTransmission
                        : BlendReasonCodes.OrdinaryTransmissionUnsupported,
                    limitation ??
                    "Ordinary transmission factor times the optional linear-red texture feeds Principled Transmission Weight. This is independent of source framebuffer blend algebra; complete rendered parity remains unverified."));
            }

            if (material.Source is { } source)
            {
                rows.Add(Row(target, "source", ModelFidelityOutcome.Metadata, BlendReasonCodes.MaterialSource,
                    F(
                        $"Source values and {source.Layers.Count} layers of '{Clip(material.Name)}' carried verbatim as mt_material_source.")));
            }

            if (BlendClearcoat.IsDeclared(material))
            {
                var limitation = BlendClearcoat.Limitation(material);
                rows.Add(Row(target, "clearcoat",
                    limitation is null ? ModelFidelityOutcome.Converted : ModelFidelityOutcome.Degraded,
                    limitation is null ? BlendReasonCodes.Clearcoat : BlendReasonCodes.ClearcoatUnsupported,
                    limitation ??
                    "Independent linear-red coat weight, linear-green roughness and tangent-space normal feed Principled Coat with IOR 1.5 and white tint. An absent coat map uses the surface normal, independently of the base normal map. This is a material conversion; complete rendered parity remains unverified."));
                if (limitation is null && material.Source is null)
                {
                    var coatRoute = BlendPremultipliedTexels.Route(material);
                    AddSlotRow(target, "textures/clearcoat", material.ClearcoatTexture,
                        "Coat Weight (linear red times factor)", document, packing, coatRoute, rows);
                    AddSlotRow(target, "textures/clearcoatRoughness", material.ClearcoatRoughnessTexture,
                        "Coat Roughness (linear green times factor)", document, packing, coatRoute, rows);
                    AddSlotRow(target, "textures/clearcoatNormal", material.ClearcoatNormalTexture,
                        "Coat Normal (independent tangent space)", document, packing, coatRoute, rows);
                }
            }

            if (material.Unlit)
                rows.Add(Row(target, "shading", ModelFidelityOutcome.Exact, BlendReasonCodes.ShadingUnlit,
                    "Unlit surface: emission-only graph with no lighting response."));

            var state = material.RenderState;
            if (state?.Blend is { } blend)
            {
                recipes[index] = AddBlendRow(target, blend, !(material.Source?.Unlit ?? material.Unlit), rows);
                AddBlendLightingRow(target, material, recipes[index], blend, rows);
            }
            else
                rows.Add(AlphaModeRow(target, material));

            if (state?.AlphaTest is { } test)
                rows.Add(test.Enabled
                    ? Row(target, "renderState/alphaTest", ModelFidelityOutcome.Exact,
                        BlendReasonCodes.AlphaTestCompare,
                        F(
                            $"Alpha {test.Compare} {test.Reference:R}{(test.RawReference is { } raw ? " (raw " + raw.ToString(CultureInfo.InvariantCulture) + ")" : "")} as a Math compare on the undivided reference into a transparent branch."))
                    : Row(target, "renderState/alphaTest", ModelFidelityOutcome.Exact,
                        BlendReasonCodes.AlphaTestDisabled,
                        "The declared alpha test is disabled; its parameters stay in mt_render_state."));

            if (state?.Depth is { } depth) rows.Add(DepthRow(target, depth, options.Scale));
            if (state?.ViewDepthOffset is not null)
                rows.Add(Row(target, "renderState/viewDepthOffset", ModelFidelityOutcome.Degraded,
                    BlendReasonCodes.ViewDepthOffsetUnrepresented,
                    "The affine perspective-distance and normalized orthographic test-depth adjustments have no Blender rendering equivalent. Their exact values remain in mt_render_state; no geometry offset substitutes for them."));
            if (state?.DrawOrder is { } order)
                rows.Add(Row(target, "renderState/drawOrder", ModelFidelityOutcome.Metadata, BlendReasonCodes.DrawOrder,
                    F($"Priority {order.Priority}, sort {order.Sort} kept as mt_draw_order.")));
            if (state?.Stencil is { } stencil)
            {
                rows.Add(state.Cull is { } explicitCull
                    ? Row(target, "renderState/stencil/drawMode", ModelFidelityOutcome.Metadata,
                        BlendReasonCodes.StencilDrawModeOverridden,
                        F(
                            $"Stencil draw mode {stencil.DrawMode} is retained in mt_render_state; explicit cull mode {explicitCull} takes precedence for drawn orientation."))
                    : Row(target, "renderState/stencil/drawMode", ModelFidelityOutcome.Converted,
                        BlendReasonCodes.StencilDrawMode,
                        F(
                            $"Draw mode {stencil.DrawMode} becomes backface culling {(stencil.DrawMode == SceneStencilDrawMode.Both ? "off" : "on with the winding it selects")}. Reflection handling is classified separately for each instance.")));
                if (stencil.Test is { } stencilTest)
                    rows.Add(stencilTest.Enabled
                        ? Row(target, "renderState/stencil/test", ModelFidelityOutcome.Degraded,
                            BlendReasonCodes.StencilTest,
                            F(
                                $"Stencil {stencilTest.Compare} reference {stencilTest.Reference} has no Blender representation; kept in mt_render_state."))
                        : Row(target, "renderState/stencil/test", ModelFidelityOutcome.Exact,
                            BlendReasonCodes.StencilTestDisabled,
                            "The declared stencil test is disabled; its parameters stay in mt_render_state."));
            }

            if (state?.Cull is { } cull)
                rows.Add(CullRow(target, cull, state.FrontFace, document.ReflectedFaces is not null));
            if (state?.VertexColorUse is { } use)
                rows.Add(Row(target, "renderState/vertexColorUse", ModelFidelityOutcome.Exact,
                    BlendReasonCodes.VertexColorSource,
                    F(
                        $"Vertex RGB to {use.Source} with lighting {use.Lighting}, neutral scale ({use.NeutralScale.X:R}, {use.NeutralScale.Y:R}, {use.NeutralScale.Z:R}, {use.NeutralScale.W:R}), alpha {(use.UseAlphaForOpacity ? "affects" : "does not affect")} opacity, through an attribute node.")));
            if (state?.ViewAngleOpacity is { } ramp)
                rows.Add(ramp.Enabled
                    ? Row(target, "renderState/viewAngleOpacity", ModelFidelityOutcome.Exact,
                        BlendReasonCodes.ViewAngleLayerWeight,
                        F(
                            $"Opacity ramp {ramp.StartOpacity:R} at cos {ramp.StartCosine:R} to {ramp.StopOpacity:R} at cos {ramp.StopCosine:R}{(ramp.AbsoluteDot ? " (absolute dot)" : "")} through a Layer Weight node."))
                    : Row(target, "renderState/viewAngleOpacity", ModelFidelityOutcome.Exact,
                        BlendReasonCodes.ViewAngleDisabled,
                        "The declared view-angle ramp is disabled; its parameters stay in mt_render_state."));

            var alphaRoute = BlendPremultipliedTexels.Route(material);
            if (material.Source is { } layered)
            {
                for (var layer = 0; layer < layered.Layers.Count; layer++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var occurrence = layered.Layers[layer];
                    var (outcome, reason, text) = ClassifyLayer(occurrence.Role);
                    var image = document.Images[occurrence.Binding.ImageIndex];
                    var imagePacking = packing[occurrence.Binding.ImageIndex];
                    var alpha = BlendPremultipliedTexels.Describe(image, imagePacking, alphaRoute,
                        false, true);
                    rows.Add(Row(target, F($"layers/{layer}"), outcome, reason,
                        F(
                            $"{occurrence.Role} layer on image {occurrence.Binding.ImageIndex}, sampler {occurrence.Binding.SamplerIndex}, UV set {occurrence.Binding.EffectiveTextureCoordinateSet}: {text}{alpha}")));
                    if (occurrence.Binding.Transform is { } transform)
                        rows.Add(Row(target, F($"layers/{layer}/transform"), ModelFidelityOutcome.Exact,
                            BlendReasonCodes.UvTransformMapping,
                            F(
                                $"Offset ({transform.Offset.X:R}, {transform.Offset.Y:R}), scale ({transform.Scale.X:R}, {transform.Scale.Y:R}), rotation {transform.Rotation:R} rad through a Mapping node.")));
                }
            }
            else
            {
                AddSlotRow(target, BlendPremultipliedTexels.BaseColorSlot, material.Texture, "Base Color", document,
                    packing, alphaRoute, rows);
                AddSlotRow(target, "textures/normal", material.NormalTexture, "Normal", document, packing, alphaRoute,
                    rows);
                AddSlotRow(target, "textures/metallicRoughness", material.MetallicRoughnessTexture,
                    "Metallic and Roughness", document, packing, alphaRoute, rows);
                AddSlotRow(target, "textures/specular", material.SpecularTexture, "Specular IOR Level", document,
                    packing, alphaRoute, rows);
                AddSlotRow(target, "textures/specularColor", material.SpecularColorTexture, "Specular Tint", document,
                    packing, alphaRoute, rows);
                AddSlotRow(target, "textures/occlusion", material.OcclusionTexture, "ambient occlusion multiply",
                    document, packing, alphaRoute, rows);
                AddSlotRow(target, "textures/emissive", material.EmissiveTexture, "Emission Color", document, packing,
                    alphaRoute, rows);
                if (BlendTransmission.Limitation(material) is null)
                    AddSlotRow(target, "textures/transmission", material.TransmissionTexture,
                        "Transmission Weight (linear red times factor)", document, packing, alphaRoute, rows);
            }
        }

        return Array.AsReadOnly(recipes);
    }

    /// <summary>Reports how a lit surface's render-state blend keeps or loses its lighting.</summary>
    /// <remarks>
    ///     Mirrors <c>_display_blend_closure</c> in <c>Python/import_model.py</c>: a lit surface draws the display
    ///     recipe's lit curve when it has one, tabulated or the generic linear curve (a Degraded row with the curve's lit
    ///     bound;
    ///     the exact replace curve needs no row), and otherwise the unlit color through the display fit. That loses lighting
    ///     unless the source term is identically zero, and a transmission reading the source color takes it from the unlit
    ///     color.
    /// </remarks>
    private static void AddBlendLightingRow(SceneElementRef target, SceneMaterial material, BlendMaterialRecipe? recipe,
        SceneBlendState blend, List<ModelFidelityRow> rows)
    {
        if (recipe?.Display is not { } display) return;
        if (material.Source?.Unlit ?? material.Unlit) return;
        if (display.Lit is { } lit)
        {
            if (lit.Bound != 0)
                rows.Add(Row(target, "renderState/blend/lighting", ModelFidelityOutcome.Degraded,
                    BlendReasonCodes.BlendDisplayLit,
                    BlendDisplayText.LitRow(lit, blend.ColorEquation.Clamp), BlendFidelityBounds.Color(lit.Bound)));
            return;
        }

        var color = recipe.Emission.Take(3).ToArray();
        var sourceTermVanishes = color.All(static term => term == BlendGraphTerm.Zero);
        var transmissionReadsSource = recipe.Transmission.Take(3).Any(BlendDisplayApproximation.ReadsSourceColor);
        if (sourceTermVanishes && !transmissionReadsSource) return;
        rows.Add(Row(target, "renderState/blend/lighting", ModelFidelityOutcome.Degraded,
            BlendReasonCodes.BlendLitFallback,
            sourceTermVanishes
                ? "The transmission term reads the source color, which the importer takes from the unlit color; the lit response does not tint the destination."
                : transmissionReadsSource
                    ? "The transmission term reads the source color, which Blender cannot read from the lit closure, so no lit route exists; the importer draws the unlit color through the display fit and lighting is lost for this blend."
                    : F(
                        $"The source term is not the lit color times one factor of the source alpha for R, G and B within [0, {BlendDisplayConstants.LitFactorMaximum:R}] beside a transmission of the source alpha alone, the same for R, G and B, within [0, {BlendDisplayConstants.LinearLitTransmissionMaximum:R}] (the lit route's form), so no lit route exists; the importer draws the unlit color through the display fit and lighting is lost for this blend.")));
    }

    /// <summary>Whether a lit surface under a compiled render-state blend is drawn through the lit closure.</summary>
    /// <remarks>
    ///     Mirrors <c>_display_blend_closure</c> in <c>Python/import_model.py</c>: an equation with a lit curve
    ///     (tabulated: over, SRC_ALPHA/ONE, ONE/ONE, replace; or the generic linear curve of any other lit-scaled equation)
    ///     reaches the lit closure, scaled by m(As), which a lit curve never makes identically zero; every other one draws the
    ///     unlit color, so no lit response (specular included) reaches the output. The importer's specular-color animation
    ///     gate (<c>_specular_reaches_output</c>) refuses exactly where this is false: it asks the display record for a lit
    ///     curve (<c>_display_blend_route</c>), never the uniform-source-scale rule of the portable route.
    /// </remarks>
    /// <param name="recipe">A compiled recipe.</param>
    /// <returns>True when the lit closure is drawn.</returns>
    internal static bool DrawsLitClosure(BlendMaterialRecipe recipe)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        return recipe.Display?.Lit is not null;
    }

    /// <summary>Adds the render-state blend row and returns the compiled recipe (null for a disabled state).</summary>
    /// <param name="target">The material.</param>
    /// <param name="blend">The declared blend state.</param>
    /// <param name="litSurface">Whether the material is lit, so the row can say the surface draws the lit route.</param>
    /// <param name="rows">The rows.</param>
    /// <returns>The recipe, or null.</returns>
    private static BlendMaterialRecipe? AddBlendRow(SceneElementRef target, SceneBlendState blend, bool litSurface,
        List<ModelFidelityRow> rows)
    {
        if (!blend.Enabled)
        {
            rows.Add(Row(target, "renderState/blend", ModelFidelityOutcome.Exact, BlendReasonCodes.BlendDisabled,
                "Blending is declared disabled, so the surface is opaque; the equations stay in mt_render_state."));
            return null;
        }

        var recipe = BlendGraphCompiler.Compile(blend);
        var equations = F($"color {Describe(blend.ColorEquation)}, alpha {Describe(blend.AlphaEquation)}");
        var row = recipe.Display is { } display
            ? Row(target, "renderState/blend", display.Outcome, display.ReasonCode,
                BlendDisplayText.BlendRow(equations, display, blend.ColorEquation.Clamp, litSurface),
                BlendFidelityBounds.Color(display.Bound))
            : recipe.Class == BlendGraphClass.NonAffine
                ? Row(target, "renderState/blend", ModelFidelityOutcome.Degraded, BlendReasonCodes.BlendNonAffine,
                    F(
                        $"{equations} is not affine in the destination color (Min, Max or a destination factor reading destination color); no plan-time graph exists."))
                : Row(target, "renderState/blend", ModelFidelityOutcome.Degraded,
                    BlendReasonCodes.BlendDestinationAlpha,
                    F($"{equations} reads destination alpha, which no plan-time graph can evaluate."));
        rows.Add(row);
        return recipe;
    }

    /// <summary>Describes the portable alpha-mode projection when no explicit framebuffer blend state takes precedence.</summary>
    private static ModelFidelityRow AlphaModeRow(SceneElementRef target, SceneMaterial material)
    {
        return material.AlphaMode switch
        {
            SceneAlphaMode.Mask => Row(target, "alphaMode", ModelFidelityOutcome.Exact, BlendReasonCodes.AlphaMask,
                F($"Portable mask: alpha compared against cutoff {material.AlphaCutoff:R} into a transparent branch.")),
            SceneAlphaMode.Blend => Row(target, "alphaMode", ModelFidelityOutcome.Exact, BlendReasonCodes.AlphaBlend,
                "Portable blend: E = Sa*S, T = 1 - Sa in the emission plus transparent graph."),
            SceneAlphaMode.Additive => Row(target, "alphaMode", ModelFidelityOutcome.Exact,
                BlendReasonCodes.AlphaAdditive,
                "Portable additive: E = Sa*S, T = 1 in the emission plus transparent graph."),
            _ => Row(target, "alphaMode", ModelFidelityOutcome.Exact, BlendReasonCodes.AlphaOpaque,
                "Portable opaque surface.")
        };
    }

    /// <summary>Classifies depth state, reporting bias as a bounded normal offset before checking unbiased test support.</summary>
    /// <param name="target">Material identity receiving the depth row.</param>
    /// <param name="depth">Authored test, write, comparison and bias values.</param>
    /// <param name="outputScale">Output scale applied to the normal-offset allowance.</param>
    /// <returns>The depth feature row and any approximation bound.</returns>
    private static ModelFidelityRow DepthRow(SceneElementRef target, SceneDepthState depth, double outputScale)
    {
        if (depth.ConstantBias != 0 || depth.SlopeBias != 0)
        {
            var offset = BlendFidelityBounds.PositionMaximumMeters * outputScale;
            return Row(target, "renderState/depth", ModelFidelityOutcome.Approximated, BlendReasonCodes.DepthBiasOffset,
                F(
                    $"Depth bias constant {depth.ConstantBias:R}, slope {depth.SlopeBias:R} (test {depth.Test}, write {depth.Write}) becomes a normal offset of {offset:R} m at output scale; Blender has no per-object sort offset, and the declared bias stays in mt_depth_bias."),
                BlendFidelityBounds.Position(outputScale, offset));
        }

        if (!depth.Test)
            return Row(target, "renderState/depth", ModelFidelityOutcome.Degraded, BlendReasonCodes.DepthTestDisabled,
                "Depth testing is disabled on geometry without a bias; Blender always tests depth.");
        if (depth.Compare is not (SceneCompareFunction.Less or SceneCompareFunction.LessEqual))
            return Row(target, "renderState/depth", ModelFidelityOutcome.Degraded,
                BlendReasonCodes.DepthCompareUnsupported,
                F($"Depth comparison {depth.Compare} is not the less or less-equal test Blender applies."));
        return Row(target, "renderState/depth", ModelFidelityOutcome.Exact, BlendReasonCodes.DepthState,
            F($"Depth test {depth.Compare}, write {depth.Write}."));
    }

    /// <summary>Reports material culling independently from reflection policy and its per-instance construction.</summary>
    /// <param name="target">The source material identity.</param>
    /// <param name="cull">The requested culled orientations.</param>
    /// <param name="frontFace">The declared source front winding.</param>
    /// <param name="reflectionConstruction">Whether version seven guarantees separate hidden geometry for two-sided exclusion.</param>
    /// <returns>The material row; reflected placement and shading qualifications are separate rows.</returns>
    private static ModelFidelityRow CullRow(SceneElementRef target, SceneCullMode cull, SceneFaceWinding? frontFace,
        bool reflectionConstruction)
    {
        return cull switch
        {
            SceneCullMode.None => Row(target, "renderState/cull", ModelFidelityOutcome.Exact, BlendReasonCodes.CullNone,
                "Both faces drawn; backface culling off."),
            SceneCullMode.Back => Row(target, "renderState/cull", ModelFidelityOutcome.Exact, BlendReasonCodes.CullBack,
                F(
                    $"Back faces culled with front face {frontFace}; reflection handling is classified separately for each instance.")),
            SceneCullMode.Front => Row(target, "renderState/cull", ModelFidelityOutcome.Converted,
                BlendReasonCodes.CullFront,
                F(
                    $"Front faces culled: winding {frontFace} reversed under backface culling; reflection handling is classified separately for each instance.")),
            SceneCullMode.FrontAndBack when reflectionConstruction => Row(target, "renderState/cull",
                ModelFidelityOutcome.Converted,
                BlendReasonCodes.CullFrontAndBack,
                "Both orientations are culled by hiding each geometry instance independently of its transform controller; the version-seven importer preserves descendant transforms and animation."),
            _ => Row(target, "renderState/cull", ModelFidelityOutcome.Degraded, BlendReasonCodes.CullFrontAndBack,
                "Both orientations culled; nothing is drawn and no material setting expresses that.")
        };
    }

    /// <summary>Returns the projection outcome, reason code and explanation for a source texture-layer role.</summary>
    private static (ModelFidelityOutcome, string, string) ClassifyLayer(SceneTextureLayerRole role)
    {
        return role switch
        {
            SceneTextureLayerRole.BaseColor => (ModelFidelityOutcome.Exact, BlendReasonCodes.LayerBaseColor,
                "base color through the layer algebra."),
            SceneTextureLayerRole.Normal => (ModelFidelityOutcome.Exact, BlendReasonCodes.LayerNormal,
                "Normal Map node with the declared green convention handled in nodes."),
            SceneTextureLayerRole.Specular => (ModelFidelityOutcome.Exact, BlendReasonCodes.LayerSpecular,
                "scalar specular from the swizzled channel."),
            SceneTextureLayerRole.SpecularColor => (ModelFidelityOutcome.Exact, BlendReasonCodes.LayerSpecularColor,
                "Specular Tint input."),
            SceneTextureLayerRole.Glow => (ModelFidelityOutcome.Exact, BlendReasonCodes.LayerGlow,
                "emission through the layer algebra."),
            SceneTextureLayerRole.Detail => (ModelFidelityOutcome.Exact, BlendReasonCodes.LayerDetail,
                "mix chain on its own UV set."),
            SceneTextureLayerRole.Dark => (ModelFidelityOutcome.Exact, BlendReasonCodes.LayerDark,
                "mix chain on its own UV set."),
            SceneTextureLayerRole.Decal => (ModelFidelityOutcome.Exact, BlendReasonCodes.LayerDecal,
                "mix chain on its own UV set."),
            SceneTextureLayerRole.LightMap => (ModelFidelityOutcome.Exact, BlendReasonCodes.LayerLightMap,
                "multiply mix on its own UV set."),
            SceneTextureLayerRole.Occlusion => (ModelFidelityOutcome.Exact, BlendReasonCodes.LayerOcclusion,
                "ambient occlusion multiply."),
            SceneTextureLayerRole.MetallicRoughness => (ModelFidelityOutcome.Exact,
                BlendReasonCodes.LayerMetallicRoughness, "Principled inputs through the declared swizzle."),
            SceneTextureLayerRole.Transmission => (ModelFidelityOutcome.Converted, BlendReasonCodes.LayerTransmission,
                "linear-red transmission through its source equations into Principled Transmission Weight; full rendered parity remains unverified."),
            SceneTextureLayerRole.Clearcoat or SceneTextureLayerRole.ClearcoatRoughness or
                SceneTextureLayerRole.ClearcoatNormal => (ModelFidelityOutcome.Converted, BlendReasonCodes.Clearcoat,
                    "independent coat input through the admitted source occurrence; see the material clearcoat row for combined-closure admission and unverified rendered parity."),
            SceneTextureLayerRole.Parallax => (ModelFidelityOutcome.Degraded, BlendReasonCodes.LayerParallaxUnwired,
                "image packed but not wired."),
            _ => (ModelFidelityOutcome.Degraded, BlendReasonCodes.LayerEnvironmentUnwired,
                "image packed but not wired in cut 1.")
        };
    }

    /// <summary>
    ///     Reports a portable slot's wiring and route-specific image alpha interpretation without claiming an
    ///     unmeasured PREMUL sampling error is exact.
    /// </summary>
    /// <param name="target">The material identity.</param>
    /// <param name="feature">The invariant texture-slot feature.</param>
    /// <param name="binding">The optional binding; no binding emits no row.</param>
    /// <param name="input">The graph input's display description.</param>
    /// <param name="document">The document owning the bound image.</param>
    /// <param name="packing">The image payload choices.</param>
    /// <param name="route">The material's drawn alpha route.</param>
    /// <param name="rows">The output fidelity rows.</param>
    private static void AddSlotRow(SceneElementRef target, string feature, SceneTextureBinding? binding, string input,
        ModelDocument document, ReadOnlyCollection<BlenderPackageImagePacking> packing, BlendImageAlphaRoute route,
        List<ModelFidelityRow> rows)
    {
        if (binding is not { } texture) return;
        var image = document.Images[texture.ImageIndex];
        var imagePacking = packing[texture.ImageIndex];
        var portableBase = feature == BlendPremultipliedTexels.BaseColorSlot;
        var premultiplied = BlendPremultipliedTexels.Mode(image, imagePacking, route, portableBase) ==
                            BlendPremultipliedTexels.Premultiplied;
        var alpha = BlendPremultipliedTexels.Describe(image, imagePacking, route, portableBase);
        rows.Add(Row(target, feature, premultiplied ? ModelFidelityOutcome.Degraded : ModelFidelityOutcome.Exact,
            premultiplied ? BlendReasonCodes.TexturePremultipliedPortable : BlendReasonCodes.TextureSlot,
            F(
                $"Image {texture.ImageIndex}, sampler {texture.SamplerIndex}, UV set {texture.EffectiveTextureCoordinateSet}{(texture.Transform is null ? "" : " with a Mapping node")} into {input}.{alpha}"),
            premultiplied ? BlendFidelityBounds.Color() : null));
    }

    /// <summary>Appends indexed fidelity rows for primitive topology, vertex attributes, skin lanes and morph targets.</summary>
    /// <remarks>Uses emitted lane decisions and supplied displacement evidence; raw Granny weight groups stay pending.</remarks>
    private static void AddMeshRows(ModelDocument document, double outputScale, double rootScale,
        BlendSkinLaneLowering lanes,
        IReadOnlyDictionary<(int Mesh, int Primitive), SceneSkinLaneEvidence> laneEvidence, List<ModelFidelityRow> rows,
        CancellationToken cancellationToken)
    {
        for (var meshIndex = 0; meshIndex < document.Meshes.Count; meshIndex++)
        {
            var mesh = document.Meshes[meshIndex];
            for (var primitiveIndex = 0; primitiveIndex < mesh.Primitives.Count; primitiveIndex++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var primitive = mesh.Primitives[primitiveIndex];
                var target = new SceneElementRef(SceneElementKind.Primitive, meshIndex, primitiveIndex);
                var (repeatedTriangles, repeatedPolygons) = CountRepeatedVertexFaces(primitive);
                var omitted = repeatedTriangles + repeatedPolygons;
                rows.Add(primitive.Faces is { } faces
                    ? Row(target, "topology", ModelFidelityOutcome.Exact, BlendReasonCodes.FacesNgon,
                        F(
                            $"{faces.FaceCount - omitted} retained source polygons created as n-gons{(primitive.PointIndices is { } points ? " welded by source point identity; the declared domain of " + points.PointCount.ToString(CultureInfo.InvariantCulture) + " points includes unused identities" : "")}; omitted faces have a separate fidelity row."))
                    : Row(target, "topology", ModelFidelityOutcome.Exact, BlendReasonCodes.Triangles,
                        F(
                            $"{primitive.Indices.Count / 3 - omitted} retained triangles from {primitive.Vertices.Count} source vertices{(primitive.PointIndices is null ? " created directly" : " welded by explicit source point identity, retaining unused point-domain size as metadata")}; omitted triangles have a separate fidelity row.")));
                if (omitted > 0)
                    rows.Add(Row(target, "topology/degenerate", ModelFidelityOutcome.Degraded,
                        BlendReasonCodes.FacesRepeatVertex,
                        F(
                            $"{omitted} faces repeat a vertex, including {repeatedPolygons} polygons that may cover area. Blender omits them from native geometry and records the count in mt_degenerate_faces_omitted. Original ordered faces, corners and attribute bytes remain independently reconstructable in the version 1 source carrier; native geometry remains degraded.")));
                rows.Add(Row(target, "topology/source", ModelFidelityOutcome.Metadata,
                    BlendReasonCodes.GeometrySourceCarrier,
                    "Original document indices, face sizes, ordered corners, point identities, source skin lanes, legacy colors and attribute declarations/bytes remain in the immutable source snapshot independently of native projection. Exact metadata retention is separate from native geometry fidelity."));
                rows.Add(Row(target, "uv/0", ModelFidelityOutcome.Exact, BlendReasonCodes.UvMap,
                    "Vertex texture coordinates as UV map uv0 with the V axis flipped once."));
                for (var set = 1; set <= primitive.AdditionalTextureCoordinates.Count; set++)
                    rows.Add(Row(target, F($"uv/{set}"), ModelFidelityOutcome.Exact, BlendReasonCodes.UvMap,
                        F($"Additional texture-coordinate set {set} as UV map uv{set} with the V axis flipped once.")));
                if (BlendPrimaryColor.Stream(primitive) is { } primaryColor)
                    AddPrimaryColorRows(target, primitive, primaryColor, rows, cancellationToken);
                else
                {
                    rows.Add(primitive.ColorEncoding switch
                    {
                        SceneColorEncoding.UnsignedByteNormalized => Row(target, "color/storage",
                            ModelFidelityOutcome.Exact, BlendReasonCodes.ColorByte,
                            "Eight-bit vertex colors stored as BYTE_COLOR with mt_color_space."),
                        SceneColorEncoding.FloatingPoint => Row(target, "color/storage", ModelFidelityOutcome.Exact,
                            BlendReasonCodes.ColorFloat,
                            "Floating-point vertex colors stored as FLOAT_COLOR with mt_color_space."),
                        _ => Row(target, "color/storage", ModelFidelityOutcome.Converted,
                            BlendReasonCodes.ColorEncoding,
                            "Sixteen-bit vertex colors widened to FLOAT_COLOR; float32 round-trips every 16-bit value and mt_color_encoding keeps the source encoding.")
                    });
                    rows.Add(Row(target, "color/shading", ModelFidelityOutcome.Exact,
                        BlendReasonCodes.ColorShadingGraph,
                        "Vertex-color shading multiplies in the declared color space through the sRGB curve node group."));
                }

                rows.Add(primitive.NormalMode == SceneNormalMode.Flat
                    ? Row(target, "normals", ModelFidelityOutcome.Exact, BlendReasonCodes.NormalsFlat,
                        "Flat shading; normals derive from each polygon.")
                    : Row(target, "normals", ModelFidelityOutcome.Exact, BlendReasonCodes.NormalsCustom,
                        F(
                            $"Authored normals ({primitive.NormalProvenance?.Kind.ToString() ?? "provenance undeclared"}{(primitive.NormalProvenance?.RuleId is { } rule ? ", " + Clip(rule) : "")}) set as custom normals and kept exactly in the corner attribute mt_source_normal.")));
                if (primitive.Tangents is not null)
                    rows.Add(Row(target, "tangents", ModelFidelityOutcome.Metadata, BlendReasonCodes.TangentsAttribute,
                        "Authored tangents carried as the named attribute mt_source_tangent; Blender derives shading tangents from the UV map."));
                for (var attribute = 0; attribute < primitive.Attributes.Count; attribute++)
                {
                    var stream = primitive.Attributes[attribute];
                    var (outcome, reason, type) = ClassifyAttribute(stream);
                    rows.Add(Row(target, F($"attributes/{attribute}"), outcome, reason,
                        F(
                            $"Attribute '{Clip(stream.Name)}' ({Clip(stream.Semantic)}, {stream.Domain}, {stream.ComponentType} x{stream.Components}{(stream.Normalized ? " normalized" : "")}, {stream.Count} tuples) as {type}.")));
                }

                if (primitive.Purpose != ScenePrimitivePurpose.Render)
                    rows.Add(Row(target, "purpose", ModelFidelityOutcome.Metadata, BlendReasonCodes.PrimitivePurpose,
                        F(
                            $"Purpose {primitive.Purpose} kept in the manifest and mt_native; the geometry is created as an ordinary mesh object.")));
                if (primitive.SkinInfluences is { } influences)
                {
                    if (influences.Granny2FourWeightBytes is not null)
                    {
                        rows.Add(BlendNativeFidelity.Pending(target, "skin/vertexGroups",
                            "Original raw four-byte groups require complete native position and normal comparison before their emitted grouping can be assessed."));
                        rows.Add(BlendNativeFidelity.Pending(target, "skin/weightSum",
                            "Original raw weights require complete comparison against native grouping and modifier normalization; ordinary near-one weight admission does not establish this source arithmetic."));
                    }
                    else
                    {
                        rows.Add(Row(target, "skin/vertexGroups", ModelFidelityOutcome.Exact,
                            BlendReasonCodes.SkinVertexGroups,
                            F($"{influences.InfluencesPerVertex} influence lanes per vertex as vertex-group weights.")));
                        var lowered = lanes.Primitive(meshIndex, primitiveIndex);
                        rows.Add(WeightSumRow(target, primitive, lowered?.Emitted ?? influences, cancellationToken));
                        if (lowered is { IsLowered: true })
                            rows.Add(LaneLoweringRow(target, primitive, lowered,
                                laneEvidence.GetValueOrDefault((meshIndex, primitiveIndex)),
                                outputScale, rootScale));
                    }
                }

                for (var targetIndex = 0; targetIndex < primitive.MorphTargets.Count; targetIndex++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var morph = primitive.MorphTargets[targetIndex];
                    var morphTarget = new SceneElementRef(SceneElementKind.MorphTarget, meshIndex, primitiveIndex,
                        targetIndex);
                    rows.Add(MorphPositionRow(morphTarget, primitive, morph, cancellationToken));
                    if (morph.NormalDeltas is not null)
                        rows.Add(Row(morphTarget, "normals", ModelFidelityOutcome.Degraded,
                            BlendReasonCodes.MorphNormalDeltas,
                            "Authored normal deltas have no shape-key carrier; Blender recomputes shape-key normals."));
                    if (morph.TangentDeltas is not null)
                        rows.Add(Row(morphTarget, "tangents", ModelFidelityOutcome.Degraded,
                            BlendReasonCodes.MorphTangentDeltas,
                            "Authored tangent deltas have no shape-key carrier."));
                }
            }
        }
    }

    /// <summary>Classifies an attribute by component storage, tuple size and normalization for a Blender named attribute.</summary>
    /// <returns>The outcome, reason code and destination type description, or the unsupported-storage explanation.</returns>
    private static (ModelFidelityOutcome, string, string) ClassifyAttribute(SceneAttributeStream stream)
    {
        return (stream.ComponentType, stream.Components) switch
        {
            (SceneAttributeComponentType.Float32, 1) => (ModelFidelityOutcome.Exact, BlendReasonCodes.AttributeNamed,
                "FLOAT"),
            (SceneAttributeComponentType.Float32, 2) => (ModelFidelityOutcome.Exact, BlendReasonCodes.AttributeNamed,
                "FLOAT2"),
            (SceneAttributeComponentType.Float32, 3) => (ModelFidelityOutcome.Exact, BlendReasonCodes.AttributeNamed,
                "FLOAT_VECTOR"),
            (SceneAttributeComponentType.Float32, 4) => (ModelFidelityOutcome.Exact, BlendReasonCodes.AttributeNamed,
                "FLOAT_COLOR"),
            (SceneAttributeComponentType.Int32, 1) => (ModelFidelityOutcome.Exact, BlendReasonCodes.AttributeNamed,
                "INT"),
            (SceneAttributeComponentType.Int32, 2) => (ModelFidelityOutcome.Exact, BlendReasonCodes.AttributeNamed,
                "INT32_2D"),
            (SceneAttributeComponentType.Int8, 1) => (ModelFidelityOutcome.Exact, BlendReasonCodes.AttributeNamed,
                "INT8"),
            (SceneAttributeComponentType.UInt8, 4) when stream.Normalized => (ModelFidelityOutcome.Exact,
                BlendReasonCodes.AttributeNamed, "BYTE_COLOR"),
            (SceneAttributeComponentType.UInt8 or SceneAttributeComponentType.Int16
                or SceneAttributeComponentType.UInt16, 1) =>
                (ModelFidelityOutcome.Converted, BlendReasonCodes.AttributeWidened,
                    "INT (widened without changing values)"),
            (SceneAttributeComponentType.Int16 or SceneAttributeComponentType.UInt16, 2) =>
                (ModelFidelityOutcome.Converted, BlendReasonCodes.AttributeWidened,
                    "INT32_2D (widened without changing values)"),
            _ => (ModelFidelityOutcome.Degraded, BlendReasonCodes.AttributeUnrepresentable,
                "no Blender attribute type; the stream stays in the package only")
        };
    }

    /// <summary>
    ///     Measures the weight sums of the lanes the package writes (<see cref="BlendSkinLaneLowering" />), which are
    ///     the document's lanes except where the lane-lowering row says otherwise.
    /// </summary>
    private static ModelFidelityRow WeightSumRow(SceneElementRef target, ScenePrimitive primitive,
        SceneSkinInfluences influences, CancellationToken cancellationToken)
    {
        double deviation = 0;
        var stride = influences.InfluencesPerVertex;
        for (var vertex = 0; vertex < primitive.Vertices.Count; vertex++)
        {
            if ((vertex & 1023) == 0) cancellationToken.ThrowIfCancellationRequested();
            double sum = 0;
            for (var lane = 0; lane < stride; lane++) sum += influences.Weights[vertex * stride + lane];
            deviation = Math.Max(deviation, Math.Abs(sum - 1));
        }

        if (deviation == 0)
            return Row(target, "skin/weightSum", ModelFidelityOutcome.Exact, BlendReasonCodes.WeightsNormalized,
                "Every vertex's weights sum to one.", BlendFidelityBounds.Weight(0));
        if (deviation <= BlendFidelityBounds.WeightMaximum)
            return Row(target, "skin/weightSum", ModelFidelityOutcome.Approximated,
                BlendReasonCodes.WeightsRenormalized,
                F(
                    $"Weight sums deviate from one by at most {deviation:R}; the armature modifier normalizes at deform time."),
                BlendFidelityBounds.Weight(deviation));
        return Row(target, "skin/weightSum", ModelFidelityOutcome.Degraded, BlendReasonCodes.WeightsUnnormalized,
            F(
                $"Weight sums deviate from one by up to {deviation:R}, above the weight bound; the source weights are stored as authored."),
            BlendFidelityBounds.Weight(deviation));
    }

    /// <summary>Reports the explicit lane lowering of one primitive and its measured skinned displacement.</summary>
    /// <param name="target">The primitive.</param>
    /// <param name="primitive">Its source.</param>
    /// <param name="lowered">What the lowering changed.</param>
    /// <param name="evidence">The displacement measurement, or null when none was made.</param>
    /// <param name="outputScale">The output scale, which scales the static rest-pose position allowance.</param>
    /// <param name="rootScale">Source meters per unit times the output scale.</param>
    /// <returns>Approximated within the bound, Degraded above it or when nothing could be measured.</returns>
    /// <remarks>
    ///     <para>
    ///         With a written clip, the bound is the displacement in output meters, measured at the poses Blender shows
    ///         (<see cref="BlendSkinLaneDisplacement" />); the allowance is scale-relative, 2^-11 of the model's rest extent
    ///         (<see cref="BlendFidelityBounds.SkinDisplacementExtentRatio" />, about 0.94 px when the model fills a 1,920 px
    ///         frame), framed by what the package shows (<see cref="BlendSkinLaneDisplacement.Frames" />), and a larger
    ///         displacement is stated as Degraded, never refused. The text states the model's rest extent, the
    ///         displacement as a fraction of it and in pixels of such a frame, and the primitive's own skinned rest extent.
    ///         The
    ///         ratio is independent of the output scale and the source units, which scale the displacement and the extent
    ///         alike. When nothing was measured the extent is unknown, so the row states an allowance of 0 m.
    ///     </para>
    ///     <para>
    ///         Without one (a static document, or a document written without native animation), the rest pose is the only
    ///         pose measured, and there the displacement r (p_z - p) of a dropped weight r is near zero by construction
    ///         whatever r
    ///         is, while the armature the package carries can be posed anywhere in Blender. A rest-pose distance therefore
    ///         bounds
    ///         nothing, and the bound is the pose-independent one the lanes themselves give: the skin weight moved between
    ///         joints
    ///         (<see cref="BlendSkinPrimitiveLanes.MaximumMovedWeight" />) against the writer's weight bound of one eight-bit
    ///         step
    ///         (<see cref="BlendFidelityBounds.WeightMaximum" />). The rest-pose distance is still stated, and the row is
    ///         Degraded
    ///         when it exceeds the position bound (a bind that differs from the rest pose).
    ///     </para>
    /// </remarks>
    private static ModelFidelityRow LaneLoweringRow(SceneElementRef target, ScenePrimitive primitive,
        BlendSkinPrimitiveLanes lowered,
        SceneSkinLaneEvidence? evidence, double outputScale, double rootScale)
    {
        var reason = lowered.SignedVertices.Count != 0
            ? BlendReasonCodes.WeightsSignedEngineLane
            : BlendReasonCodes.WeightsWeldedLaneChoice;
        var text = new StringBuilder();
        var count = primitive.Vertices.Count;
        if (lowered.SignedVertices.Count != 0)
            text.Append(F(
                $"{lowered.SignedVertices.Count} of {count} vertices carry a negative (signed) lane on a joint none of their positive lanes uses, and their lanes, the signed lane included, sum to one within the unchanged Float32 tolerance of 2^-17 per positive lane. Blender stores no negative vertex-group weight, so each such lane is written as weight 0 and the vertex's positive lanes are rescaled by the reciprocal of their binary64 sum (then Float32), so the written lanes sum to one within Float32 rounding; the largest dropped weight is {lowered.MaximumDroppedWeight:R}. "));
        if (lowered.WeldedVertices.Count != 0)
            text.Append(F(
                $"{lowered.WeldedVertices.Count} welded copies of a shared source point, whose lanes differ from the point's first copy only by a weight of at most {lowered.MaximumTransfer:R} moved between two joints (at most {BlendSkinLaneLowering.MaximumWeldTransfer:R}, 3 x 2^-13, the largest engine residual measured on a seam), take the first copy's written lanes, because a welded Blender vertex holds one set of vertex-group weights. "));
        text.Append(F(
            $"The largest skin weight moved between joints on one vertex, from its source lanes applied as stored to its written lanes divided by their sum, is {lowered.MaximumMovedWeight:R}. "));
        if (evidence is not { IsMeasured: true } measure)
        {
            text.Append(F(
                $"The displacement could not be measured ({(evidence?.Failure is { } failure ? Clip(failure) : "no skinned node places the primitive")}), so no bound is claimed, and without the model's rest extent the allowance (2^-11 of that extent) is stated as 0 m; the lanes are still written as described."));
            return Row(target, "skin/laneLowering", ModelFidelityOutcome.Degraded, reason, text.ToString(),
                BlendFidelityBounds.SkinDisplacement(0));
        }

        var extent = measure.RestExtent is { } rest ? rest * rootScale : 0;
        var displacement = measure.MaximumDistance!.Value * rootScale;
        if (measure.PoseCount == 1)
        {
            // The static rule is unchanged by the scale-relative allowance: the moved weight is the bound, and the rest-pose
            // distance must stay within the writer's absolute position bound.
            var allowance = BlendFidelityBounds.PositionMaximumMeters * outputScale;
            var moved = lowered.MaximumMovedWeight;
            var restWithin = displacement <= allowance;
            var restOutcome = moved <= BlendFidelityBounds.WeightMaximum && restWithin
                ? ModelFidelityOutcome.Approximated
                : ModelFidelityOutcome.Degraded;
            text.Append(F(
                $"No clip is written, so the rest pose is the only pose measured, and there the displacement of a moved weight is near zero by construction whatever the weight; the armature can still be posed in Blender. The bound is therefore the moved weight itself, against the writer's weight bound of one eight-bit step ({BlendFidelityBounds.WeightMaximum:R}): at any pose an affected vertex moves by at most that weight times the largest distance between the positions its joints' matrices give it"));
            text.Append(extent > 0
                ? F(
                    $" ({moved * extent:R} m where they separate by the primitive's skinned rest extent of {extent:R} m). ")
                : ". ");
            text.Append(F(
                $"At the rest pose, measured against the source's own lanes (signed lanes applied as stored) through ScenePoseEvaluator joint matrices with Blender's division by the written weight sum, the displacement is {displacement:R} m, "));
            text.Append(restWithin
                ? F($"within the writer's position bound of {allowance:R} m. ")
                : F(
                    $"above the writer's position bound of {allowance:R} m (the bind is not the rest pose), so the row is Degraded. "));
            if (moved > BlendFidelityBounds.WeightMaximum)
                text.Append("The moved weight exceeds the weight bound, so the row is Degraded. ");
            text.Append(restOutcome == ModelFidelityOutcome.Approximated
                ? "The lanes are written as described."
                : "The lanes are still written as described.");
            return Row(target, "skin/laneLowering", restOutcome, reason, text.ToString(),
                new ModelFidelityBounds("skin weight moved between joints", "1", BlendFidelityBounds.WeightMaximum,
                    moved));
        }

        var model = measure.ModelRestExtent is { } modelRest ? modelRest * rootScale : 0;
        var bounds = BlendFidelityBounds.SkinDisplacement(model, displacement);
        var outcome = bounds.IsWithinLimit ? ModelFidelityOutcome.Approximated : ModelFidelityOutcome.Degraded;
        text.Append(F(
            $"Measured against the source's own lanes (signed lanes applied as stored) through ScenePoseEvaluator joint matrices at {measure.PoseCount} poses (the rest pose, and every 1/{BlendAnimationAdmission.FramesPerSecond} s frame and channel key time of each written clip), with Blender's division by the written weight sum: the largest displacement is {displacement:R} m"));
        text.Append(model > 0
            ? F(
                $", {displacement / model:R} of the model's rest extent of {model:R} m (the bounding-box diagonal at the rest pose of every render primitive the package shows in its one Blender scene under the layer selection, NoDraw nodes and primitives whose material culls both faces left out), {displacement / model * 1920:R} px when the model fills a 1,920 px frame")
            : ", and the model has no rest extent (the package shows no render primitive under the layer selection)");
        text.Append(extent > 0 ? F($"; the primitive's own skinned rest extent is {extent:R} m. ") : ". ");
        text.Append(F(
            $"The allowance is 2^-11 of the model's rest extent, {bounds.MaximumError:R} m (0.9375 px of such a frame). "));
        text.Append(outcome == ModelFidelityOutcome.Approximated
            ? "The displacement is within it."
            : "The displacement exceeds it; the lanes are still written as described.");
        return Row(target, "skin/laneLowering", outcome, reason, text.ToString(), bounds);
    }

    /// <summary>Reports morph positions as unchanged absolute coordinates, exact integral sums or bounded float32 sums.</summary>
    /// <remarks>Relative positions scan the base and delta components with cancellation; absolute positions need no sum.</remarks>
    private static ModelFidelityRow MorphPositionRow(SceneElementRef target, ScenePrimitive primitive,
        SceneMorphTarget morph,
        CancellationToken cancellationToken)
    {
        if (morph.AbsolutePositions is not null)
            return Row(target, "positions", ModelFidelityOutcome.Exact, BlendReasonCodes.MorphAbsolute,
                F($"Absolute positions of '{Clip(morph.Name)}' become shape-key coordinates unchanged."));
        if (IsIntegerSum(primitive.Vertices, morph.PositionDeltas, cancellationToken))
            return Row(target, "positions", ModelFidelityOutcome.Converted, BlendReasonCodes.MorphRelativeInteger,
                F($"Integer base positions and deltas of '{Clip(morph.Name)}' below 2^24 sum exactly in float32."));
        return Row(target, "positions", ModelFidelityOutcome.Approximated, BlendReasonCodes.MorphRelativeSum,
            F(
                $"Deltas of '{Clip(morph.Name)}' added to the base in float32; a correctly rounded sum is within 0.5 ulp per component."),
            BlendFidelityBounds.Morph(BlendFidelityBounds.MorphMaximumUlp));
    }

    /// <summary>Whether every base position and delta is integral and every sum stays below 2^24 in magnitude.</summary>
    private static bool IsIntegerSum(IReadOnlyList<SceneVertex> vertices, IReadOnlyList<Vector3> deltas,
        CancellationToken cancellationToken)
    {
        if (deltas.Count != vertices.Count) return false;
        for (var index = 0; index < vertices.Count; index++)
        {
            if ((index & 1023) == 0) cancellationToken.ThrowIfCancellationRequested();
            var position = vertices[index].Position;
            var delta = deltas[index];
            if (!IsIntegerComponent(position.X, delta.X) || !IsIntegerComponent(position.Y, delta.Y) ||
                !IsIntegerComponent(position.Z, delta.Z))
                return false;
        }

        return true;
    }

    /// <summary>Tests that both float inputs are integral and their double-precision sum has magnitude below 2^24.</summary>
    private static bool IsIntegerComponent(float position, float delta)
    {
        double basis = position, change = delta;
        return basis == Math.Floor(basis) && change == Math.Floor(change) &&
               Math.Abs(basis + change) < IntegerMorphLimit;
    }

    /// <summary>Records existing bind handling or a measured near-rigid static projection, retaining every original matrix.</summary>
    /// <param name="document">The validated source, including all skinned instances and hierarchy.</param>
    /// <param name="options">Output scale used by the positional budget.</param>
    /// <param name="rootScale">Source meters per unit multiplied by output scale, used by legacy diagnostics.</param>
    /// <param name="nativeAnimation">Selects full affine animated helpers instead of static rest preparation.</param>
    /// <param name="lanes">
    ///     The lanes the package writes (<see cref="BlendSkinLaneLowering" />), which the bind measurements
    ///     read, so they describe the lanes Blender deforms with.
    /// </param>
    /// <param name="rows">The feature rows receiving one bind classification per skin.</param>
    /// <param name="cancellationToken">Cancels hierarchy, joint and influenced-vertex analysis.</param>
    /// <returns>Skin-ordered projection decisions; null retains the existing rigid, singular or affine-helper path.</returns>
    private static ReadOnlyCollection<BlendBindProjection?> AddSkinRows(ModelDocument document,
        ModelConvertOptions options, double rootScale,
        bool nativeAnimation, BlendSkinLaneLowering lanes, List<ModelFidelityRow> rows,
        CancellationToken cancellationToken)
    {
        var projections = new BlendBindProjection?[document.Skins.Count];
        for (var index = 0; index < document.Skins.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var skin = document.Skins[index];
            var target = new SceneElementRef(SceneElementKind.Skin, index);
            if (nativeAnimation)
            {
                rows.Add(Row(target, "bind", ModelFidelityOutcome.Converted, BlendReasonCodes.BindAnimatedAffine,
                    F(
                        $"Animated skin '{Clip(skin.Name)}' retains full source bind matrices on native helpers composed against Blender's stored bone rests. World-space constraints preserve joint transforms, inherited scale and affine remainders; complete admitted weights are deformed after morphs. Matrix storage and evaluation retain native floating-point rounding; static rest projection is not used.")));
                continue;
            }

            if (skin.BindMode == SceneSkinBindMode.JointLocalIdentity)
            {
                rows.Add(Row(target, "bind", ModelFidelityOutcome.Exact, BlendReasonCodes.BindJointLocalIdentity,
                    F(
                        $"Joint-local identity skin '{Clip(skin.Name)}' with {skin.JointNodeIndices.Count} joints{(skin.InverseBindMatrices.Count == 0 ? " and no inverse binds" : " and identity inverse binds")}: the static package retains joint-derived rests and identity-bind helpers. mt_bind = jointLocalIdentity.")));
                continue;
            }

            if (BlendBindProjectionAnalysis.TryCreate(document, index, options.Scale, lanes, cancellationToken) is
                { } projection)
            {
                projections[index] = projection;
                rows.Add(Row(target, "bind", ModelFidelityOutcome.Approximated, BlendReasonCodes.BindProjected,
                    F(
                        $"Near-rigid binds of '{Clip(skin.Name)}' use explicit orthonormalized rest matrices with a modeled static world-position error of {projection.MaximumErrorMeters:R} m. Original inverse binds remain in mt_bind_matrices. Blender must measure actual evaluated positions within {projection.MaximumAllowedErrorMeters:R} m before saving; posed error is not established."),
                    BlendFidelityBounds.Position(options.Scale, projection.MaximumErrorMeters)));
                continue;
            }

            var analysis = BlendBindAnalysis.Analyze(document, index, lanes, cancellationToken);
            if (analysis.Singular)
            {
                rows.Add(Row(target, "bind", ModelFidelityOutcome.Degraded, BlendReasonCodes.BindSingular,
                    F(
                        $"Skin '{Clip(skin.Name)}' has a singular inverse bind matrix with no bind pose; the exact matrices stay in mt_bind.")));
                continue;
            }

            if (analysis.Rigid)
            {
                rows.Add(Row(target, "bind", ModelFidelityOutcome.Exact, BlendReasonCodes.BindRigid,
                    F(
                        $"All {skin.JointNodeIndices.Count} inverse binds of '{Clip(skin.Name)}' are rigid within {BlendBindAnalysis.RigidTolerance:R} and become bone rest poses; the exact matrices stay in mt_bind.")));
                continue;
            }

            rows.Add(Row(target, "bind", ModelFidelityOutcome.Degraded, BlendReasonCodes.BindHelperEmpty,
                F(
                    $"Non-rigid binds of '{Clip(skin.Name)}' retain the full affine remainder on helper empties and exact matrices in mt_bind_matrices. Blender constraint evaluation has no established output-space error bound; the axis-scale decomposition's rest residual of {analysis.MaximumResidual * rootScale:R} m is not used as that bound."),
                BlendFidelityBounds.Position(options.Scale)));
        }

        return Array.AsReadOnly(projections);
    }

    /// <summary>
    ///     Reports Blender's armature normalization of admitted animated skins whose Float32 weight sums are not exactly
    ///     one.
    /// </summary>
    /// <param name="document">The validated source.</param>
    /// <param name="nativeAnimation">Whether native animated armatures are built; static skins keep the weight-sum row only.</param>
    /// <param name="rows">Receives one approximation row per affected primitive.</param>
    /// <param name="cancellationToken">Cancels the weight scan.</param>
    /// <remarks>
    ///     The sums are those of the lanes the package writes (<see cref="BlendSkinLaneLowering" />). Blender divides
    ///     each deformation by the vertex's written weight sum s, while those lanes applied as written do not divide, so the
    ///     evaluated armature-space position is theirs divided by s: a relative change of |1 - 1/s| that does not depend on
    ///     the pose. The written lanes are the document's own except where a skin/laneLowering row reports the
    ///     source-to-written
    ///     change and measures it.
    /// </remarks>
    private static void AddAnimatedWeightRows(ModelDocument document, bool nativeAnimation, List<ModelFidelityRow> rows,
        CancellationToken cancellationToken)
    {
        if (!nativeAnimation) return;
        foreach (var normalization in BlendAnimationSkinAdmission.Create(document, cancellationToken)
                     .WeightNormalizations)
        {
            cancellationToken.ThrowIfCancellationRequested();
            rows.Add(Row(
                new SceneElementRef(SceneElementKind.Primitive, normalization.MeshIndex, normalization.PrimitiveIndex),
                "skin/weightNormalization", ModelFidelityOutcome.Approximated,
                BlendReasonCodes.WeightsArmatureNormalized,
                F(
                    $"The written Float32 weights of {normalization.VertexCount} vertices sum within {normalization.MaximumSumDeviation:R} of one, inside the admitted Float32 storage tolerance of 64 ulps of 1.0 per positive lane (never more than 2^-12). Blender's armature modifier divides each vertex's deformation by its written weight sum s, while those lanes applied as written do not divide, so each deformed armature-space position (measured from the conversion root's origin) differs from theirs by the relative factor |1 - 1/s|, at most {normalization.MaximumRelativePositionError:R} here, in every pose. The written lanes are the document's own, except where this primitive's skin/laneLowering row reports the change from the source lanes and its measured displacement; native Float32 evaluation is separate."),
                new ModelFidelityBounds(
                    "skinned armature-space position change relative to its distance from the conversion root", "ratio",
                    BlendAnimationSkinAdmission.MaximumRelativePositionError,
                    normalization.MaximumRelativePositionError)));
        }
    }

    /// <summary>
    ///     Reports node presentation and all-phase hierarchy bounds without changing source transforms or clip
    ///     identities.
    /// </summary>
    /// <param name="document">The unchanged source.</param>
    /// <param name="nativeAnimation">Whether native animation requires direct matrix layout.</param>
    /// <param name="optionScale">The selected scale used by the actual conversion root.</param>
    /// <param name="rows">The source-indexed report receiving complete bounds or explicit limitations.</param>
    /// <param name="nativeLayout">
    ///     The proposed native layout, whose transform evidence remains pending until write-time
    ///     preparation.
    /// </param>
    /// <param name="linearTargets">
    ///     Linear-slot targets, whose object TRS is their written components and whose shared linear-rest rows replace the
    ///     transform row; untargeted linear-slot nodes keep the matrix rows.
    /// </param>
    /// <param name="cancellationToken">Cancels local and hierarchy certification and node reporting.</param>
    private static void AddNodeRows(ModelDocument document, bool nativeAnimation, double optionScale,
        List<ModelFidelityRow> rows,
        BlendNativeHierarchyLayout? nativeLayout, IReadOnlyList<int> linearTargets, CancellationToken cancellationToken)
    {
        var worlds = nativeLayout is null ? WorldMatrices(document) : Array.Empty<Matrix4x4>();
        var world = nativeLayout is null
            ? BlendWorldComposition.Analyze(document, optionScale, cancellationToken)
            : null;
        var targets = new HashSet<int>(linearTargets);
        for (var index = 0; index < document.Nodes.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var node = document.Nodes[index];
            var target = new SceneElementRef(SceneElementKind.Node, index);
            if (!node.Visible)
                rows.Add(Row(target, "visibility/rest", ModelFidelityOutcome.Converted, BlendReasonCodes.NodeHiddenRest,
                    "Authored hidden rest is retained on the transform controller. Native visibility drivers hide its geometry and descendants; animation can change the local value and restores this rest between clips."));
            if (nativeLayout is not null)
            {
                rows.Add(BlendNativeFidelity.Pending(target, "transform",
                    "The selected mixed native layout requires complete write-time source and destination comparison."));
                rows.Add(BlendNativeFidelity.Pending(target, "transform/world-composition",
                    "True rest and every original clip require independent complete hierarchy comparison under the selected native layout."));
            }
            else
            {
                var ordinaryWorld =
                    world ?? throw new InvalidOperationException("Ordinary hierarchy admission is missing.");
                // A target's matrix branch would describe a direct or shear-residual layout the importer does not build.
                if (!targets.Contains(index))
                    rows.Add(TransformRow(target, node, nativeAnimation || ordinaryWorld.Proof is not null,
                        ordinaryWorld.Proof is not null));
                if (ordinaryWorld.Limitations.TryGetValue(index, out var worldLimitation))
                    rows.Add(Row(target, "transform/world-composition", ModelFidelityOutcome.Degraded,
                        BlendReasonCodes.NodeWorldCompositionUnsupported, worldLimitation));
                else if (ordinaryWorld.Proof is { } proof)
                    rows.Add(Row(target, "transform/world-composition", ModelFidelityOutcome.Approximated,
                        BlendReasonCodes.NodeWorldCompositionBounded,
                        F(
                            $"The complete rest phase and all {proof.PhaseCount - 1} original clips have an analytic output-space matrix bound. True rest is restored for absent tracks. Qualified source parent arithmetic is completed before ideal output conversion; Blender executes identity basis times parent-inverse times its actual parent world. The bound includes every local source/clock/native-curve loss, hierarchy amplification and Float32 products, and the output root's component allowance verified before save. It covers independent clip playback, not action blending, skins, vertices or pixels. Raw source policies and controls remain retained."),
                        new ModelFidelityBounds(
                            "maximum absolute output-space world matrix-component error over rest and every clip",
                            "matrix-component", proof.MaximumAbsoluteComponentErrors[index],
                            proof.MaximumAbsoluteComponentErrors[index])));
            }

            if (node.Role is { } role && role != SceneNodeRole.Transform)
                rows.Add(Row(target, "role", ModelFidelityOutcome.Metadata, BlendReasonCodes.NodeRole,
                    F($"Role {role} kept as mt_role; the object is created like any other node.")));
            if (node.Presentation is { } presentation)
                rows.Add(Row(target, "presentation", ModelFidelityOutcome.Metadata,
                    BlendReasonCodes.PresentationProperties,
                    F(
                        $"Sky {presentation.IsSky}{(presentation.Flipbook is { } frame ? ", flipbook '" + Clip(frame.GroupIdentity) + "' frame " + frame.FrameIndex.ToString(CultureInfo.InvariantCulture) + " of " + frame.FrameCount.ToString(CultureInfo.InvariantCulture) : "")} kept as mt_presentation; offsets stay world-space under the scaled root.")));
            if (node.Billboard is { } billboard)
            {
                if (BlendBillboardConstraints.ExtendedKind(billboard) is var typedKind &&
                    typedKind != BlendTypedBillboardKind.None)
                    AddTypedBillboardRows(rows, target, billboard, typedKind);
                else if (BlendBillboardConstraints.RequiresFacingLowering(billboard))
                    rows.Add(Row(target, "billboard", ModelFidelityOutcome.Degraded,
                        BlendReasonCodes.BillboardUnresolved,
                        F(
                            $"The declared axis frame, reflection, distance fallback or roll has no supported extended construction for these directions and rules. No legacy facing constraint is substituted; the declaration remains in mt_billboard. {UnfacedCard}"),
                        BlendFidelityBounds.BillboardOrientation()));
                else if (billboard.Aim is not { } aim)
                    rows.Add(Row(target, "billboard", ModelFidelityOutcome.Degraded,
                        BlendReasonCodes.BillboardUnresolved,
                        F(
                            $"Unresolved billboard mode {billboard.RawMode}: no constraint; the raw mode stays in mt_native. {UnfacedCard}"),
                        BlendFidelityBounds.BillboardOrientation()));
                else if (billboard.Rigid is not { } rigid)
                    rows.Add(Row(target, "billboard", ModelFidelityOutcome.Degraded,
                        BlendReasonCodes.BillboardUnresolved,
                        F(
                            $"Billboard aim {aim} with an unresolved rotation policy: no constraint; the state stays in mt_native. {UnfacedCard}"),
                        BlendFidelityBounds.BillboardOrientation()));
                else if (!BillboardIsExact(billboard, aim, rigid, worlds[index]))
                    rows.Add(Row(target, "billboard", ModelFidelityOutcome.Degraded,
                        BlendReasonCodes.BillboardApproximated,
                        F(
                            $"Aim {aim}, {(rigid ? "non-minimized" : "minimum-arc")} rotation{(billboard.LockedAxis is null ? "" : " with a locked axis")}: the importer approximates it with a damped or locked track, or cannot place it; the exact state stays in mt_billboard. {UnfacedCard}"),
                        BlendFidelityBounds.BillboardOrientation()));
                else
                    rows.Add(Row(target, "billboard", ModelFidelityOutcome.Converted,
                        BlendReasonCodes.BillboardConstraint,
                        F(
                            $"Aim {aim}, {(rigid ? "non-minimized" : "minimum-arc")} rotation{(billboard.LockedAxis is { } axis ? ", locked axis (" + axis.X.ToString("R", CultureInfo.InvariantCulture) + ", " + axis.Y.ToString("R", CultureInfo.InvariantCulture) + ", " + axis.Z.ToString("R", CultureInfo.InvariantCulture) + ")" : "")} as a constraint toward mt_billboard_target; the stored rest pose differs and the aim is reproduced at evaluation.")));
                if (billboard.Anchor != Vector3.Zero)
                    rows.Add(Row(target, "billboard/anchor", ModelFidelityOutcome.Converted,
                        BlendReasonCodes.BillboardAnchorConstraint,
                        F(
                            $"Anchor ({billboard.Anchor.X:R}, {billboard.Anchor.Y:R}, {billboard.Anchor.Z:R}) in document coordinates: the presentation child's first constraint, 'mt_billboard_anchor', is a COPY_LOCATION with offset in mt_root's custom space toward the empty '.mt_anchor' placed at the anchor under mt_root, so the facing anchor stays that document offset from the sampled node origin under any animated or camera-facing basis, in Blender's Float32 constraint arithmetic.")));
            }
            else if (node.Presentation is { Billboard: not SceneBillboardMode.None } legacy)
            {
                rows.Add(Row(target, "billboard", ModelFidelityOutcome.Converted, BlendReasonCodes.BillboardConstraint,
                    F(
                        $"Legacy {legacy.Billboard} billboard as a constraint toward mt_billboard_target in the normalized +Y-up, +Z-front convention.")));
            }

            // The composition order matters only where a facing constraint may exist and something can animate under it;
            // an unconstrained camera-facing node's presentation child carries no facing and needs no order row.
            if (nativeLayout is null && nativeAnimation &&
                BlendBillboardConstraints.EmitsConstraint(node, worlds[index]))
                rows.Add(Row(target, "presentation/animation-order", ModelFidelityOutcome.Metadata,
                    BlendReasonCodes.BillboardAnimationOrder,
                    "The node's controller object keeps its exact transform and every action; the camera-facing constraint is on its presentation child '.mt_facing', which Blender evaluates after the animated local transforms of the node and its ancestors and before the node's children and primitives. " +
                    BillboardSchedule(node.Billboard)));
        }
    }

    /// <summary>Records implemented ideal facing separately from uncertified source, numerical and degenerate behavior.</summary>
    /// <param name="rows">The ordered report being built.</param>
    /// <param name="target">The exact source node.</param>
    /// <param name="billboard">The retained declaration and evidence.</param>
    /// <param name="kind">The implemented stock-constraint route.</param>
    private static void AddTypedBillboardRows(List<ModelFidelityRow> rows, SceneElementRef target,
        SceneBillboard billboard, BlendTypedBillboardKind kind)
    {
        var construction = kind switch
        {
            BlendTypedBillboardKind.NodeLocked =>
                "LOCKED_TRACK about the declared node axis, with live determinant-sign compensation",
            BlendTypedBillboardKind.DocumentLocked =>
                "DAMPED_TRACK toward the document-axis helper followed by LOCKED_TRACK toward the aim target",
            BlendTypedBillboardKind.PlaneNodeUp or BlendTypedBillboardKind.PositionNodeUp =>
                "LOCKED_TRACK followed by DAMPED_TRACK toward the aim target, using inherited node-up",
            BlendTypedBillboardKind.PlaneCamera =>
                "DAMPED_TRACK and LOCKED_TRACK toward two camera-frame helpers, without COPY_ROTATION",
            BlendTypedBillboardKind.PositionCameraSwung =>
                "a camera-frame DAMPED_TRACK/LOCKED_TRACK pair followed by DAMPED_TRACK toward the camera position",
            BlendTypedBillboardKind.PlaneFixedUp or BlendTypedBillboardKind.PositionFixedUp =>
                "document-up helper constraints followed by the declared facing direction",
            BlendTypedBillboardKind.PlaneMinimumArc or BlendTypedBillboardKind.PositionMinimumArc =>
                "DAMPED_TRACK from the inherited front toward the aim target",
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        var switching = billboard.PlaneFallbackCosine is not null || billboard.UnfacedDistanceSquared is not null
            ? " Declared cone and distance thresholds select constraint stacks with simple 0/1 influence drivers; no runtime Python callback or source-format constant is substituted."
            : "";
        var reflection = billboard.Reflection is null
            ? ""
            : " A separate local mirror follows facing and precedes pivot placement.";
        rows.Add(Row(target, "billboard", ModelFidelityOutcome.Converted, BlendReasonCodes.BillboardConstraint,
            F(
                $"Typed {kind}: {construction}.{switching}{reflection} The controller retains source transforms and actions; facing evaluates after its sampled world transform and before descendants. This constructs the ideal declared rule; separate evaluation rows retain its limits.")));
        rows.Add(Row(target, "billboard/evaluation", ModelFidelityOutcome.Degraded,
            BlendReasonCodes.BillboardEvaluationLimits,
            F(
                $"The stock constraints implement the declared ideal rule, but Blender Float32 arithmetic, nearly parallel axes, antipodal directions, zero or sheared bases, threshold-edge branch selection and source-specific degeneracies do not have a certified tighter bound here. Camera and source arithmetic premises are not inferred. Facing provenance: {billboard.FacingProvenance}; facing evidence excerpt (complete value retained in mt_billboard): {Clip(billboard.FacingEvidence ?? "(none)")}. PlaneFallbackEdge: {(billboard.PlaneFallbackEdge is { } edge ? edge.ToString("R", CultureInfo.InvariantCulture) : "undeclared")} radians is retained as reader evidence, not promoted to a Blender error certificate. The stated 180-degree orientation bound is the conservative worst case, not a rendered measurement."),
            BlendFidelityBounds.BillboardOrientation()));
    }

    /// <summary>Describes the source's declared scheduling evidence without inventing an engine-specific inference.</summary>
    /// <param name="billboard">The source rule, or null for a legacy presentation.</param>
    /// <returns>The schedule category and bounded evidence excerpt, or an explicit absence of an established source order.</returns>
    private static string BillboardSchedule(SceneBillboard? billboard)
    {
        return billboard is null
            ? "For a legacy presentation billboard the source engine's order is not established; facing fidelity remains separate from the Blender construction order."
            : F(
                  $"Source schedule provenance: {billboard.ScheduleProvenance}; source schedule evidence excerpt (complete value retained in mt_billboard): {Clip(billboard.ScheduleEvidence ?? "(none)")}. ") +
              (billboard.ScheduleProvenance is SceneValueProvenance.Authored or SceneValueProvenance.ReverseEngineered
                  ? "The adapter declares sampled local transforms, world composition, facing, then descendants; its evidence is retained independently from numerical validation."
                  : "The matching source order is not established by this declaration; no source-engine update schedule is inferred.");
    }

    /// <summary>One clip's Degraded row for a constrained camera-facing node whose inherited basis the clip changes.</summary>
    /// <param name="target">The clip.</param>
    /// <param name="document">The validated source.</param>
    /// <param name="effect">The node, and the nearest rotated node and non-uniformly scaled strict ancestor.</param>
    /// <param name="worlds">The document's rest worlds.</param>
    /// <returns>
    ///     A Degraded row with the hypothesis-free <see cref="BlendFidelityBounds.BillboardOrientation" /> bound, whose text
    ///     says what the node's constraint does with the animated basis (overrides it, turns a node-mapped lock axis with it,
    ///     or
    ///     tracks on top of it) and that the source's composition is not established.
    /// </returns>
    private static ModelFidelityRow CameraFacingEffectRow(SceneElementRef target, ModelDocument document,
        BlendCameraFacingAnimationEffect effect, Matrix4x4[] worlds)
    {
        var node = document.Nodes[effect.Node];
        var world = worlds[effect.Node];
        var reach = effect.RotatedNode < 0 ? ""
            : effect.RotatedNode == effect.Node ? "rotates the node itself"
            : F($"rotates its ancestor node {effect.RotatedNode}");
        if (effect.ScaledAncestor >= 0)
            reach += (reach.Length == 0 ? "" : " and ") +
                     F($"scales its ancestor node {effect.ScaledAncestor} non-uniformly");
        var typedKind = node.Billboard is { } source
            ? BlendBillboardConstraints.ExtendedKind(source)
            : BlendTypedBillboardKind.None;
        var consequence = typedKind != BlendTypedBillboardKind.None
            ? F(
                $"Its version-six {typedKind} stock-constraint stack evaluates the sampled basis before descendant placement. Camera-frame, fixed-up and document-lock branches rebuild the frame; node-up, node-lock and minimum-arc branches retain their declared dependence on that basis. Any declared unfaced-distance branch retains the original basis. Near-singular or sheared bases and source-specific numerical behavior remain uncertified.")
            : BlendBillboardConstraints.ReplacesRotation(node, world)
                ? "Its presentation child's facing constraint (a legacy billboard's COPY_ROTATION, or a typed COPY_ROTATION or TRACK_TO) replaces the inherited rotation and keeps only per-axis scale magnitudes, so in Blender that animation moves and scales the card but never turns it, and any skew from an ancestor's non-uniform scale is discarded; the track itself is overridden by the facing."
                : node.Billboard is { } billboard && BlendBillboardConstraints.MayLockTrack(billboard, world)
                    ? "Its locked axis is mapped into the node frame at the rest pose (a LOCKED_TRACK about a node axis), so the animation turns the lock axis with the node: a node-local reading of an axis the source declares in document coordinates, whose frame is not established."
                    : "Its presentation child's DAMPED_TRACK applies on top of the inherited orientation, so the animation still turns the card about its tracked axis.";
        return Row(target, F($"animation/camera-facing/{effect.Node}"), ModelFidelityOutcome.Degraded,
            BlendReasonCodes.BillboardAnimatedBasis,
            F(
                $"Camera-facing node {effect.Node} ('{Clip(node.Name)}'): the clip {reach}. {consequence} {BillboardSchedule(node.Billboard)} Until the relevant basis and numerical behavior have a tighter certificate, orientation can differ by up to 180 degrees, the conservative worst-case bound; the controller retains its exact translation curve."),
            BlendFidelityBounds.BillboardOrientation());
    }

    /// <summary>Describes the actual authored-TRS, direct-matrix or decomposed static layout selected by the importer.</summary>
    /// <param name="target">The exact original node identity.</param>
    /// <param name="node">Its unchanged local declaration.</param>
    /// <param name="directMatrixLayout">
    ///     Whether native animation or a certified native hierarchy selects evaluation layout
    ///     four.
    /// </param>
    /// <param name="certifiedNativeHierarchy">
    ///     Whether every rest/clip phase uses the certified complete-matrix layout,
    ///     retaining authored TRS as metadata.
    /// </param>
    /// <returns>The corresponding local-transform fidelity row.</returns>
    private static ModelFidelityRow TransformRow(SceneElementRef target, SceneNode node, bool directMatrixLayout,
        bool certifiedNativeHierarchy)
    {
        if (certifiedNativeHierarchy && node.LocalTrs is not null)
            return Row(target, "transform", ModelFidelityOutcome.Converted, BlendReasonCodes.NodeMatrix,
                "The exact authored local matrix is stored in the object's native parent-inverse matrix with identity local components. Original translation, rotation and scale remain in the manifest and saved source metadata; no component, Euler or basis animation is admitted by this hierarchy profile.");
        if (node.LocalTrs is { } trs)
        {
            return trs.Scale.X < 0 || trs.Scale.Y < 0 || trs.Scale.Z < 0
                ? Row(target, "transform", ModelFidelityOutcome.Converted, BlendReasonCodes.NodeReflection,
                    F(
                        $"Authored scale ({trs.Scale.X:R}, {trs.Scale.Y:R}, {trs.Scale.Z:R}) carries a reflection as negative object scale."))
                : Row(target, "transform", ModelFidelityOutcome.Exact, BlendReasonCodes.NodeTrs,
                    "Authored translation, rotation and scale set directly.");
        }

        // A camera-facing node keeps its decomposed controller in every package version: its facing constraint must see an
        // unsheared basis, so a shear residual stays on the constant pivot empty below the constraint (as in a static package).
        var facing = BlendBillboardConstraints.IsCameraFacing(node);
        if (directMatrixLayout && !facing)
            return Row(target, "transform", ModelFidelityOutcome.Converted, BlendReasonCodes.NodeMatrix,
                "The complete affine matrix is stored in the object's native parent-inverse matrix with identity local components, retaining shear, reflection and singular scale.");
        var m = node.LocalTransform;
        double[] r1 = [m.M11, m.M12, m.M13];
        double[] r2 = [m.M21, m.M22, m.M23];
        double[] r3 = [m.M31, m.M32, m.M33];
        var determinant = r1[0] * (r2[1] * r3[2] - r2[2] * r3[1]) - r1[1] * (r2[0] * r3[2] - r2[2] * r3[0]) +
                          r1[2] * (r2[0] * r3[1] - r2[1] * r3[0]);
        if (determinant < 0)
            return Row(target, "transform", ModelFidelityOutcome.Converted, BlendReasonCodes.NodeReflection,
                "Authored matrix with a negative determinant carries its reflection as negative object scale.");
        return HasShear(r1, r2) || HasShear(r1, r3) || HasShear(r2, r3)
            ? Row(target, "transform", ModelFidelityOutcome.Exact, BlendReasonCodes.NodeShearParentInverse,
                facing
                    ? "Authored matrix with shear on a camera-facing node: the controller holds its decomposed translation, rotation and scale, and the shear residual is applied through the matrix_parent_inverse of the constant pivot empty '.mt_pivot' below the presentation child's facing constraint, which no action keys."
                    : "Authored matrix with shear applied through the children's matrix_parent_inverse.")
            : Row(target, "transform", ModelFidelityOutcome.Exact, BlendReasonCodes.NodeMatrix,
                facing
                    ? "Authored matrix without shear or reflection set as the camera-facing controller's decomposed local transform."
                    : "Authored matrix without shear or reflection set as the local matrix.");
    }

    /// <summary>Tests two three-component rows for nonorthogonality using a relative 1e-6 dot-product threshold.</summary>
    /// <remarks>Zero-length rows return false; callers supply arrays with at least three components.</remarks>
    private static bool HasShear(double[] a, double[] b)
    {
        var dot = a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
        var scale = Math.Sqrt((a[0] * a[0] + a[1] * a[1] + a[2] * a[2]) * (b[0] * b[0] + b[1] * b[1] + b[2] * b[2]));
        return scale > 0 && Math.Abs(dot) > 1e-6 * scale;
    }

    /// <summary>Reports complete native clips separately from unsupported legacy clips and retained source declarations.</summary>
    /// <param name="document">The immutable source after numeric admission.</param>
    /// <param name="rows">The ordered fidelity rows receiving source-indexed animation outcomes.</param>
    /// <param name="cancellationToken">Cancels between clips and source declarations.</param>
    /// <param name="preparation">The plan-owned completed SRT conversions, independent of clip labels and metadata.</param>
    /// <param name="nativeLayout">
    ///     The proposed native layout, retaining every original clip as pending until complete geometry
    ///     is established.
    /// </param>
    private static void AddAnimationRows(ModelDocument document, List<ModelFidelityRow> rows,
        BlendGrannySrtPreparation preparation, BlendNativeHierarchyLayout? nativeLayout,
        CancellationToken cancellationToken)
    {
        var skins = nativeLayout is null ? BlendAnimationSkinAdmission.Create(document, cancellationToken) : null;
        var presentation = BlendAnimationPresentationAdmission.Create(document, cancellationToken);
        Matrix4x4[]? worlds = null;
        for (var index = 0; index < document.Animations.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var clip = document.Animations[index];
            var unsupported = nativeLayout is null
                ? BlendAnimationAdmission.Unsupported(document, clip, skins!, presentation, cancellationToken)
                : BlendAnimationAdmission.UnsupportedForNative(document, clip, nativeLayout, presentation,
                    cancellationToken);
            var supported = unsupported is null;
            var effects = supported
                ? presentation.Effects(clip, cancellationToken)
                : Array.Empty<BlendCameraFacingAnimationEffect>();
            if (nativeLayout is not null)
                rows.Add(BlendNativeFidelity.Pending(new SceneElementRef(SceneElementKind.Animation, index), "clip",
                    "This complete original clip requires write-time native hierarchy and geometry comparison before numeric execution can be assessed."));
            else
                rows.Add(Row(new SceneElementRef(SceneElementKind.Animation, index), "clip",
                    supported ? ModelFidelityOutcome.Converted : ModelFidelityOutcome.Dropped,
                    supported ? BlendReasonCodes.AnimationNativeCurves : BlendReasonCodes.LaterCut1b,
                    supported
                        ? "Complete admitted channels become editable native actions on independent grids. Seconds map to Float32 frames at 32 FPS; cubic derivatives become free Bezier handles with native Float32 rounding. Animated skins retain affine inverse binds or joint-local identity, authored joint TRS including scale, and normalized complete influence lanes. Engine and renderer fidelity remain separate."
                        : F($"Clip '{Clip(clip.Name)}' is not written: {unsupported}")));
            var target = new SceneElementRef(SceneElementKind.Animation, index);
            if (effects.Count != 0)
            {
                worlds ??= WorldMatrices(document);
                foreach (var effect in effects) rows.Add(CameraFacingEffectRow(target, document, effect, worlds));
            }

            if (supported && clip.DurationSeconds is null && BlendAnimationClockCurves.HasClock(clip))
                rows.Add(WindowRow(target, clip, cancellationToken));
            if (clip.Clock is not null) rows.Add(AnimationDeclaration(target, supported, "animation/clock"));
            if (clip.Timing is not null) rows.Add(AnimationDeclaration(target, supported, "animation/timing"));
            if (clip.Events.Count != 0) rows.Add(AnimationDeclaration(target, supported, "animation/events"));
            if (clip.SourcePolicy is not null)
                rows.Add(AnimationDeclaration(target, supported, "animation/source-policy"));
            for (var track = 0; track < clip.TransformTracks.Count; track++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var channel = clip.TransformTracks[track];
                if (supported && channel.Property == SceneTransformProperty.Rotation &&
                    channel.State != SceneAnimationChannelState.NotDriven && channel.Spline is null &&
                    (channel.State != SceneAnimationChannelState.Keyed ||
                     channel.Interpolation is SceneInterpolation.Step or SceneInterpolation.Linear))
                {
                    var sampled = channel.State == SceneAnimationChannelState.Keyed &&
                                  channel.Interpolation == SceneInterpolation.Linear && channel.Times.Count > 1;
                    rows.Add(Row(target, F($"animation/transform-tracks/{track}/rotation"),
                        sampled ? ModelFidelityOutcome.Approximated : ModelFidelityOutcome.Converted,
                        BlendReasonCodes.AnimationQuaternionComponents,
                        sampled
                            ? "Source spherical interpolation becomes bounded component-LINEAR quaternion F-curves, normalized by Blender. Analytic subdivision and Float32/time allowances certify at most 0.1 degree under the documented arithmetic premise; source amplitudes and shortest-path hemisphere behavior are retained during interpolation."
                            : "Held quaternion keys are normalized without changing their orientation and bound to native quaternion F-curves.",
                        sampled
                            ? new ModelFidelityBounds("quaternion orientation", "degrees",
                                SceneQuaternionComponentConversion.MaximumAngularErrorDegrees,
                                SceneQuaternionComponentConversion.MaximumAngularErrorDegrees)
                            : null));
                }

                if (channel.Clock is not null)
                    rows.Add(AnimationDeclaration(target, supported, F($"animation/transform-tracks/{track}/clock")));
                if (channel.GrannyCurve is not null)
                    rows.Add(AnimationDeclaration(target, supported, F($"animation/transform-tracks/{track}/granny")));
                if (channel.State != SceneAnimationChannelState.Keyed)
                    rows.Add(AnimationDeclaration(target, supported, F($"animation/transform-tracks/{track}/state")));
                if (channel.State == SceneAnimationChannelState.Keyed && channel.StaticValue is not null)
                    rows.Add(AnimationDeclaration(target, supported,
                        F($"animation/transform-tracks/{track}/fallback")));
                if (channel.State == SceneAnimationChannelState.Keyed &&
                    channel.Interpolation is SceneInterpolation.Hermite or SceneInterpolation.Tbc)
                    rows.Add(AnimationDeclaration(target, supported,
                        F($"animation/transform-tracks/{track}/interpolation")));
                if (channel.Spline is not null || (channel.State == SceneAnimationChannelState.Keyed &&
                                                   channel.Interpolation == SceneInterpolation.BSpline))
                    rows.Add(AnimationDeclaration(target, supported, F($"animation/transform-tracks/{track}/spline")));
            }

            for (var track = 0; track < clip.MorphTracks.Count; track++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (clip.MorphTracks[track].Interpolation is SceneInterpolation.Hermite or SceneInterpolation.Tbc)
                    rows.Add(
                        AnimationDeclaration(target, supported, F($"animation/morph-tracks/{track}/interpolation")));
                if (clip.MorphTracks[track].Clock is not null)
                    rows.Add(AnimationDeclaration(target, supported, F($"animation/morph-tracks/{track}/clock")));
            }

            for (var track = 0; track < clip.MatrixTracks.Count; track++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var matrixNode = document.Nodes[clip.MatrixTracks[track].NodeIndex];
                if (nativeLayout is not null && clip.MatrixTracks[track].Granny2Srt is not null)
                    rows.Add(BlendNativeFidelity.Pending(target, F($"animation/matrix-tracks/{track}/components"),
                        "Raw Granny 2 controls and source clocks require complete adaptive native-key preparation and phase geometry comparison."));
                else if (supported && BlendBillboardConstraints.IsCameraFacing(matrixNode) &&
                         matrixNode.LocalTrs is null)
                    rows.Add(Row(target, F($"animation/matrix-tracks/{track}/components"),
                        ModelFidelityOutcome.Converted, BlendReasonCodes.AnimationMatrixLocation,
                        "Every key keeps the camera-facing node's rest basis, so the curve's translation lanes (M41..M43) drive the decomposed controller's location F-curves; the constant basis stays in the controller's decomposed rotation and scale and any shear residual on the constant pivot empty, never applied twice. Source endpoint and knot-selection policies are retained on representable Float32 times; discontinuities may use adjacent-float bridges."));
                else if (supported && clip.MatrixTracks[track].GrannySrt is null)
                    rows.Add(Row(target, F($"animation/matrix-tracks/{track}/components"),
                        ModelFidelityOutcome.Converted, BlendReasonCodes.AnimationMatrixComponents,
                        "The full affine curve drives native parent-inverse matrix components without TRS decomposition. Source endpoint and knot-selection policies are retained on representable Float32 times; discontinuities may use adjacent-float bridges. Bounded coefficient conversion does not establish a world-position or engine-arithmetic error bound."));
                if (clip.MatrixTracks[track].Clock is not null)
                    rows.Add(AnimationDeclaration(target, supported, F($"animation/matrix-tracks/{track}/clock")));
            }

            for (var track = 0; track < clip.PropertyTracks.Count; track++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var property = clip.PropertyTracks[track];
                if (supported)
                    rows.Add(Row(target, F($"animation/property-tracks/{track}/binding"),
                        ModelFidelityOutcome.Converted, BlendReasonCodes.AnimationPropertyBindings,
                        property.Target.Kind == ScenePropertyKind.NodeVisibility
                            ? "Native scalar actions drive inherited node visibility while transform controllers continue evaluating; clip switching restores authored local rest visibility."
                            : "Native node-tree actions drive source factors and exact texture-layer occurrences before the existing material program, across all material variants. Clip switching restores authored defaults. Existing shading and source-lighting qualification still applies."));
                if (property.Clock is not null)
                    rows.Add(AnimationDeclaration(target, supported, F($"animation/property-tracks/{track}/clock")));
            }

            if (supported)
                foreach (var curve in BlendAnimationCurves.Enumerate(clip))
                {
                    if (nativeLayout is not null && curve.MatrixTrack?.Granny2Srt is not null) continue;
                    if (curve.State == SceneAnimationChannelState.Keyed && BlendAnimationClockCurves.HasClock(curve))
                        AddClockRows(rows, target, curve, cancellationToken);
                    if (curve.Spline is not null) rows.Add(SplineRow(target, curve, cancellationToken));
                    else if (curve.TransformTrack?.GrannyCurve is not null)
                        rows.AddRange(BlendAnimationGrannyFidelity.Rows(target, curve, cancellationToken));
                    else if (curve.MatrixTrack?.GrannySrt is not null)
                        rows.AddRange(
                            BlendAnimationGrannySrtFidelity.Rows(target, curve, cancellationToken, preparation));
                    else if (BlendAnimationQuaternionCurves.IsPolynomial(curve))
                        rows.Add(QuaternionPolynomialRow(target, curve, cancellationToken));
                    else if (BlendAnimationGamebryoCurves.IsGamebryo(curve))
                        rows.Add(GamebryoRow(target, curve, cancellationToken));
                    else if (BlendAnimationGamebryoSquadCurves.IsSquad(curve))
                        rows.Add(GamebryoSquadRow(target, curve, cancellationToken));
                    if (curve.State != SceneAnimationChannelState.NotDriven &&
                        NativeOrdinateRow(target, curve, cancellationToken) is { } ordinates)
                        rows.Add(ordinates);
                    if (BlendAnimationQuaternionSigns.Applies(curve) &&
                        SignContinuityRow(target, curve, cancellationToken) is { } signs)
                        rows.Add(signs);
                }
        }
    }

    /// <summary>Reports cubic derivatives written as zero because Blender's Float32 handle ordinate rounds onto the key.</summary>
    /// <param name="target">The original animation identity.</param>
    /// <param name="curve">An admitted driven channel.</param>
    /// <param name="token">Cancels the same lowering admission validated and the package mapper writes.</param>
    /// <returns>An Approximated row bounded in units of each key's Float32 spacing, or null when no ordinate was erased.</returns>
    /// <remarks>
    ///     The row carries its count only in the text; a consumer that needs the count derives it from the package
    ///     streams (zero derivatives on active cubic spans), independently of this report.
    /// </remarks>
    private static ModelFidelityRow? NativeOrdinateRow(SceneElementRef target, BlendAnimationCurve curve,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        // Typed SRT emits LINEAR/STEP matrix lanes without cubic handle ordinates.
        if (curve.MatrixTrack?.GrannySrt is not null) return null;
        var evidence = BlendAnimationCurves.LowerNative(curve, token).Ordinates;
        if (evidence.Count == 0) return null;
        return Row(target,
            F($"animation/{curve.SourceDomain}/{curve.SourceTrack}/{curve.ComponentOffset}/native-ordinates"),
            ModelFidelityOutcome.Approximated, BlendReasonCodes.AnimationNativeOrdinates,
            F(
                $"Blender stores each cubic handle ordinate in Float32. On {evidence.Count} handle(s) the source displacement (derivative times one third of the key interval; largest {evidence.MaximumDisplacement:R} at the key at {evidence.WorstSeconds:R} s) is at most half the Float32 spacing of its key plus a binary64 tie allowance of 2^-29 of it (largest ratio {evidence.MaximumSpacingRatio:R}), so the stored ordinate equals the key whatever derivative is supplied. The package writes those derivatives as zero instead of refusing; the saved Blender curve is numerically identical. By the Bernstein convex hull the curve moves by at most that displacement, and by at most 3/8 of the larger adjacent key spacing plus the same tie allowance. Other handles keep their native Float32 rounding; engine and Blender evaluation arithmetic are separate."),
            new ModelFidelityBounds("erased native Bezier ordinate", "Float32 key spacing",
                BlendAnimationNativeOrdinates.MaximumSpacingRatio, evidence.MaximumSpacingRatio));
    }

    /// <summary>Reports retiming and prior conversion together while retaining independent output-key placement evidence.</summary>
    /// <remarks>
    ///     Where the imperceptible time tier admitted spans, their induced value error joins the retiming row's
    ///     observed error and their value at the tier's full time bound raises its declared bound, and a
    ///     <c>clock-retiming/time</c> row states the time approximation in seconds.
    /// </remarks>
    private static void AddClockRows(List<ModelFidelityRow> rows, SceneElementRef target, BlendAnimationCurve curve,
        CancellationToken token)
    {
        var output = BlendAnimationClockCurves.Lower(curve, token);
        var tier = output.TimeTier;
        var precision = output.Precision;
        var combined = precision.Combined(tier.Used ? Math.Max(output.ValueError, tier.ValueError) : output.ValueError);
        var limit = tier.Used ? Math.Max(precision.Maximum, precision.Combined(tier.ValueBound)) : precision.Maximum;
        var feature = F($"animation/{curve.SourceDomain}/{curve.SourceTrack}/{curve.ComponentOffset}/clock-retiming");
        const string description =
            "Composed source clocks drive native component curves over the clip's playback window (its authored duration, or without one the clocks' own declared window stated by the playback-window row), including intermediate Float32 mapping, negative rates and exact STEP boundaries. The bound includes prior source conversion, clock arithmetic and any explicitly bounded collapsed matrix-handle conversion. Remaining native key/handle rounding, evaluation, playback quantization and world-space amplification require separate qualification. Raw quaternion knots are not normalized or treated as spherical keys.";
        rows.Add(Row(target, feature, combined > 0 ? ModelFidelityOutcome.Approximated : ModelFidelityOutcome.Converted,
            BlendReasonCodes.AnimationClockCurves,
            tier.Used
                ? description +
                  F(
                      $" On {tier.Spans} span(s) the source clock rounds and no narrower span meets the {precision.Maximum:R} {precision.Unit} allowance, so the imperceptible time tier draws a smooth affine retime instead of held runs (the time row): the reached derivative hull times the certified time error of at most {tier.TimeErrorSeconds:R} s induces at most {tier.ValueError:R} {precision.Unit} there, and at most {tier.ValueBound:R} {precision.Unit} at the tier's full {tier.TimeBoundSeconds:R} s, which is this row's declared bound.")
                : description,
            new ModelFidelityBounds(precision.Domain, precision.Unit, limit, combined)));
        rows.Add(Row(target, feature + "/key-placement",
            output.KeyErrorUlp > 0 ? ModelFidelityOutcome.Approximated : ModelFidelityOutcome.Converted,
            BlendReasonCodes.AnimationClockCurves,
            "Clock-generated keys retain the shared independent Float32 time-placement bound. Adjacent-float discontinuity bridges are defined on representable source playback times, not arbitrary real subframes.",
            new ModelFidelityBounds("output key placement", "Float32 ULP", SceneClockConversion.MaximumKeyTimeErrorUlp,
                output.KeyErrorUlp)));
        if (tier.Used)
            rows.Add(Row(target, feature + "/time", ModelFidelityOutcome.Approximated,
                BlendReasonCodes.AnimationClockTime,
                F(
                    $"The engine evaluates this clock in Float32, so its source time is a staircase of Float32 steps around the ideal affine time. On {tier.Spans} span(s) the native curve follows the ideal affine time instead of reproducing each step: the certified difference is at most {tier.TimeErrorSeconds:R} s, within the imperceptible time tier of {tier.TimeBoundSeconds:R} s (owner ruling 2026-09-27: 2^-11 s, about 3% of a 60 Hz frame). Held runs are not used there even where they would fit the key budget. The induced channel error is on the clock-retiming row. A clock whose time error exceeds the tier keeps exact held runs or refuses."),
                new ModelFidelityBounds("source clock time: engine Float32 clock versus the exported affine time",
                    "seconds",
                    tier.TimeBoundSeconds, tier.TimeErrorSeconds)));
    }

    /// <summary>States the source of a clocked clip's window when the clip declares no duration.</summary>
    /// <param name="target">The original animation identity.</param>
    /// <param name="clip">The admitted clocked clip without an authored duration.</param>
    /// <param name="token">Cancels the clock-window traversal.</param>
    /// <returns>A conversion row naming Core's window rule, its length and what happens after it.</returns>
    /// <remarks>
    ///     The window is the clocks' own declared interval, never an inferred playback period, and is the same window
    ///     the GLB writer chooses for the clip. A clip with an authored duration keeps that duration and no such row.
    /// </remarks>
    private static ModelFidelityRow WindowRow(SceneElementRef target, SceneAnimation clip, CancellationToken token)
    {
        var window = SceneClockConversion.PlaybackWindow(clip, token);
        var seconds = BlendAnimationAdmission.Duration(clip, token);
        var rule = clip.Clock is not null
            ? "one period of the clip clock: one interval for Loop, out and back for Reverse, and until it reaches its far endpoint for Clamp; track clocks inside repeat with it"
            : window.Repeats
                ? "the smallest multiple, up to 64, of the longest repeating track-clock period that covers every track's extent (clock extents and unclocked last keys) and that every repeating period divides"
                : "the longest track extent: each clock's extent and each unclocked track's last key";
        var after = !window.Repeats
            ? "No clock repeats, so the action holds its final value after the window exactly as the source does."
            : window.Commensurate
                ? "The repeating cycle beyond the window is not played; the clocks remain in the action metadata, and a player repeating the action every window restarts every track together."
                : "The repeating track periods have no common multiple within 64 repetitions, so the window is the longest extent; a player repeating the action restarts every track together, which the source does not.";
        return Row(target, "animation/playback-window", ModelFidelityOutcome.Converted,
            BlendReasonCodes.AnimationClockWindow,
            F(
                $"The clip declares no duration, so its native playback window of {seconds:R} s is its clocks' own declared interval, not an inferred playback period: {rule}. The GLB writer uses the same window (Core SceneClockConversion.PlaybackWindow). {after}"));
    }

    /// <summary>Reports the source sampler and derived coefficient allowance separately from native runtime arithmetic.</summary>
    /// <param name="target">The original animation identity.</param>
    /// <param name="curve">The admitted source-signed Gamebryo counter-warp curve.</param>
    /// <param name="token">Cancels continuous coefficient and normalization proof.</param>
    /// <returns>An angular approximation row retaining the precise interpolation identity.</returns>
    private static ModelFidelityRow GamebryoRow(SceneElementRef target, BlendAnimationCurve curve,
        CancellationToken token)
    {
        var analysis = SceneGamebryoComponentConversion.Analyze(BlendAnimationGamebryoCurves.SourceTrack(curve), token);
        return Row(target, F($"animation/{curve.SourceDomain}/{curve.SourceTrack}/rotation"),
            ModelFidelityOutcome.Approximated, BlendReasonCodes.AnimationGamebryoQuaternion,
            "Source-signed Gamebryo counter-warp becomes native raw component curves. The continuous angular bound includes the measured source Float32 sampler, final source normalization and stored derivative conversion. It excludes native Bezier handle/runtime arithmetic, playback quantization and world-space amplification. Original keys, signs and interpolation remain source data and metadata; this does not implement Squad or engine matrix-amplitude behavior.",
            new ModelFidelityBounds("normalized Gamebryo rotation", "degrees", .1,
                analysis.MaximumAngularErrorDegrees));
    }

    /// <summary>Reports the Core Squad certificate's observed bound for native normalized component interpolation.</summary>
    /// <param name="target">The original animation identity.</param>
    /// <param name="curve">The admitted Gamebryo Squad curve, under either normalization policy.</param>
    /// <param name="token">Cancels the certificate traversal.</param>
    /// <returns>
    ///     An angular approximation row mirroring the GLB <c>animation.gamebryo-squad-converted</c> row; for the Xbox 360
    ///     estimate policy it names the sampled unit-normalization center, the hardware-estimate term and its premises.
    /// </returns>
    /// <exception cref="NotSupportedException">The track is no longer admitted by the certificate.</exception>
    private static ModelFidelityRow GamebryoSquadRow(SceneElementRef target, BlendAnimationCurve curve,
        CancellationToken token)
    {
        var analysis = BlendAnimationGamebryoSquadCurves.Analyze(curve, token);
        const string playback =
            "Consecutive keys have provably positive dot products and at least 2e-4 frame spacing at 32 FPS. It excludes native F-curve evaluation arithmetic, playback quantization and world-space amplification. Authored keys, inner points and signs remain source data; the original interpolation, normalization policy and inner points remain in action metadata.";
        var description = curve.TransformTrack?.GamebryoSquadPolicy == SceneGamebryoSquadPolicy.Xbox360Estimate
            ? F(
                $"Gamebryo Squad rotation under the Xbox 360 estimate policy becomes adaptive component-LINEAR quaternion F-curves, or a single STEP hold, every key the normalized output of the sampled unit-normalization center (the RE-24 Float32 operations with each VMX128 reciprocal-square-root estimate replaced by an exactly rounded 1/sqrt) at an exact Float32 source time; Blender normalizes during evaluation. The continuous 0.1-degree bound covers the nested normalization curve and its Float32 rounding through interval Taylor arithmetic, the preceding-segment internal key, unequal key magnitudes and output quaternion precision, also charges the slerp term Blender's normalized component interpolation does not need, so it is conservative here, and adds to every accepted leaf the hardware-estimate term, the reach of the estimate's error from the center through the outer blend (largest {analysis.MaximumEstimateDegrees:G3} degrees, also in action metadata as gamebryoSquadEstimateDegrees). {SceneGamebryoSquadCertificate.Xbox360EstimatePremise} {playback}")
            : "Gamebryo Squad rotation becomes adaptive component-LINEAR quaternion F-curves, or a single STEP hold, every key the normalized PC Float32 sampler output at an exact Float32 source time; Blender normalizes during evaluation. The continuous 0.1-degree bound covers the nested FastNormalize curve and its Float32 rounding through interval Taylor arithmetic, the preceding-segment internal key, unequal key magnitudes and output quaternion precision, and also charges the slerp term Blender's normalized component interpolation does not need, so it is conservative here. " +
              playback;
        return Row(target, F($"animation/{curve.SourceDomain}/{curve.SourceTrack}/rotation"),
            ModelFidelityOutcome.Approximated, BlendReasonCodes.AnimationGamebryoSquad, description,
            new ModelFidelityBounds("Gamebryo Squad rotation", "degrees", .1, analysis.MaximumErrorDegrees));
    }

    /// <summary>Separates raw quaternion coefficient conversion from native curve storage and evaluation arithmetic.</summary>
    /// <param name="target">The original source animation identity.</param>
    /// <param name="curve">The admitted cubic quaternion source with unchanged signs and amplitudes.</param>
    /// <param name="token">Cancels the bounded continuous coefficient proof.</param>
    /// <returns>The coefficient conversion classification and its separately scoped angular bound.</returns>
    private static ModelFidelityRow QuaternionPolynomialRow(SceneElementRef target, BlendAnimationCurve curve,
        CancellationToken token)
    {
        var analysis =
            SceneQuaternionPolynomialAdmission.Analyze(curve.Times, curve.Values, curve.Interpolation, token);
        var error = analysis.MaximumAngularErrorDegrees;
        return Row(target, F($"animation/{curve.SourceDomain}/{curve.SourceTrack}/rotation"),
            error > 0 ? ModelFidelityOutcome.Approximated : ModelFidelityOutcome.Converted,
            BlendReasonCodes.AnimationQuaternionPolynomial,
            "Raw quaternion component polynomials become native curves with unchanged source signs and amplitudes; only Hermite tangent units are converted. A separate sign-continuity row reports any keys negated after an adjacent-Float32 bridge. Normalization occurs during evaluation. The continuous coefficient bound excludes source sampling, native Bezier handle/storage/runtime arithmetic and world-space amplification; original declarations remain metadata.",
            new ModelFidelityBounds("normalized quaternion polynomial reference", "degrees", .1, error));
    }

    /// <summary>Reports the adjacent-Float32 LINEAR bridges at which later quaternion keys are negated, when there are any.</summary>
    /// <param name="target">The original animation identity.</param>
    /// <param name="curve">An admitted channel for which <see cref="BlendAnimationQuaternionSigns.Applies" /> holds.</param>
    /// <param name="token">Cancels the lowering and the key traversal.</param>
    /// <returns>A Converted row naming the number of sign changes, or null when the lowered keys need none.</returns>
    /// <remarks>
    ///     The caller selects channels with the same predicate <see cref="BlendAnimationCurves.Lower" /> uses, and the
    ///     count is taken on the same bridged buffers it continues, so the row appears exactly when the packaged values differ
    ///     from them.
    /// </remarks>
    private static ModelFidelityRow? SignContinuityRow(SceneElementRef target, BlendAnimationCurve curve,
        CancellationToken token)
    {
        var lowered = BlendAnimationCurves.LowerBridged(curve, token);
        var count = BlendAnimationQuaternionSigns.Count(lowered.Times, lowered.Values, lowered.Interpolation,
            lowered.SegmentInterpolations, token);
        if (count == 0) return null;
        return Row(target,
            F($"animation/{curve.SourceDomain}/{curve.SourceTrack}/{curve.ComponentOffset}/sign-continuity"),
            ModelFidelityOutcome.Converted, BlendReasonCodes.AnimationQuaternionSignContinuity,
            F(
                $"{count} adjacent-Float32 LINEAR bridge(s), where the value changes at one instant (a Loop wrap) and no Float32 frame lies between the two keys, join quaternion keys with a negative dot product; component interpolation between them would take the long way, through a zero-length quaternion when both keys are the same orientation. Each such bridge reverses the sign of its later key and every key after it, value and cubic tangents, so successive bridges alternate. Each key keeps its orientation, every span after a bridge keeps its normalized curve, and Blender evaluates no frame inside a bridge, so no pose the action evaluates alone at full influence changes; NLA blending at partial influence or in Combine mode depends on key signs, as it already does on source signs. Source keys, signs and interpolation remain unchanged in the document and metadata."));
    }

    /// <summary>Declares derived spline storage precision independently of native evaluation and world-space amplification.</summary>
    private static ModelFidelityRow SplineRow(SceneElementRef target, BlendAnimationCurve curve,
        CancellationToken token)
    {
        var analysis = SceneBSplineComponentConversion.Analyze(curve.Spline!, token);
        var rotation = curve.Property == "Rotation";
        var error = rotation ? SceneQuaternionBSplineAdmission.Analyze(curve.Spline!, analysis.Error, token)
                .MaximumAngularErrorDegrees
            : analysis.Error > 0 ? Math.BitIncrement(analysis.Error / analysis.Magnitude) : 0;
        var bounds = new ModelFidelityBounds(
            rotation
                ? "normalized spline reference rotation"
                : "local spline components / max(1, source control magnitude)",
            rotation ? "degrees" : "ratio", rotation ? .1 : .000001, error);
        return Row(target,
            F($"animation/{curve.SourceDomain}/{curve.SourceTrack}/{curve.ComponentOffset}/spline-conversion"),
            error > 0 ? ModelFidelityOutcome.Approximated : ModelFidelityOutcome.Converted,
            BlendReasonCodes.AnimationSplineComponents,
            "Analytic source spans become native component curves without replacing, normalizing or hemisphere-adjusting source controls, except that quaternion keys after a negative-dot adjacent-Float32 bridge are negated, which a separate sign-continuity row reports. Quaternion components normalize only during native evaluation. The coefficient/time certificate excludes native Bezier storage/evaluation arithmetic and amplification by scene transforms; original encoding remains in the source document and exact dump.",
            bounds);
    }

    /// <summary>Reports whether a source declaration accompanies an admitted clip or remains explicitly omitted.</summary>
    /// <param name="target">The original clip index, independent of duplicate labels.</param>
    /// <param name="supported">Whether the complete clip is imported as native numeric actions.</param>
    /// <param name="feature">The exact clip or ordered-track declaration being omitted.</param>
    /// <returns>A source metadata or dropped row without implying engine-policy execution.</returns>
    private static ModelFidelityRow AnimationDeclaration(SceneElementRef target, bool supported, string feature)
    {
        return Row(target, feature, supported ? ModelFidelityOutcome.Metadata : ModelFidelityOutcome.Dropped,
            supported ? BlendReasonCodes.AnimationSourceMetadata : BlendReasonCodes.LaterCut1b,
            supported
                ? "Original source declarations are retained on the action as metadata; timing does not rescale stored seconds, and events, fallback, priority and accumulation policy are not executed. Driven numeric curves are carried separately."
                : "This source declaration is not serialized because the complete clip has no implemented native Blender representation.");
    }

    /// <summary>Formats a blend equation from its source and destination terms, operation and clamp flag.</summary>
    private static string Describe(SceneBlendEquation equation)
    {
        return F(
            $"{Describe(equation.SourceFactor)}/{Describe(equation.DestinationFactor)} {equation.Operation}{(equation.Clamp ? " clamped" : "")}");
    }

    /// <summary>Formats a blend term as its invariant constant vector plus its scale vector times the input.</summary>
    private static string Describe(SceneBlendTerm term)
    {
        return F(
            $"({term.Constant.X:R},{term.Constant.Y:R},{term.Constant.Z:R},{term.Constant.W:R})+({term.Scale.X:R},{term.Scale.Y:R},{term.Scale.Z:R},{term.Scale.W:R})*{term.Input}");
    }

    /// <summary>Constructs a fidelity row from the supplied element identity, feature, outcome, reason, text and optional bound.</summary>
    private static ModelFidelityRow Row(SceneElementRef target, string featureId, ModelFidelityOutcome outcome,
        string reasonCode,
        string description, ModelFidelityBounds? bounds = null)
    {
        return new ModelFidelityRow(target, featureId, outcome, reasonCode, description, bounds);
    }

    /// <summary>Formats an interpolated report description with the invariant culture.</summary>
    private static string F(FormattableString text)
    {
        return FormattableString.Invariant(text);
    }

    /// <summary>Limits a report excerpt to its first 512 UTF-16 code units, adding an ellipsis only when truncated.</summary>
    private static string Clip(string text)
    {
        return text.Length <= ClipLength ? text : text[..ClipLength] + "...";
    }

    /// <summary>Whether <c>Python/import_model.py</c> reproduces this billboard's aim exactly.</summary>
    /// <remarks>
    ///     Mirrors <c>_typed_billboard_constraints</c>. Exact: a camera-position billboard whose locked axis, taken
    ///     into node space, lies on a node axis other than the front (a locked track); a rigid camera-plane billboard with the
    ///     default +Z front and +Y up (a world-space rotation copy); and a rigid camera-position billboard with axis-aligned
    ///     front and up, a positive up not parallel to the front and a fixed-up roll (a track-to constraint). Everything else
    ///     the importer builds is a damped-track approximation or no constraint.
    /// </remarks>
    private static bool BillboardIsExact(SceneBillboard billboard, SceneBillboardAim aim, bool rigid, Matrix4x4 world)
    {
        if (billboard.Front is not { } declaredFront || billboard.Up is not { } declaredUp) return false;
        var front = BlendBillboardConstraints.AxisOf(declaredFront);
        var up = BlendBillboardConstraints.AxisOf(declaredUp);
        if (front is null || up is null) return false;
        if (billboard.LockedAxis is { } locked)
        {
            if (aim != SceneBillboardAim.CameraPosition || !Matrix4x4.Invert(world, out var inverse)) return false;
            var lockedAxis = BlendBillboardConstraints.AxisOf(Vector3.TransformNormal(locked, inverse));
            return lockedAxis is not null && lockedAxis.Value.Axis != front.Value.Axis;
        }

        if (!rigid) return false;
        return aim switch
        {
            SceneBillboardAim.CameraPlane => front == (2, 1) && up == (1, 1),
            SceneBillboardAim.CameraPosition => up.Value.Sign > 0 && up.Value.Axis != front.Value.Axis
                                                                  && billboard.Roll == SceneBillboardRoll.FixedUp,
            _ => false
        };
    }

    /// <summary>Document-space world matrices (row-vector convention, no output root), parents before children.</summary>
    /// <param name="document">The structurally validated document.</param>
    /// <returns>One rest world per node, also used by the camera-facing animation qualification.</returns>
    internal static Matrix4x4[] WorldMatrices(ModelDocument document)
    {
        var parent = new int[document.Nodes.Count];
        Array.Fill(parent, -1);
        for (var index = 0; index < document.Nodes.Count; index++)
            foreach (var child in document.Nodes[index].Children)
                parent[child] = index;
        var worlds = new Matrix4x4[document.Nodes.Count];
        var done = new bool[document.Nodes.Count];
        for (var index = 0; index < document.Nodes.Count; index++)
            Resolve(index);
        return worlds;

        // <summary>Memoizes one rest world matrix, resolving its parent first under the row-vector convention.</summary>
        // <remarks>Captures the validated acyclic hierarchy and shared parent, world and completion arrays.</remarks>
        Matrix4x4 Resolve(int node)
        {
            if (done[node]) return worlds[node];
            var local = document.Nodes[node].LocalTransform;
            worlds[node] = parent[node] < 0 ? local : local * Resolve(parent[node]);
            done[node] = true;
            return worlds[node];
        }
    }

    /// <summary>Reports the attribute stream a primitive names as its primary color.</summary>
    /// <param name="target">The primitive.</param>
    /// <param name="primitive">The validated primitive.</param>
    /// <param name="stream">The primary color stream.</param>
    /// <param name="rows">The rows to append to.</param>
    /// <param name="cancellationToken">Cancellation checked while scanning samples.</param>
    /// <remarks>
    ///     Storage mirrors <see cref="BlendPrimaryColor.Encoding" /> and <c>_write_colors</c> in
    ///     <c>Python/import_model.py</c>; shading mirrors <c>_vertex_color_key</c>: a Linear stream multiplies directly and an
    ///     Srgb stream in the display-encoded space. Unknown gets the same display-encoded multiplication as legacy vertex
    ///     colors, which for a declared stream is a guess, so it is reported. The sRGB curve group clamps its input at zero,
    ///     so
    ///     a negative or non-finite visible sample loses its value there. The attribute is also kept unchanged as its own
    ///     named attribute (its <c>attributes/</c> row).
    /// </remarks>
    private static void AddPrimaryColorRows(SceneElementRef target, ScenePrimitive primitive,
        SceneAttributeStream stream,
        List<ModelFidelityRow> rows, CancellationToken cancellationToken)
    {
        var source =
            F(
                $"Primary color attribute {primitive.PrimaryColorAttributeIndex} ({stream.ComponentType}{(stream.Normalized ? " normalized" : "")} x{stream.Components}, {stream.Domain} domain, {stream.ColorSpace} space)");
        rows.Add(stream.ComponentType switch
        {
            SceneAttributeComponentType.UInt8 => Row(target, "color/storage", ModelFidelityOutcome.Exact,
                BlendReasonCodes.ColorByte,
                source + " stored as BYTE_COLOR with its exact bytes; mt_color_space keeps the declared space."),
            SceneAttributeComponentType.Float32 => Row(target, "color/storage", ModelFidelityOutcome.Exact,
                BlendReasonCodes.ColorFloat,
                source + " stored as FLOAT_COLOR unchanged; mt_color_space keeps the declared space."),
            _ when BlendPrimaryColor.RoundTrips(stream.ComponentType) => Row(target, "color/storage",
                ModelFidelityOutcome.Converted,
                BlendReasonCodes.ColorEncoding,
                source + " normalized to FLOAT_COLOR; float32 recovers every stored value."),
            _ => Row(target, "color/storage", ModelFidelityOutcome.Approximated, BlendReasonCodes.ColorEncoding,
                source +
                " normalized to FLOAT_COLOR, rounding to float32 (at most 2^-24 relative); the named attribute keeps the raw integers.",
                BlendFidelityBounds.Color(BlendPrimaryColor.Float32Rounding))
        });
        if (stream.ColorSpace == SceneColorSpace.Unknown)
        {
            rows.Add(Row(target, "color/shading", ModelFidelityOutcome.Degraded, BlendReasonCodes.ColorSpaceUnknown,
                source +
                " declares no color space; the importer multiplies it in the display-encoded space, as it does legacy vertex colors, which is a guess for a declared stream."));
            return;
        }

        if (stream.ColorSpace == SceneColorSpace.Srgb)
        {
            for (var vertex = 0; vertex < primitive.Vertices.Count; vertex++)
            {
                if (vertex % 4096 == 0) cancellationToken.ThrowIfCancellationRequested();
                var sample = BlendPrimaryColor.Read(primitive, stream, vertex);
                if (sample.X >= 0 && sample.Y >= 0 && sample.Z >= 0 && float.IsFinite(sample.X) &&
                    float.IsFinite(sample.Y) && float.IsFinite(sample.Z))
                    continue;
                rows.Add(Row(target, "color/shading", ModelFidelityOutcome.Degraded,
                    BlendReasonCodes.ColorShadingClamped,
                    F(
                        $"{source}: vertex {vertex} has a negative or non-finite RGB component, which the sRGB curve node group clamps at zero; the stored value is kept.")));
                return;
            }
        }

        rows.Add(Row(target, "color/shading", ModelFidelityOutcome.Exact, BlendReasonCodes.ColorShadingGraph,
            stream.ColorSpace == SceneColorSpace.Linear
                ? source + ": vertex-color shading multiplies the declared linear values directly."
                : source +
                  ": vertex-color shading multiplies in the declared sRGB space through the sRGB curve node group."));
    }

    /// <summary>
    ///     Counts faces whose corners repeat a Blender vertex: a point when the primitive declares point indices,
    ///     otherwise a vertex. Mirrors <c>_faces_without_repeated_vertices</c> in <c>Python/import_model.py</c>.
    /// </summary>
    /// <returns>The repeated triangles and the repeated faces with more than three corners.</returns>
    private static (int Triangles, int Polygons) CountRepeatedVertexFaces(ScenePrimitive primitive)
    {
        var points = primitive.PointIndices?.Values;

        // <summary>Maps a primitive vertex index to its explicit point identity, or keeps the vertex index when unwelded.</summary>
        int Vertex(int index)
        {
            return points is null ? index : points[index];
        }

        int triangles = 0, polygons = 0;
        if (primitive.Faces is { } faces)
        {
            var start = 0;
            var seen = new HashSet<int>();
            foreach (var size in faces.FaceSizes)
            {
                seen.Clear();
                var repeats = false;
                for (var corner = start; corner < start + size; corner++)
                    repeats |= !seen.Add(Vertex(faces.CornerIndices[corner]));
                if (repeats)
                {
                    if (size == 3) triangles++;
                    else polygons++;
                }

                start += size;
            }

            return (triangles, polygons);
        }

        var indices = primitive.Indices;
        for (var corner = 0; corner + 2 < indices.Count; corner += 3)
        {
            int a = Vertex(indices[corner]), b = Vertex(indices[corner + 1]), c = Vertex(indices[corner + 2]);
            if (a == b || b == c || a == c) triangles++;
        }

        return (triangles, polygons);
    }
}
