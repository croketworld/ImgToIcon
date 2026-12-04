using System.Reflection;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

namespace CroketWorld.ImgToIconGUI.Configuration;

/// <summary>Discovers, loads, merges, and saves reusable application configuration files.</summary>
[SuppressMessage("Design", "CA1515", Justification = "This manager is intentionally public for reuse by other application projects.")]
public sealed class CrkwAppConfigManager
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    private readonly Assembly _applicationAssembly;
    private readonly string _applicationName;
    private readonly string _applicationVersion;
    private readonly string _applicationDirectory;
    private readonly string? _userConfigDirectory;

    /// <summary>Initializes a configuration manager for an application assembly.</summary>
    /// <param name="applicationAssembly">The assembly that owns the configuration resources.</param>
    /// <param name="applicationDirectory">The directory to scan, or the application base directory.</param>
    /// <param name="userConfigDirectory">An alternate per-user configuration root, primarily for isolated hosts and tests.</param>
    public CrkwAppConfigManager(
        Assembly applicationAssembly,
        string? applicationDirectory = null,
        string? userConfigDirectory = null)
    {
        ArgumentNullException.ThrowIfNull(applicationAssembly);
        _applicationAssembly = applicationAssembly;
        _applicationName = applicationAssembly.GetName().Name ?? throw new ArgumentException("The assembly has no name.", nameof(applicationAssembly));
        _applicationVersion = applicationAssembly.GetName().Version?.ToString(3) ?? "1.0.0";
        _applicationDirectory = Path.GetFullPath(applicationDirectory ?? AppContext.BaseDirectory);
        _userConfigDirectory = userConfigDirectory is null ? null : Path.GetFullPath(userConfigDirectory);
    }

    /// <summary>Loads embedded defaults, discovered application files, and the per-user override.</summary>
    /// <param name="cancellationToken">Cancels file loading.</param>
    /// <returns>Configurations ordered from lowest to highest precedence.</returns>
    public async Task<CrkwAppConfigs> LoadAsync(CancellationToken cancellationToken = default)
    {
        var configs = new CrkwAppConfigs();
        var resourceSuffix = $".{_applicationName}.config.json";
        var resourceName = _applicationAssembly.GetManifestResourceNames()
            .FirstOrDefault(name => name.EndsWith(resourceSuffix, StringComparison.OrdinalIgnoreCase));
        if (resourceName is not null)
        {
            var stream = _applicationAssembly.GetManifestResourceStream(resourceName);
            if (stream is not null)
            {
                await using (stream.ConfigureAwait(false))
                {
                    if (await JsonSerializer.DeserializeAsync<CrkwAppConfig>(stream, SerializerOptions, cancellationToken).ConfigureAwait(false) is { } embedded)
                        AddIfForThisApplication(configs, embedded);
                }
            }
        }

        foreach (var path in EnumerateFiles(_applicationDirectory, $"{_applicationName}.config.json")
                     .OrderBy(path => GetDirectoryDepth(path, _applicationDirectory))
                     .ThenBy(path => path, StringComparer.OrdinalIgnoreCase))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var config = await ReadFileAsync(path, cancellationToken).ConfigureAwait(false);
            if (config is not null)
                AddIfForThisApplication(configs, config);
        }

        var userPath = GetUserConfigPath();
        if (File.Exists(userPath))
        {
            var userConfig = await ReadFileAsync(userPath, cancellationToken).ConfigureAwait(false);
            if (userConfig is not null)
                AddIfForThisApplication(configs, userConfig);
        }

        if (configs.Count == 0)
            configs.Add(new CrkwAppConfig { AppName = _applicationName, AppVersion = _applicationVersion });
        return configs;
    }

    /// <summary>Saves the user configuration atomically in a writable per-user folder.</summary>
    /// <param name="config">The merged configuration to persist.</param>
    /// <param name="cancellationToken">Cancels file writing.</param>
    /// <returns>The full path of the saved file.</returns>
    public async Task<string> SaveUserConfigAsync(CrkwAppConfig config, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(config);
        config.AppName = _applicationName;
        config.AppVersion = _applicationVersion;
        var path = GetUserConfigPath();
        var directory = Path.GetDirectoryName(path)!;
        Directory.CreateDirectory(directory);
        var temporaryPath = Path.Combine(directory, $".{_applicationName}.{Guid.NewGuid():N}.tmp");
        try
        {
            var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, useAsync: true);
            await using (stream.ConfigureAwait(false))
                await JsonSerializer.SerializeAsync(stream, config, SerializerOptions, cancellationToken).ConfigureAwait(false);
            File.Move(temporaryPath, path, overwrite: true);
            return path;
        }
        finally
        {
            if (File.Exists(temporaryPath))
                File.Delete(temporaryPath);
        }
    }

    private static IEnumerable<string> EnumerateFiles(string rootDirectory, string fileName)
    {
        var pendingDirectories = new Stack<string>();
        pendingDirectories.Push(rootDirectory);
        while (pendingDirectories.TryPop(out var directory))
        {
            string[] files;
            try
            {
                files = Directory.GetFiles(directory, fileName, SearchOption.TopDirectoryOnly);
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

    private static async Task<CrkwAppConfig?> ReadFileAsync(string path, CancellationToken cancellationToken)
    {
        try
        {
            var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, useAsync: true);
            await using (stream.ConfigureAwait(false))
                return await JsonSerializer.DeserializeAsync<CrkwAppConfig>(stream, SerializerOptions, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    private void AddIfForThisApplication(CrkwAppConfigs configs, CrkwAppConfig config)
    {
        if (string.Equals(config.AppName, _applicationName, StringComparison.OrdinalIgnoreCase))
            configs.Add(config);
    }

    private string GetUserConfigPath()
    {
        if (_userConfigDirectory is not null)
            return Path.Combine(_userConfigDirectory, "CroketWorld", _applicationName, $"{_applicationName}.config.json");

        var localData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(localData))
            localData = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return Path.Combine(localData, "CroketWorld", _applicationName, $"{_applicationName}.config.json");
    }

    private static int GetDirectoryDepth(string path, string rootDirectory) =>
        Path.GetRelativePath(rootDirectory, Path.GetDirectoryName(path) ?? rootDirectory)
            .Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries)
            .Length;
}
