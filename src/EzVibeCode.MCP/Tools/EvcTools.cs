using System.ComponentModel;
using System.Text;
using EzVibeCode.MCP.Models;
using EzVibeCode.MCP.Services;
using ModelContextProtocol.Server;

namespace EzVibeCode.MCP.Tools;

[McpServerToolType]
public sealed class EvcTools
{
    [McpServerTool(Name = "evc_tree")]
    [Description("Возвращает дерево файлов и папок проекта с учётом .gitignore и авто-определённого профиля стека (dotnet, razor, node, python, java, go, rust).")]
    public static string GetProjectTree(
        ContextAggregatorService aggregator,
        [Description("Абсолютный путь к корневой директории проекта.")] string projectPath,
        [Description("Профиль фильтрации (auto, default, dotnet, razor, node, python, java, go, rust). По умолчанию auto.")] string? profile = null,
        [Description("Дополнительные имена папок или файлов для исключения.")] string[]? ignore = null,
        [Description("Исключить тестовые файлы и директории.")] bool noTests = false,
        [Description("Максимальная глубина вложенности дерева (null — без ограничений).")] int? maxDepth = null)
    {
        var (tree, effectiveProfile) = aggregator.GetTree(projectPath, profile, ignore, noTests, maxDepth);
        return $"Профиль: {effectiveProfile ?? "default"}\n\n{tree}";
    }

    [McpServerTool(Name = "evc_stats")]
    [Description("Анализирует проект: определяет профиль стека, количество файлов и точное число токенов (GPT-4o o200k_base) с разбивкой по расширениям без возврата исходного кода.")]
    public static string GetProjectStats(
        ContextAggregatorService aggregator,
        [Description("Абсолютный путь к корневой директории проекта.")] string projectPath,
        [Description("Профиль фильтрации (auto, default, dotnet, razor, node, python, java, go, rust).")] string? profile = null,
        [Description("Дополнительные имена папок или файлов для исключения.")] string[]? ignore = null,
        [Description("Исключить тестовые файлы и директории.")] bool noTests = false,
        [Description("Учитывать только файлы, содержащие указанную подстроку (без учёта регистра).")] string? grepPattern = null)
    {
        var stats = aggregator.GetStats(projectPath, profile, ignore, noTests, grepPattern);

        var sb = new StringBuilder();
        sb.AppendLine($"Проект: {stats.ProjectPath}");
        sb.AppendLine($"Профиль: {stats.DetectedProfile ?? "default"}");
        sb.AppendLine($"Всего файлов: {stats.TotalFiles}");
        sb.AppendLine($"Всего токенов (o200k_base): {stats.TotalTokens:N0}");
        sb.AppendLine();
        sb.AppendLine("| Расширение | Файлов | Токенов | Доля |");
        sb.AppendLine("|---|---:|---:|---:|");

        foreach (var ext in stats.ByExtension)
        {
            double pct = stats.TotalTokens > 0 ? (double)ext.Tokens / stats.TotalTokens * 100.0 : 0.0;
            sb.AppendLine($"| {ext.Extension} | {ext.FileCount} | {ext.Tokens:N0} | {pct:F1}% |");
        }

        return sb.ToString();
    }

    [McpServerTool(Name = "evc_collect")]
    [Description("Собирает исходный код проекта в единый контекст (XML, Markdown или Classic) с учётом .gitignore, профилей, минификации, grep-фильтра и нарезки по лимиту токенов.")]
    public static string CollectContext(
        ContextAggregatorService aggregator,
        [Description("Абсолютный путь к корневой директории проекта.")] string projectPath,
        [Description("Формат вывода: xml (рекомендуется для LLM), markdown или classic.")] string format = "xml",
        [Description("Профиль фильтрации (auto, default, dotnet, razor, node, python, java, go, rust).")] string? profile = null,
        [Description("Дополнительные имена папок или файлов для исключения.")] string[]? ignore = null,
        [Description("Не включать дерево проекта в начало вывода.")] bool noTree = false,
        [Description("Исключить тестовые файлы и директории.")] bool noTests = false,
        [Description("Удалять пустые строки и хвостовые пробелы (сохраняя отступы).")] bool minify = false,
        [Description("Включать только файлы, содержащие указанную подстроку (без учёта регистра).")] string? grepPattern = null,
        [Description("Опциональный заголовок/инструкция для встраивания в начало контекста.")] string? prompt = null,
        [Description("Лимит токенов на одну часть (0 — не разбивать на части).")] int splitLimit = 0,
        [Description("Номер возвращаемой части при разбиении (начиная с 1).")] int part = 1,
        [Description("Сохранить результат на диск в папку .evc/ внутри проекта.")] bool saveToFile = false,
        [Description("Имя файла при сохранении на диск (по умолчанию all_code_context.txt).")] string? customFilename = null)
    {
        var outputFormat = ParseFormat(format);
        var result = aggregator.CollectContext(
            projectPath,
            outputFormat,
            profile,
            ignore,
            noTree,
            noTests,
            minify,
            grepPattern,
            prompt,
            splitLimit,
            part,
            saveToFile,
            customFilename);

        var header = new StringBuilder();
        header.AppendLine($"<!-- EVC: profile={result.DetectedProfile ?? "default"}, format={result.Format}, files={result.TotalFiles}, total_tokens={result.TotalTokens}, part={result.Part}/{result.TotalParts} -->");
        if (!string.IsNullOrEmpty(result.SavedFilePath))
            header.AppendLine($"<!-- Saved: {result.SavedFilePath} -->");

        header.Append(result.Content);
        return header.ToString();
    }

    [McpServerTool(Name = "evc_read_files")]
    [Description("Читает указанные файлы проекта по относительным путям, форматирует их в XML/Markdown/Classic и подсчитывает токены.")]
    public static string ReadProjectFiles(
        ContextAggregatorService aggregator,
        [Description("Абсолютный путь к корневой директории проекта.")] string projectPath,
        [Description("Список относительных путей к файлам внутри проекта.")] string[] relativePaths,
        [Description("Формат вывода: xml, markdown или classic.")] string format = "xml",
        [Description("Удалять пустые строки и хвостовые пробелы.")] bool minify = false)
    {
        var outputFormat = ParseFormat(format);
        var (content, filesRead, totalTokens, errors) = aggregator.ReadFiles(projectPath, relativePaths, outputFormat, minify);

        var sb = new StringBuilder();
        sb.AppendLine($"<!-- EVC ReadFiles: files={filesRead}, tokens={totalTokens} -->");
        if (errors.Count > 0)
        {
            sb.AppendLine("<!-- Errors:");
            foreach (string err in errors)
                sb.AppendLine($"  - {err}");
            sb.AppendLine("-->");
        }

        sb.Append(content);
        return sb.ToString();
    }

    [McpServerTool(Name = "evc_list_profiles")]
    [Description("Возвращает список доступных профилей фильтрации из config.json с их дополнительными игнорируемыми директориями и файлами.")]
    public static string ListProfiles(ConfigService configService)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Доступные профили EVC:");
        foreach (var (name, profile) in configService.Profiles.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
        {
            string ignoreDirs = profile.IgnoreDirs.Count > 0 ? string.Join(", ", profile.IgnoreDirs) : "нет";
            string allowedFiles = profile.AllowedFiles.Count > 0 ? string.Join(", ", profile.AllowedFiles) : "нет";
            sb.AppendLine($"- **{name}**: ignore_dirs=[{ignoreDirs}], allowed_files=[{allowedFiles}]");
        }
        return sb.ToString();
    }

    private static OutputFormat ParseFormat(string? format) =>
        format?.Trim().ToLowerInvariant() switch
        {
            "markdown" or "md" => OutputFormat.Markdown,
            "classic" or "txt" => OutputFormat.Classic,
            _ => OutputFormat.Xml
        };
}
