using System.Text.Json;
using EzVibeCode.MCP.Models;

namespace EzVibeCode.MCP.Services;

/// <summary>
/// Сервис загрузки, нормализации и клонирования конфигурации из config.json.
/// </summary>
public class ConfigService
{
    private readonly AppConfig _baseConfig;

    public ConfigService()
    {
        _baseConfig = LoadFromDisk();
    }

    public IReadOnlyDictionary<string, ProfileConfig> Profiles => _baseConfig.Profiles;

    /// <summary>
    /// Создаёт изолированную конфигурацию для конкретного проекта и профиля.
    /// </summary>
    public (AppConfig Config, string? EffectiveProfile) CreateEffectiveConfig(
        string projectDir,
        string? requestedProfile,
        ProjectAnalyzerService analyzer)
    {
        var config = _baseConfig.Clone();
        string? effectiveProfile = requestedProfile;

        if (string.IsNullOrWhiteSpace(effectiveProfile) ||
            effectiveProfile.Equals("auto", StringComparison.OrdinalIgnoreCase))
        {
            effectiveProfile = analyzer.DetectProfile(projectDir) ?? _baseConfig.DefaultProfile;
        }

        ApplyProfile(config, effectiveProfile);
        analyzer.ParseGitIgnore(projectDir, config);

        return (config, effectiveProfile);
    }

    private static AppConfig LoadFromDisk()
    {
        string configPath = Path.Combine(AppContext.BaseDirectory, "config.json");
        if (!File.Exists(configPath))
        {
            throw new FileNotFoundException($"Файл config.json не найден по пути: {configPath}", configPath);
        }

        string json = File.ReadAllText(configPath, System.Text.Encoding.UTF8);
        var options = new JsonSerializerOptions
        {
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        };

        AppConfig config = JsonSerializer.Deserialize<AppConfig>(json, options)
            ?? throw new InvalidOperationException("Файл config.json пуст или содержит невалидный JSON.");

        config.AllowedDirs = ToIgnoreCaseSet(config.AllowedDirs);
        config.AllowedFiles = ToIgnoreCaseSet(config.AllowedFiles);
        config.AllowedExtensions = NormalizeExtensionSet(config.AllowedExtensions);
        config.IgnoreDirs = ToIgnoreCaseSet(config.IgnoreDirs);
        config.IgnoreFiles = ToIgnoreCaseSet(config.IgnoreFiles);
        config.IgnoreExtensions = NormalizeExtensionSet(config.IgnoreExtensions);

        if (config.Profiles != null)
        {
            var normalizedProfiles = new Dictionary<string, ProfileConfig>(StringComparer.OrdinalIgnoreCase);
            foreach (var kvp in config.Profiles)
            {
                var p = kvp.Value;
                p.AllowedDirs = ToIgnoreCaseSet(p.AllowedDirs);
                p.AllowedFiles = ToIgnoreCaseSet(p.AllowedFiles);
                p.AllowedExtensions = NormalizeExtensionSet(p.AllowedExtensions);
                p.IgnoreDirs = ToIgnoreCaseSet(p.IgnoreDirs);
                p.IgnoreFiles = ToIgnoreCaseSet(p.IgnoreFiles);
                p.IgnoreExtensions = NormalizeExtensionSet(p.IgnoreExtensions);
                normalizedProfiles[kvp.Key] = p;
            }
            config.Profiles = normalizedProfiles;
        }
        else
        {
            config.Profiles = new Dictionary<string, ProfileConfig>(StringComparer.OrdinalIgnoreCase);
        }

        return config;
    }

    private static void ApplyProfile(AppConfig config, string? profileName)
    {
        if (string.IsNullOrWhiteSpace(profileName))
            return;

        if (config.Profiles.TryGetValue(profileName, out var profileConfig))
        {
            config.AllowedDirs.UnionWith(profileConfig.AllowedDirs);
            config.AllowedFiles.UnionWith(profileConfig.AllowedFiles);
            config.AllowedExtensions.UnionWith(profileConfig.AllowedExtensions);
            config.IgnoreDirs.UnionWith(profileConfig.IgnoreDirs);
            config.IgnoreFiles.UnionWith(profileConfig.IgnoreFiles);
            config.IgnoreExtensions.UnionWith(profileConfig.IgnoreExtensions);
        }
    }

    private static HashSet<string> ToIgnoreCaseSet(IEnumerable<string>? source) =>
        source is null
            ? new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>(source, StringComparer.OrdinalIgnoreCase);

    private static HashSet<string> NormalizeExtensionSet(IEnumerable<string>? source)
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (source is null)
            return result;

        foreach (string ext in source)
        {
            if (string.IsNullOrWhiteSpace(ext))
                continue;

            string trimmed = ext.Trim();
            result.Add(trimmed.StartsWith('.') ? trimmed : "." + trimmed);
        }

        return result;
    }
}
