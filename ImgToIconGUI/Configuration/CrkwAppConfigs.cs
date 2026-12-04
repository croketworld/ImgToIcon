using System.Text.Json;
using System.Diagnostics.CodeAnalysis;

namespace CroketWorld.ImgToIconGUI.Configuration;

/// <summary>Contains configuration documents in increasing precedence order.</summary>
[SuppressMessage("Design", "CA1515", Justification = "This public collection type is part of the reusable configuration API.")]
[SuppressMessage("Design", "CA1002", Justification = "The requested shared API derives directly from List for ordered configuration merging.")]
public sealed class CrkwAppConfigs : List<CrkwAppConfig>
{
    /// <summary>Merges categories from earlier defaults through later overrides.</summary>
    /// <returns>The combined configuration document.</returns>
    public CrkwAppConfig Merge()
    {
        var merged = new CrkwAppConfig();
        foreach (var config in this)
        {
            if (!string.IsNullOrWhiteSpace(config.AppName))
                merged.AppName = config.AppName;
            if (!string.IsNullOrWhiteSpace(config.AppVersion))
                merged.AppVersion = config.AppVersion;

            foreach (var category in config.Categories ?? [])
                merged.Categories[category.Key] = category.Value.Clone();
        }

        return merged;
    }
}
