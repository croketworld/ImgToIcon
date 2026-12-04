using System.Globalization;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CroketWorld.ImgToIconGUI.Localization;

/// <summary>Discovers embedded and external JSON language packs for an application.</summary>
[SuppressMessage("Design", "CA1515", Justification = "This manager is intentionally public for reuse by other application projects.")]
public sealed class CrkwAppTranslationsManager
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly Assembly _applicationAssembly;
    private readonly string _applicationName;
    private readonly string _applicationVersion;
    private readonly string _applicationDirectory;
    private readonly Regex _fileNamePattern;

    /// <summary>Initializes a translation manager for an application assembly.</summary>
    /// <param name="applicationAssembly">The assembly that owns the embedded language packs.</param>
    /// <param name="applicationDirectory">The directory to scan, or the application base directory.</param>
    public CrkwAppTranslationsManager(Assembly applicationAssembly, string? applicationDirectory = null)
    {
        ArgumentNullException.ThrowIfNull(applicationAssembly);
        _applicationAssembly = applicationAssembly;
        _applicationName = applicationAssembly.GetName().Name ?? throw new ArgumentException("The assembly has no name.", nameof(applicationAssembly));
        _applicationVersion = applicationAssembly.GetName().Version?.ToString(3) ?? "1.0.0";
        _applicationDirectory = Path.GetFullPath(applicationDirectory ?? AppContext.BaseDirectory);
        _fileNamePattern = new Regex(
            $"^{Regex.Escape(_applicationName)}-(?<iso>[a-zA-Z]{{2}})\\.json$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    /// <summary>Loads all valid embedded and external translations in language-code order.</summary>
    /// <param name="cancellationToken">Cancels translation discovery and file loading.</param>
    /// <returns>One effective translation per available language.</returns>
    [SuppressMessage("Globalization", "CA1308", Justification = "ISO language codes in these file names are intentionally normalized to lower case.")]
    public async Task<CrkwAppTranslations> LoadAsync(CancellationToken cancellationToken = default)
    {
        var translationsByCode = new Dictionary<string, CrkwAppTranslation>(StringComparer.OrdinalIgnoreCase);
        var externalCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var resourcePattern = new Regex(
            $"(?:^|\\.){Regex.Escape(_applicationName)}-(?<iso>[a-zA-Z]{{2}})\\.json$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        foreach (var resourceName in _applicationAssembly.GetManifestResourceNames())
        {
            var match = resourcePattern.Match(resourceName);
            if (!match.Success)
                continue;

            var code = match.Groups["iso"].Value.ToLowerInvariant();
            var stream = _applicationAssembly.GetManifestResourceStream(resourceName);
            if (stream is null)
                continue;
            await using (stream.ConfigureAwait(false))
            {
                var translation = await DeserializeAsync(stream, cancellationToken).ConfigureAwait(false);
                if (translation is not null && IsForThisApplication(translation))
                    AddEffectiveTranslation(translationsByCode, code, translation, isExternal: false);
            }
        }

        var externalFiles = EnumerateFiles(_applicationDirectory, $"{_applicationName}-*.json")
            .Select(path => (Path: path, Match: _fileNamePattern.Match(Path.GetFileName(path))))
            .Where(item => item.Match.Success)
            .OrderBy(item => GetDirectoryDepth(item.Path, _applicationDirectory))
            .ThenBy(item => item.Path, StringComparer.OrdinalIgnoreCase);

        foreach (var file in externalFiles)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var code = file.Match.Groups["iso"].Value.ToLowerInvariant();
            if (!IsValidLanguageCode(code))
                continue;

            var translation = await ReadFileAsync(file.Path, cancellationToken).ConfigureAwait(false);
            if (translation is not null && IsForThisApplication(translation) && externalCodes.Add(code))
            {
                var fallback = translationsByCode.GetValueOrDefault(code)
                    ?? translationsByCode.GetValueOrDefault("en")
                    ?? translationsByCode.GetValueOrDefault("es");
                if (fallback is not null)
                    translation = MergeWithFallback(fallback, translation);
                AddEffectiveTranslation(translationsByCode, code, translation, isExternal: true);
            }
        }

        var translations = new CrkwAppTranslations();
        translations.AddRange(translationsByCode.Values.OrderBy(item => item.LanguageCode, StringComparer.OrdinalIgnoreCase));
        return translations;
    }

    private static async Task<CrkwAppTranslation?> ReadFileAsync(string path, CancellationToken cancellationToken)
    {
        try
        {
            var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, useAsync: true);
            await using (stream.ConfigureAwait(false))
                return await DeserializeAsync(stream, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    private static async Task<CrkwAppTranslation?> DeserializeAsync(Stream stream, CancellationToken cancellationToken)
    {
        try
        {
            return await JsonSerializer.DeserializeAsync<CrkwAppTranslation>(stream, SerializerOptions, cancellationToken).ConfigureAwait(false);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private bool IsForThisApplication(CrkwAppTranslation translation) =>
        string.Equals(translation.AppName, _applicationName, StringComparison.OrdinalIgnoreCase) &&
        !string.IsNullOrWhiteSpace(translation.Language) &&
        translation.Texts is { Count: > 0 };

    private void AddEffectiveTranslation(
        Dictionary<string, CrkwAppTranslation> translations,
        string code,
        CrkwAppTranslation translation,
        bool isExternal)
    {
        if (translations.ContainsKey(code) && !isExternal)
            return;

        translation.LanguageCode = code;
        translation.CultureName = code switch
        {
            "en" => "en-GB",
            "es" => "es-ES",
            _ => code
        };
        translation.IsCurrentVersion = string.Equals(translation.AppVersion, _applicationVersion, StringComparison.OrdinalIgnoreCase);
        translations[code] = translation;
    }

    private static CrkwAppTranslation MergeWithFallback(CrkwAppTranslation fallback, CrkwAppTranslation overlay)
    {
        var valuesByTarget = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        AddTextValues(fallback, valuesByTarget, overwrite: false);
        AddTextValues(overlay, valuesByTarget, overwrite: true);

        var mergedTexts = valuesByTarget
            .GroupBy(item => item.Value, StringComparer.Ordinal)
            .Select(group => new CrkwAppTranslationText
            {
                Text = group.Key,
                Elements = new System.Collections.ObjectModel.Collection<string>(group.Select(item => item.Key).ToList())
            })
            .ToList();
        overlay.Texts = new System.Collections.ObjectModel.Collection<CrkwAppTranslationText>(mergedTexts);
        return overlay;
    }

    private static void AddTextValues(
        CrkwAppTranslation translation,
        Dictionary<string, string> valuesByTarget,
        bool overwrite)
    {
        foreach (var item in translation.Texts)
        {
            if (item?.Elements is null)
                continue;

            foreach (var target in item.Elements)
            {
                if (string.IsNullOrWhiteSpace(target))
                    continue;
                if (overwrite || !valuesByTarget.ContainsKey(target))
                    valuesByTarget[target] = item.Text;
            }
        }
    }

    private static bool IsValidLanguageCode(string code)
    {
        try
        {
            _ = CultureInfo.GetCultureInfo(code);
            return code.Length == 2;
        }
        catch (CultureNotFoundException)
        {
            return false;
        }
    }

    private static IEnumerable<string> EnumerateFiles(string rootDirectory, string wildcard)
    {
        var pendingDirectories = new Stack<string>();
        pendingDirectories.Push(rootDirectory);
        while (pendingDirectories.TryPop(out var directory))
        {
            string[] files;
            try
            {
                files = Directory.GetFiles(directory, wildcard, SearchOption.TopDirectoryOnly);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                files = [];
            }

            foreach (var file in files)
                yield return file;

            string[] childDirectories;
            try
            {
                childDirectories = Directory.GetDirectories(directory, "*", SearchOption.TopDirectoryOnly);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var child in childDirectories)
            {
                try
                {
                    if ((File.GetAttributes(child) & FileAttributes.ReparsePoint) == 0)
                        pendingDirectories.Push(child);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    // Skip links and directories that are no longer accessible.
                }
            }
        }
    }

    private static int GetDirectoryDepth(string path, string rootDirectory) =>
        Path.GetRelativePath(rootDirectory, Path.GetDirectoryName(path) ?? rootDirectory)
            .Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries)
            .Length;
}
