namespace Slfx77.Multitool.Core.Models.Inspection;

/// <summary>An unresolved material interpretation retained without geometry, image payloads or decoder ownership.</summary>
/// <param name="MaterialIndex">The original zero-based material identity, independent of duplicate display names.</param>
/// <param name="Requirement">The immutable reader requirement, with its invariant code and explicit reason.</param>
public sealed record ModelMaterialPreparationInfo(int MaterialIndex, SceneMaterialPreparationRequirement Requirement);
