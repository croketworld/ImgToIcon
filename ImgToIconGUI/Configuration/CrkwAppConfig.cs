using System.Text.Json;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;

namespace CroketWorld.ImgToIconGUI.Configuration;

/// <summary>Represents one reusable application configuration document.</summary>
[SuppressMessage("Design", "CA1515", Justification = "This configuration model is a reusable public API for other CroketWorld applications.")]
public sealed class CrkwAppConfig
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    /// <summary>Gets or sets the assembly name that owns this configuration.</summary>
    [JsonPropertyName("appname")]
    public string AppName { get; set; } = string.Empty;

    /// <summary>Gets or sets the application version associated with this configuration.</summary>
    [JsonPropertyName("appversion")]
    public string AppVersion { get; set; } = string.Empty;

    /// <summary>Gets the named configuration categories stored in the JSON document.</summary>
    [JsonExtensionData]
    [SuppressMessage("Design", "CA2227", Justification = "The JSON serializer and category editor must replace or populate the extension-data dictionary.")]
    public Dictionary<string, JsonElement> Categories { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Deserializes one named category into a typed settings object.</summary>
    /// <typeparam name="T">The category settings type.</typeparam>
    /// <param name="categoryName">The category key, such as <c>general</c> or <c>visual</c>.</param>
    /// <returns>The category settings, or the default value when the category is absent.</returns>
    public T? GetCategory<T>(string categoryName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(categoryName);
        return Categories is not null && Categories.TryGetValue(categoryName, out var value)
            ? value.Deserialize<T>(SerializerOptions)
            : default;
    }

    /// <summary>Serializes typed settings into one named configuration category.</summary>
    /// <typeparam name="T">The category settings type.</typeparam>
    /// <param name="categoryName">The category key, such as <c>general</c> or <c>visual</c>.</param>
    /// <param name="value">The category settings to store.</param>
    public void SetCategory<T>(string categoryName, T value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(categoryName);
        Categories ??= new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
        Categories[categoryName] = JsonSerializer.SerializeToElement(value, SerializerOptions);
    }
}
