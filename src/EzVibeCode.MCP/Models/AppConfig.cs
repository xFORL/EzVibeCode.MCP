using System.Text.Json.Serialization;

namespace EzVibeCode.MCP.Models;

/// <summary>
/// Настройки списков фильтрации для конкретного профиля.
/// </summary>
public class ProfileConfig
{
    [JsonPropertyName("ALLOWED_DIRS")]
    public HashSet<string> AllowedDirs { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    [JsonPropertyName("ALLOWED_FILES")]
    public HashSet<string> AllowedFiles { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    [JsonPropertyName("ALLOWED_EXTENSIONS")]
    public HashSet<string> AllowedExtensions { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    [JsonPropertyName("IGNORE_DIRS")]
    public HashSet<string> IgnoreDirs { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    [JsonPropertyName("IGNORE_FILES")]
    public HashSet<string> IgnoreFiles { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    [JsonPropertyName("IGNORE_EXTENSIONS")]
    public HashSet<string> IgnoreExtensions { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

/// <summary>
/// Основной класс конфигурации приложения.
/// </summary>
public class AppConfig : ProfileConfig
{
    [JsonPropertyName("FILENAME")]
    public string FileName { get; set; } = "all_code_context.txt";

    [JsonPropertyName("DEFAULT_PROFILE")]
    public string DefaultProfile { get; set; } = "default";

    [JsonPropertyName("PROFILES")]
    public Dictionary<string, ProfileConfig> Profiles { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Создаёт изолированную копию конфигурации для безопасной обработки отдельного MCP-запроса.
    /// </summary>
    public AppConfig Clone()
    {
        return new AppConfig
        {
            FileName = FileName,
            DefaultProfile = DefaultProfile,
            AllowedDirs = new HashSet<string>(AllowedDirs, StringComparer.OrdinalIgnoreCase),
            AllowedFiles = new HashSet<string>(AllowedFiles, StringComparer.OrdinalIgnoreCase),
            AllowedExtensions = new HashSet<string>(AllowedExtensions, StringComparer.OrdinalIgnoreCase),
            IgnoreDirs = new HashSet<string>(IgnoreDirs, StringComparer.OrdinalIgnoreCase),
            IgnoreFiles = new HashSet<string>(IgnoreFiles, StringComparer.OrdinalIgnoreCase),
            IgnoreExtensions = new HashSet<string>(IgnoreExtensions, StringComparer.OrdinalIgnoreCase),
            Profiles = Profiles
        };
    }
}
