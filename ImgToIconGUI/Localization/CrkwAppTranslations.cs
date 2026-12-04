using System.Diagnostics.CodeAnalysis;

namespace CroketWorld.ImgToIconGUI.Localization;

/// <summary>Contains one discovered translation for each available language.</summary>
[SuppressMessage("Design", "CA1515", Justification = "This public collection type is part of the reusable localization API.")]
[SuppressMessage("Design", "CA1002", Justification = "The requested shared API derives directly from List for available translations.")]
public sealed class CrkwAppTranslations : List<CrkwAppTranslation>
{
    /// <summary>Finds a translation by its two-letter ISO language code.</summary>
    /// <param name="languageCode">The language code to find.</param>
    /// <returns>The matching translation, or <see langword="null"/> when it is unavailable.</returns>
    public CrkwAppTranslation? FindByCode(string languageCode) =>
        this.FirstOrDefault(translation => translation.LanguageCode.Equals(languageCode, StringComparison.OrdinalIgnoreCase));
}
