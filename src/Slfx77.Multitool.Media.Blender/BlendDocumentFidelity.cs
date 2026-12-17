// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using static Slfx77.Multitool.Media.Blender.BlendAdmissionRows;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Classifies document units, coordinate basis, source retention and palettes without changing source values.</summary>
internal static class BlendDocumentFidelity
{
    private static readonly SceneElementRef DocumentTarget = new(SceneElementKind.Document);

    /// <summary>Computes the root scale and the exact source-up-to-+Z rotation.</summary>
    internal static void ComputeRoot(ModelDocument document, double scale, out Matrix4x4 matrix,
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
        if (up.X == 0 && up.Z == 0 && up.Y > 0)
        {
            return Rows(1, 0, 0, 0, 0, 1, 0, -1, 0);
        }

        if (up.X == 0 && up.Z == 0 && up.Y < 0)
        {
            return Rows(1, 0, 0, 0, 0, -1, 0, 1, 0);
        }

        if (up.Y == 0 && up.Z == 0 && up.X > 0)
        {
            return Rows(0, 0, 1, 0, 1, 0, -1, 0, 0);
        }

        if (up.Y == 0 && up.Z == 0 && up.X < 0)
        {
            return Rows(0, 0, -1, 0, 1, 0, 1, 0, 0);
        }

        if (up.X == 0 && up.Y == 0 && up.Z < 0)
        {
            return Rows(1, 0, 0, 0, -1, 0, 0, 0, -1);
        }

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
    internal static void AddDocumentRows(ModelDocument document, ModelConvertOptions options, double rootScale,
        Vector3 rootAxis, double rootRadians, List<ModelFidelityRow> rows, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (document.ReflectedFaces is { } reflected)
        {
            rows.Add(Row(new SceneElementRef(SceneElementKind.Document), "reflectedFaces",
                ModelFidelityOutcome.Metadata,
                BlendReasonCodes.ReflectedFacesDeclaration,
                F(
                    $"The declared {reflected.Rule} rule ({reflected.Provenance}) is retained in mt_reflected_faces. Evidence excerpt: {Clip(reflected.Evidence ?? "(none)")}. The complete evidence is retained verbatim in the package. Visibility conversion is classified per node and primitive instance, separately from normal and shading behavior.")));
        }

        var lit = 0;
        var lambert = 0;
        var specular = 0;
        foreach (var material in document.Materials)
        {
            // The exact source response is authoritative: SceneMaterial.FromSource lowers a Phong or Blinn-Phong
            // source to the portable metallic-roughness model, so reading the portable field would report it Exact.
            var source = material.Source;
            if (source?.Unlit ?? material.Unlit)
            {
                continue;
            }

            lit++;
            switch (source?.LightingModel ?? material.LightingModel)
            {
                case SceneLightingModel.Lambert: lambert++; break;
                case SceneLightingModel.Phong or SceneLightingModel.BlinnPhong: specular++; break;
            }
        }

        if (specular > 0)
        {
            rows.Add(Row(DocumentTarget, "lightingModel", ModelFidelityOutcome.Degraded,
                BlendReasonCodes.LightingSpecularModel,
                F(
                    $"{specular} of {lit} lit materials declare a Phong or Blinn-Phong response, which has no exact Principled form; glossiness maps to roughness by sqrt(2/(g+2)) and the exact source values stay in mt_material_source.")));
        }
        else if (lambert > 0)
        {
            rows.Add(Row(DocumentTarget, "lightingModel", ModelFidelityOutcome.Converted,
                BlendReasonCodes.LightingLambert,
                F($"{lambert} of {lit} lit materials are Lambert: Principled with roughness 1 and specular level 0.")));
        }
        else
        {
            rows.Add(Row(DocumentTarget, "lightingModel", ModelFidelityOutcome.Exact,
                BlendReasonCodes.LightingMetallicRoughness,
                lit == 0
                    ? "No lit material; every surface is unlit."
                    : F($"All {lit} lit materials use the metallic-roughness model Principled reproduces.")));
        }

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
        {
            rows.Add(Row(DocumentTarget, "basis", ModelFidelityOutcome.Degraded, BlendReasonCodes.BasisLeftHanded,
                F(
                    $"{upText} to +Z by {rotationText}; the declared left-handed basis needs a reflection the root rotation does not apply.")));
        }
        else
        {
            rows.Add(Row(DocumentTarget, "basis", ModelFidelityOutcome.Converted, BlendReasonCodes.BasisRoot,
                F(
                    $"{upText} to +Z by {rotationText} on the root empty ({basis?.Provenance ?? SceneValueProvenance.Unknown}); the scene stays metric at unit scale 1.")));
        }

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
            {
                throw new InvalidDataException("A layer-set identity is too long for a fidelity row.");
            }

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
    internal static void AddPaletteRows(ModelDocument document, List<ModelFidelityRow> rows,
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
}
