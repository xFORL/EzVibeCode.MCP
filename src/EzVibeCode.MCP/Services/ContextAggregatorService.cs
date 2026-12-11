using System.Text;
using EzVibeCode.MCP.Models;
using Microsoft.ML.Tokenizers;

namespace EzVibeCode.MCP.Services;

public sealed record ExtensionStat(string Extension, int FileCount, long Tokens);

public sealed record ProjectStatsResult(
    string ProjectPath,
    string? DetectedProfile,
    int TotalFiles,
    long TotalTokens,
    IReadOnlyList<ExtensionStat> ByExtension);

public sealed record CollectContextResult(
    string ProjectPath,
    string? DetectedProfile,
    OutputFormat Format,
    int TotalFiles,
    long TotalTokens,
    int Part,
    int TotalParts,
    string Content,
    string? SavedFilePath);

/// <summary>
/// Сервис агрегации контекста, анализа статистики и чтения файлов проекта для MCP-инструментов.
/// </summary>
public class ContextAggregatorService
{
    private readonly ConfigService _configService;
    private readonly ProjectAnalyzerService _analyzer;
    private static readonly Tokenizer _tokenizer = TiktokenTokenizer.CreateForModel("gpt-4o");

    private const long MaxFileSizeBytes = 1_048_576; // 1 MB limit
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    public ContextAggregatorService(ConfigService configService, ProjectAnalyzerService analyzer)
    {
        _configService = configService;
        _analyzer = analyzer;
    }

    public (string Tree, string? EffectiveProfile) GetTree(
        string projectPath,
        string? profile = null,
        string[]? userIgnores = null,
        bool noTests = false,
        int? maxDepth = null)
    {
        string fullProjectPath = ValidateProjectPath(projectPath);
        var (config, effectiveProfile) = _configService.CreateEffectiveConfig(fullProjectPath, profile, _analyzer);
        var filter = new FileFilterService(config);
        var treeService = new TreeGeneratorService(filter);
        var ignoreSet = BuildIgnoreSet(userIgnores);

        string rootName = Path.GetFileName(fullProjectPath);
        if (string.IsNullOrEmpty(rootName))
            rootName = fullProjectPath;

        var lines = treeService.Generate(fullProjectPath, ignoreSet, config.FileName, noTests, maxDepth);
        string tree = rootName + "/\n" + string.Join("\n", lines);
        return (tree, effectiveProfile);
    }

    public ProjectStatsResult GetStats(
        string projectPath,
        string? profile = null,
        string[]? userIgnores = null,
        bool noTests = false,
        string? grepPattern = null)
    {
        string fullProjectPath = ValidateProjectPath(projectPath);
        var (config, effectiveProfile) = _configService.CreateEffectiveConfig(fullProjectPath, profile, _analyzer);
        var filter = new FileFilterService(config);
        var ignoreSet = BuildIgnoreSet(userIgnores);

        var statsPerExt = new Dictionary<string, (int Count, long Tokens)>(StringComparer.OrdinalIgnoreCase);
        int totalFiles = 0;
        long totalTokens = 0;

        foreach (var (relPath, content) in EnumerateAllowedFiles(fullProjectPath, fullProjectPath, config.FileName, filter, ignoreSet, noTests, grepPattern))
        {
            string formattedBlock = FormatFileBlock(relPath, content, OutputFormat.Xml);
            int tokens = _tokenizer.CountTokens(formattedBlock);
            totalFiles++;
            totalTokens += tokens;

            string ext = Path.GetExtension(relPath).ToLowerInvariant();
            if (string.IsNullOrEmpty(ext))
                ext = "(без расширения)";

            statsPerExt[ext] = statsPerExt.TryGetValue(ext, out var stat)
                ? (stat.Count + 1, stat.Tokens + tokens)
                : (1, tokens);
        }

        var orderedStats = statsPerExt
            .OrderByDescending(kvp => kvp.Value.Tokens)
            .Select(kvp => new ExtensionStat(kvp.Key, kvp.Value.Count, kvp.Value.Tokens))
            .ToList();

        return new ProjectStatsResult(fullProjectPath, effectiveProfile, totalFiles, totalTokens, orderedStats);
    }

    public CollectContextResult CollectContext(
        string projectPath,
        OutputFormat format = OutputFormat.Xml,
        string? profile = null,
        string[]? userIgnores = null,
        bool noTree = false,
        bool noTests = false,
        bool minify = false,
        string? grepPattern = null,
        string? prompt = null,
        int splitLimit = 0,
        int part = 1,
        bool saveToFile = false,
        string? customFilename = null)
    {
        if (part < 1)
            throw new ArgumentOutOfRangeException(nameof(part), "Номер части (part) должен быть >= 1.");

        string fullProjectPath = ValidateProjectPath(projectPath);
        var (config, effectiveProfile) = _configService.CreateEffectiveConfig(fullProjectPath, profile, _analyzer);
        var filter = new FileFilterService(config);
        var treeService = new TreeGeneratorService(filter);
        var ignoreSet = BuildIgnoreSet(userIgnores);

        string baseFilename = !string.IsNullOrWhiteSpace(customFilename)
            ? Path.GetFileName(customFilename)
            : config.FileName;
        if (string.IsNullOrWhiteSpace(baseFilename))
            baseFilename = "all_code_context.txt";

        var chunks = new List<StringBuilder> { new() };
        long currentChunkTokens = 0;
        long totalTokens = 0;
        int totalFiles = 0;

        void AppendBlock(string block)
        {
            int blockTokens = _tokenizer.CountTokens(block);
            if (splitLimit > 0 && currentChunkTokens > 0 && currentChunkTokens + blockTokens > splitLimit)
            {
                chunks.Add(new StringBuilder());
                currentChunkTokens = 0;
            }

            chunks[^1].Append(block);
            currentChunkTokens += blockTokens;
            totalTokens += blockTokens;
        }

        if (!string.IsNullOrWhiteSpace(prompt))
            AppendBlock(FormatPrompt(prompt, format));

        if (!noTree)
        {
            string rootName = Path.GetFileName(fullProjectPath);
            if (string.IsNullOrEmpty(rootName))
                rootName = fullProjectPath;

            var treeLines = treeService.Generate(fullProjectPath, ignoreSet, baseFilename, noTests);
            string rawTree = rootName + "/\n" + string.Join("\n", treeLines);
            AppendBlock(FormatTree(rawTree, format));
        }

        foreach (var (relPath, rawContent) in EnumerateAllowedFiles(fullProjectPath, fullProjectPath, baseFilename, filter, ignoreSet, noTests, grepPattern))
        {
            string content = minify ? MinifyContent(rawContent) : rawContent;
            if (string.IsNullOrWhiteSpace(content))
                continue;

            AppendBlock(FormatFileBlock(relPath, content, format));
            totalFiles++;
        }

        int totalParts = chunks.Count;
        int requestedIndex = Math.Min(part, totalParts) - 1;
        string selectedContent = chunks[requestedIndex].ToString();

        string? savedPath = null;
        if (saveToFile)
        {
            string evcDir = Path.Combine(fullProjectPath, ".evc");
            Directory.CreateDirectory(evcDir);

            string ext = Path.GetExtension(baseFilename);
            string nameWithoutExt = Path.GetFileNameWithoutExtension(baseFilename);

            for (int i = 0; i < chunks.Count; i++)
            {
                string fileName = splitLimit <= 0
                    ? baseFilename
                    : $"{nameWithoutExt}_part{i + 1}{ext}";
                string outputPath = Path.Combine(evcDir, fileName);
                File.WriteAllText(outputPath, chunks[i].ToString(), Encoding.UTF8);

                if (i == requestedIndex)
                    savedPath = outputPath;
            }
        }

        return new CollectContextResult(
            fullProjectPath,
            effectiveProfile,
            format,
            totalFiles,
            totalTokens,
            requestedIndex + 1,
            totalParts,
            selectedContent,
            savedPath);
    }

    public (string Content, int FilesRead, long TotalTokens, IReadOnlyList<string> Errors) ReadFiles(
        string projectPath,
        string[] relativePaths,
        OutputFormat format = OutputFormat.Xml,
        bool minify = false)
    {
        string fullProjectPath = ValidateProjectPath(projectPath);
        string normalizedRoot = Path.GetFullPath(fullProjectPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            + Path.DirectorySeparatorChar;

        var sb = new StringBuilder();
        var errors = new List<string>();
        int filesRead = 0;
        long totalTokens = 0;

        foreach (string rel in relativePaths)
        {
            if (string.IsNullOrWhiteSpace(rel))
                continue;

            string candidate = Path.GetFullPath(Path.Combine(fullProjectPath, rel));
            if (!candidate.StartsWith(normalizedRoot, StringComparison.OrdinalIgnoreCase))
            {
                errors.Add($"{rel}: путь выходит за пределы корня проекта.");
                continue;
            }

            if (!File.Exists(candidate))
            {
                errors.Add($"{rel}: файл не найден.");
                continue;
            }

            try
            {
                if (new FileInfo(candidate).Length > MaxFileSizeBytes)
                {
                    errors.Add($"{rel}: превышает лимит 1 МБ.");
                    continue;
                }

                string content = File.ReadAllText(candidate, StrictUtf8);
                if (minify)
                    content = MinifyContent(content);

                string relNormalized = Path.GetRelativePath(fullProjectPath, candidate).Replace('\\', '/');
                string formatted = FormatFileBlock(relNormalized, content, format);
                totalTokens += _tokenizer.CountTokens(formatted);
                sb.Append(formatted);
                filesRead++;
            }
            catch (DecoderFallbackException)
            {
                errors.Add($"{rel}: бинарный файл или невалидная UTF-8 кодировка.");
            }
            catch (Exception ex)
            {
                errors.Add($"{rel}: ошибка чтения ({ex.Message}).");
            }
        }

        return (sb.ToString(), filesRead, totalTokens, errors);
    }

    private static IEnumerable<(string RelPath, string Content)> EnumerateAllowedFiles(
        string dirPath,
        string rootDir,
        string baseFilename,
        FileFilterService filter,
        HashSet<string> userIgnores,
        bool noTests,
        string? grepPattern)
    {
        string[] files;
        try { files = Directory.GetFiles(dirPath); }
        catch { yield break; }

        Array.Sort(files, StringComparer.OrdinalIgnoreCase);

        string outputNameWithoutExt = Path.GetFileNameWithoutExtension(baseFilename);
        string outputExt = Path.GetExtension(baseFilename);

        foreach (string filePath in files)
        {
            string fileName = Path.GetFileName(filePath);

            if (fileName.Equals(baseFilename, StringComparison.OrdinalIgnoreCase) ||
                (fileName.StartsWith(outputNameWithoutExt + "_part", StringComparison.OrdinalIgnoreCase) &&
                 fileName.EndsWith(outputExt, StringComparison.OrdinalIgnoreCase)))
                continue;

            if (userIgnores.Contains(fileName))
                continue;

            if (!filter.IsFileAllowed(fileName))
                continue;

            if (noTests && FileFilterService.IsTestFile(fileName))
                continue;

            string fullPath = Path.GetFullPath(filePath);
            long length;
            try { length = new FileInfo(fullPath).Length; }
            catch { continue; }

            if (length > MaxFileSizeBytes)
                continue;

            string content;
            try { content = File.ReadAllText(fullPath, StrictUtf8); }
            catch { continue; }

            if (string.IsNullOrWhiteSpace(content))
                continue;

            if (!string.IsNullOrWhiteSpace(grepPattern) &&
                !content.Contains(grepPattern, StringComparison.OrdinalIgnoreCase))
                continue;

            string relPath = Path.GetRelativePath(rootDir, filePath).Replace('\\', '/');
            yield return (relPath, content);
        }

        string[] subDirs;
        try { subDirs = Directory.GetDirectories(dirPath); }
        catch { yield break; }

        Array.Sort(subDirs, StringComparer.OrdinalIgnoreCase);

        foreach (string subDir in subDirs)
        {
            string dirName = Path.GetFileName(subDir);
            if (dirName.Equals(".evc", StringComparison.OrdinalIgnoreCase) ||
                dirName.Equals("evc", StringComparison.OrdinalIgnoreCase))
                continue;

            if (noTests && FileFilterService.IsTestDir(dirName))
                continue;

            if (filter.IsDirAllowed(dirName, userIgnores))
            {
                foreach (var item in EnumerateAllowedFiles(subDir, rootDir, baseFilename, filter, userIgnores, noTests, grepPattern))
                {
                    yield return item;
                }
            }
        }
    }

    private static string ValidateProjectPath(string projectPath)
    {
        if (string.IsNullOrWhiteSpace(projectPath))
            throw new ArgumentException("Параметр projectPath не может быть пустым.", nameof(projectPath));

        string fullPath = Path.GetFullPath(projectPath);
        if (!Directory.Exists(fullPath))
            throw new DirectoryNotFoundException($"Директория проекта не найдена: {fullPath}");

        return fullPath;
    }

    private static HashSet<string> BuildIgnoreSet(string[]? userIgnores) =>
        userIgnores is null || userIgnores.Length == 0
            ? new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>(userIgnores, StringComparer.OrdinalIgnoreCase);

    internal static string MinifyContent(string content)
    {
        var sb = new StringBuilder(content.Length);
        foreach (var line in content.AsSpan().EnumerateLines())
        {
            var trimmed = line.TrimEnd();
            if (!trimmed.IsEmpty)
            {
                sb.Append(trimmed);
                sb.Append(Environment.NewLine);
            }
        }
        while (sb.Length > 0 && (sb[^1] == '\n' || sb[^1] == '\r' || char.IsWhiteSpace(sb[^1])))
        {
            sb.Length--;
        }
        return sb.ToString();
    }

    private static string FormatPrompt(string prompt, OutputFormat format) =>
        format switch
        {
            OutputFormat.Xml => $"<prompt>\n{prompt}\n</prompt>\n\n",
            OutputFormat.Markdown => $"### ЗАДАЧА\n{prompt}\n\n",
            _ => $"{new string('=', 70)}\n| {"ЗАДАЧА".PadLeft(38).PadRight(66)} |\n{new string('=', 70)}\n{prompt}\n\n"
        };

    private static string FormatTree(string rawTree, OutputFormat format) =>
        format switch
        {
            OutputFormat.Xml => $"<project_tree>\n{rawTree}\n</project_tree>\n\n",
            OutputFormat.Markdown => $"### Структура проекта\n```text\n{rawTree}\n```\n\n",
            _ => $"\n\n{new string('=', 70)}\n| {"СТРУКТУРА ПРОЕКТА / ДЕРЕВО".PadLeft(48).PadRight(66)} |\n{new string('=', 70)}\n\n{rawTree}\n"
        };

    private static string FormatFileBlock(string relPath, string content, OutputFormat format)
    {
        switch (format)
        {
            case OutputFormat.Xml:
                return $"<file path=\"{relPath}\">\n{content}\n</file>\n\n";

            case OutputFormat.Markdown:
                string extension = Path.GetExtension(relPath).TrimStart('.');
                if (string.IsNullOrEmpty(extension))
                    extension = "text";
                string fence = content.Contains("```") ? "````" : "```";
                return $"### Файл: {relPath}\n{fence}{extension}\n{content}\n{fence}\n\n";

            case OutputFormat.Classic:
            default:
                int innerWidth = Math.Max(68, relPath.Length + 4);
                int padding = innerWidth - relPath.Length;
                int padLeft = padding / 2;
                int padRight = padding - padLeft;

                var sb = new StringBuilder(innerWidth * 3 + content.Length + 16);
                sb.Append("\n\n|");
                sb.Append('-', innerWidth);
                sb.Append("|\n|");
                sb.Append(' ', padLeft);
                sb.Append(relPath);
                sb.Append(' ', padRight);
                sb.Append("|\n|");
                sb.Append('-', innerWidth);
                sb.Append("|\n\n");
                sb.Append(content);
                sb.Append('\n');
                return sb.ToString();
        }
    }
}
