using System.Text.Json;
using CroketWorld.ImgToIconGUI;
using CroketWorld.ImgToIconGUI.Configuration;
using CroketWorld.ImgToIconGUI.Localization;

namespace CroketWorld.ImgToIconGUI.Tests;

public sealed class ConfigurationAndTranslationTests
{
    [Fact]
    public void ConfigCategoriesRoundTripWithCaseInsensitiveKeys()
    {
        var config = new CrkwAppConfig();
        config.SetCategory("visual", new VisualProbe { Theme = "dark", FontSize = 11 });

        var restored = JsonSerializer.Deserialize<CrkwAppConfig>(JsonSerializer.Serialize(config))!;
        var visual = restored.GetCategory<VisualProbe>("VISUAL");

        Assert.Equal("dark", visual?.Theme);
        Assert.Equal(11, visual?.FontSize);
        Assert.Null(restored.GetCategory<VisualProbe>("audio"));
    }

    [Fact]
    public void ConfigCollectionMergesCategoriesInOverrideOrder()
    {
        var defaults = new CrkwAppConfig { AppName = "Example", AppVersion = "1" };
        defaults.SetCategory("general", new GeneralProbe { Name = "default", Enabled = true });
        defaults.SetCategory("visual", new VisualProbe { Theme = "light", FontSize = 9 });
        var overrideConfig = new CrkwAppConfig { AppVersion = "2" };
        overrideConfig.SetCategory("general", new GeneralProbe { Name = "override", Enabled = false });
        var configs = new CrkwAppConfigs { defaults, overrideConfig };

        var merged = configs.Merge();

        Assert.Equal("Example", merged.AppName);
        Assert.Equal("2", merged.AppVersion);
        Assert.Equal("override", merged.GetCategory<GeneralProbe>("general")?.Name);
        Assert.False(merged.GetCategory<GeneralProbe>("general")!.Enabled);
        Assert.Equal("light", merged.GetCategory<VisualProbe>("visual")?.Theme);
    }

    [Fact]
    public async Task ConfigManagerLoadsEmbeddedDefaultsAndSavesUserOverrides()
    {
        using var temp = new TemporaryDirectory();
        var appDirectory = Directory.CreateDirectory(Path.Combine(temp.Path, "app")).FullName;
        var userDirectory = Directory.CreateDirectory(Path.Combine(temp.Path, "user")).FullName;
        var assembly = typeof(AppSession).Assembly;
        var manager = new CrkwAppConfigManager(assembly, appDirectory, userDirectory);

        var defaults = await manager.LoadAsync();
        Assert.NotEmpty(defaults);
        var merged = defaults.Merge();
        Assert.Equal("ImgToIconGUI", merged.AppName);
        var general = merged.GetCategory<GeneralProbe>("general");
        Assert.NotNull(general);

        merged.SetCategory("general", new GeneralProbe { Name = "updated", Enabled = true });
        var path = await manager.SaveUserConfigAsync(merged);
        Assert.True(File.Exists(path));
        var reloaded = (await manager.LoadAsync()).Merge();
        Assert.Equal("updated", reloaded.GetCategory<GeneralProbe>("general")?.Name);
    }

    [Fact]
    public async Task TranslationManagerFindsEmbeddedAndNestedExternalPacksWithFallback()
    {
        using var temp = new TemporaryDirectory();
        var externalFolder = Directory.CreateDirectory(Path.Combine(temp.Path, "nested", "languages")).FullName;
        var externalPack = new
        {
            languaje = "Deutsch",
            creator = "Community",
            lastmodificationdate = "2026-12-01",
            appname = "ImgToIconGUI",
            appversion = typeof(AppSession).Assembly.GetName().Version!.ToString(3),
            texts = new[] { new { text = "Bilder hinzufügen", elements = new[] { "MainForm.btnAdd.Text" } } }
        };
        await File.WriteAllTextAsync(Path.Combine(externalFolder, "ImgToIconGUI-de.json"), JsonSerializer.Serialize(externalPack));
        var otherAppPack = new
        {
            languaje = "Français",
            creator = "Community",
            lastmodificationdate = "2026-12-01",
            appname = "OtherApp",
            appversion = "1.0.0",
            texts = new[] { new { text = "Ajouter", elements = new[] { "MainForm.btnAdd.Text" } } }
        };
        await File.WriteAllTextAsync(Path.Combine(externalFolder, "OtherApp-fr.json"), JsonSerializer.Serialize(otherAppPack));

        var manager = new CrkwAppTranslationsManager(typeof(AppSession).Assembly, temp.Path);
        var translations = await manager.LoadAsync();

        Assert.NotNull(translations.FindByCode("es"));
        Assert.NotNull(translations.FindByCode("en"));
        var german = Assert.IsType<CrkwAppTranslation>(translations.FindByCode("de"));
        Assert.Equal("Deutsch", german.Language);
        Assert.Equal("Bilder hinzufügen", german.GetText("MainForm.btnAdd.Text"));
        Assert.NotNull(german.GetText("OptionsForm.tabGeneral.Text"));
        Assert.Null(translations.FindByCode("fr"));
        Assert.True(german.IsCurrentVersion);
    }

    [Fact]
    public async Task AppSessionCreatesConversionDefaultsAndSwitchesLanguages()
    {
        var previousCulture = System.Globalization.CultureInfo.CurrentCulture;
        var previousUiCulture = System.Globalization.CultureInfo.CurrentUICulture;
        var previousDefaultCulture = System.Globalization.CultureInfo.DefaultThreadCurrentCulture;
        var previousDefaultUiCulture = System.Globalization.CultureInfo.DefaultThreadCurrentUICulture;
        try
        {
            var session = await AppSession.LoadAsync();
            var defaults = session.CreateDefaultConversionOptions();

            Assert.NotNull(defaults.Format);
            Assert.NotEmpty(defaults.IconSizes);
            Assert.NotEmpty(session.Localize("MainForm.$form.Text", "fallback"));
            session.SetLanguage("en");
            Assert.Equal("en", session.General.Language);
            Assert.Contains("ImgToIconGUI", session.CurrentTranslation.AppName, StringComparison.Ordinal);
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = previousCulture;
            System.Globalization.CultureInfo.CurrentUICulture = previousUiCulture;
            System.Globalization.CultureInfo.DefaultThreadCurrentCulture = previousDefaultCulture;
            System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = previousDefaultUiCulture;
        }
    }

    private sealed class GeneralProbe
    {
        public string Name { get; set; } = string.Empty;
        public bool Enabled { get; set; }
    }

    private sealed class VisualProbe
    {
        public string Theme { get; set; } = string.Empty;
        public int FontSize { get; set; }
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"ImgToIconGUI.Tests.{Guid.NewGuid():N}");

        public TemporaryDirectory() => Directory.CreateDirectory(Path);

        public void Dispose()
        {
            if (Directory.Exists(Path))
                Directory.Delete(Path, recursive: true);
        }
    }
}
