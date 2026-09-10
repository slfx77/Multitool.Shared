namespace Slfx77.Multitool.Core.Localization;

/// <summary>Publishes a display selection and its catalog as one retained reference.</summary>
/// <param name="Language">The normalized saved selection.</param>
/// <param name="Catalog">The catalog created for that selection.</param>
internal sealed record DisplayLanguageState(string Language, IStringCatalog Catalog);
