using System.Reflection;
using CroketWorld.ImgToIcon;
using CroketWorld.ImgToIconGUI.Configuration;
using CroketWorld.ImgToIconGUI.Localization;

namespace CroketWorld.ImgToIconGUI;

internal sealed class GeneralSettings
{
    public string Language { get; set; } = "es";
    public string DefaultFormat { get; set; } = "ico";
    public string DefaultOutputDirectory { get; set; } = string.Empty;
}

internal sealed class BehaviorSettings
{
    public List<int> DefaultIconSizes { get; set; } = [16, 24, 32, 48, 64, 128, 256];
    public int? DefaultWidth { get; set; }
    public int? DefaultHeight { get; set; }
    public int DefaultQuality { get; set; } = 90;
    public FitMode DefaultFitMode { get; set; } = FitMode.Contain;
    public SvgMode DefaultSvgMode { get; set; } = SvgMode.Trace;
    public int DefaultSvgColours { get; set; } = 24;
    public string DefaultBackground { get; set; } = string.Empty;
    public string DefaultSuffix { get; set; } = string.Empty;
    public bool Overwrite { get; set; }
    public bool Recursive { get; set; }
    public int MaximumParallelTasks { get; set; } = 2;
}

internal sealed class VisualSettings
{
    public string Theme { get; set; } = "dark";
    public string FontFamily { get; set; } = "Segoe UI";
    public float FontSize { get; set; } = 9;
    public string PrimaryColor { get; set; } = "#292A2E";
    public string SecondaryColor { get; set; } = "#10A37F";
    public string BackgroundColor { get; set; } = "#1C1C1E";
    public string ForegroundColor { get; set; } = "#ECEDEF";
}

internal sealed class AppSession
{
    private AppSession(
        Assembly applicationAssembly,
        CrkwAppConfigManager configManager,
        CrkwAppTranslations translations,
        CrkwAppConfigs configs,
        CrkwAppConfig effectiveConfig)
    {
        ApplicationAssembly = applicationAssembly;
        ConfigManager = configManager;
        Translations = translations;
        Configurations = configs;
        EffectiveConfig = effectiveConfig;
        General = effectiveConfig.GetCategory<GeneralSettings>("general") ?? new GeneralSettings();
        Behavior = effectiveConfig.GetCategory<BehaviorSettings>("behavior") ?? new BehaviorSettings();
        Visual = effectiveConfig.GetCategory<VisualSettings>("visual") ?? new VisualSettings();

        if (Behavior.MaximumParallelTasks is < 1 or > 16)
            Behavior.MaximumParallelTasks = 2;
        if (Behavior.DefaultQuality is < 1 or > 100)
            Behavior.DefaultQuality = 90;
        if (Behavior.DefaultSvgColours is < 2 or > 256)
            Behavior.DefaultSvgColours = 24;
        if (Behavior.DefaultIconSizes is null || Behavior.DefaultIconSizes.Count == 0)
            Behavior.DefaultIconSizes = [16, 24, 32, 48, 64, 128, 256];

        if (!ImgToIcon.ImageConverter.TryNormalizeFormat(General.DefaultFormat ?? string.Empty, out var normalizedFormat))
            General.DefaultFormat = "ico";
        else
            General.DefaultFormat = normalizedFormat;
        General.Language ??= "es";
        General.DefaultOutputDirectory ??= string.Empty;
        Behavior.DefaultBackground ??= string.Empty;
        Behavior.DefaultSuffix ??= string.Empty;
        Visual.Theme ??= "dark";
        Visual.FontFamily = string.IsNullOrWhiteSpace(Visual.FontFamily) ? "Segoe UI" : Visual.FontFamily;

        CurrentTranslation = Translations.FindByCode(General.Language)
            ?? Translations.FindByCode("es")
            ?? Translations.FirstOrDefault()
            ?? throw new InvalidDataException("No valid language resources were found.");
        General.Language = CurrentTranslation.LanguageCode;
    }

    public Assembly ApplicationAssembly { get; }
    public CrkwAppConfigManager ConfigManager { get; }
    public CrkwAppTranslations Translations { get; }
    public CrkwAppConfigs Configurations { get; }
    public CrkwAppConfig EffectiveConfig { get; }
    public GeneralSettings General { get; }
    public BehaviorSettings Behavior { get; }
    public VisualSettings Visual { get; }
    public CrkwAppTranslation CurrentTranslation { get; private set; }

    public static async Task<AppSession> LoadAsync(CancellationToken cancellationToken = default)
    {
        var assembly = Assembly.GetExecutingAssembly();
        var configManager = new CrkwAppConfigManager(assembly);
        var translationsManager = new CrkwAppTranslationsManager(assembly);
        var configsTask = Task.Run(() => configManager.LoadAsync(cancellationToken), cancellationToken);
        var translationsTask = Task.Run(
            () => translationsManager.LoadAsync(cancellationToken),
            cancellationToken);
        await Task.WhenAll(configsTask, translationsTask).ConfigureAwait(false);
        var configs = await configsTask.ConfigureAwait(false);
        var translations = await translationsTask.ConfigureAwait(false);
        var effective = configs.Merge();
        return new AppSession(assembly, configManager, translations, configs, effective);
    }

    public void SetLanguage(string languageCode)
    {
        var translation = Translations.FindByCode(languageCode)
            ?? throw new ArgumentException("The selected language is unavailable.", nameof(languageCode));
        CurrentTranslation = translation;
        General.Language = translation.LanguageCode;
        var culture = System.Globalization.CultureInfo.GetCultureInfo(translation.CultureName);
        System.Globalization.CultureInfo.DefaultThreadCurrentCulture = culture;
        System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = culture;
        System.Globalization.CultureInfo.CurrentCulture = culture;
        System.Globalization.CultureInfo.CurrentUICulture = culture;
    }

    public string Localize(string target, string fallback) =>
        CurrentTranslation.GetText(target) ?? fallback;

    public ConversionOptions CreateDefaultConversionOptions() => new()
    {
        Format = General.DefaultFormat,
        OutputDirectory = string.IsNullOrWhiteSpace(General.DefaultOutputDirectory) ? null : General.DefaultOutputDirectory,
        IconSizes = [.. Behavior.DefaultIconSizes],
        Width = Behavior.DefaultWidth,
        Height = Behavior.DefaultHeight,
        Quality = Behavior.DefaultQuality,
        Background = string.IsNullOrWhiteSpace(Behavior.DefaultBackground) ? null : Behavior.DefaultBackground,
        FitMode = Behavior.DefaultFitMode,
        SvgMode = Behavior.DefaultSvgMode,
        SvgColours = Behavior.DefaultSvgColours,
        Suffix = Behavior.DefaultSuffix,
        Overwrite = Behavior.Overwrite,
        Recursive = Behavior.Recursive
    };

    public async Task SaveAsync(CancellationToken cancellationToken = default)
    {
        var config = new CrkwAppConfig
        {
            AppName = ApplicationAssembly.GetName().Name ?? "ImgToIconGUI",
            AppVersion = ApplicationAssembly.GetName().Version?.ToString(3) ?? "0.0.1"
        };
        config.SetCategory("general", General);
        config.SetCategory("behavior", Behavior);
        config.SetCategory("visual", Visual);
        await ConfigManager.SaveUserConfigAsync(config, cancellationToken).ConfigureAwait(false);
    }
}
