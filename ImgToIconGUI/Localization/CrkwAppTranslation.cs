using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;

namespace CroketWorld.ImgToIconGUI.Localization;

/// <summary>Represents one language pack and its control-property translations.</summary>
[SuppressMessage("Design", "CA1515", Justification = "Translation models are public so other applications can reuse the language-pack manager.")]
public sealed class CrkwAppTranslation
{
    /// <summary>Gets or sets the language name in its local language.</summary>
    [JsonPropertyName("languaje")]
    public string Language { get; set; } = string.Empty;

    /// <summary>Gets or sets the name of the translation author.</summary>
    [JsonPropertyName("creator")]
    public string Creator { get; set; } = string.Empty;

    /// <summary>Gets or sets the last modification date in ISO 8601 format.</summary>
    [JsonPropertyName("lastmodificationdate")]
    public string LastModificationDate { get; set; } = string.Empty;

    /// <summary>Gets or sets the target application assembly name.</summary>
    [JsonPropertyName("appname")]
    public string AppName { get; set; } = string.Empty;

    /// <summary>Gets or sets the application version for which this translation was authored.</summary>
    [JsonPropertyName("appversion")]
    public string AppVersion { get; set; } = string.Empty;

    /// <summary>Gets or sets the translated text and the UI properties that use it.</summary>
    [JsonPropertyName("texts")]
    [SuppressMessage("Design", "CA2227", Justification = "JSON language packs deserialize and version-merge this mutable text collection.")]
    public Collection<CrkwAppTranslationText> Texts { get; set; } = new();

    /// <summary>Gets or sets the two-letter language code parsed from the file name.</summary>
    [JsonIgnore]
    public string LanguageCode { get; set; } = string.Empty;

    /// <summary>Gets or sets the culture identifier used by the application.</summary>
    [JsonIgnore]
    public string CultureName { get; set; } = string.Empty;

    /// <summary>Gets or sets whether this translation was authored for the running version.</summary>
    [JsonIgnore]
    public bool IsCurrentVersion { get; set; }

    /// <summary>Gets the translated value for a form/control/property target.</summary>
    /// <param name="target">A target such as <c>MainForm.btnConvert.Text</c>.</param>
    /// <returns>The translated text, or <see langword="null"/> when no entry matches.</returns>
    public string? GetText(string target)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (Texts is null)
            return null;

        foreach (var item in Texts)
        {
            if (item?.Elements is not null && item.Elements.Contains(target, StringComparer.OrdinalIgnoreCase))
                return item.Text;
        }

        return null;
    }
}

/// <summary>Represents one translated value and all UI properties that share it.</summary>
[SuppressMessage("Design", "CA1515", Justification = "Translation models are public so other applications can reuse the language-pack manager.")]
public sealed class CrkwAppTranslationText
{
    /// <summary>Gets or sets the translated text value.</summary>
    [JsonPropertyName("text")]
    public string Text { get; set; } = string.Empty;

    /// <summary>Gets or sets target paths in the form, control, and property format.</summary>
    [JsonPropertyName("elements")]
    [SuppressMessage("Design", "CA2227", Justification = "JSON language packs deserialize grouped control-property targets.")]
    public Collection<string> Elements { get; set; } = new();
}
