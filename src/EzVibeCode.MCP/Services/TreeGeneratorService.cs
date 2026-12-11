namespace EzVibeCode.MCP.Services;

/// <summary>
/// Сервис генерации текстового дерева структуры проекта.
/// </summary>
public class TreeGeneratorService
{
    private readonly FileFilterService _filter;

    private readonly record struct TreeItem(string FullPath, string Name, bool IsDirectory);

    public TreeGeneratorService(FileFilterService filter)
    {
        _filter = filter;
    }

    public List<string> Generate(
        string dirPath,
        HashSet<string> userIgnores,
        string outputFile,
        bool noTests = false,
        int? maxDepth = null,
        int currentDepth = 0,
        string prefix = "")
    {
        if (maxDepth.HasValue && currentDepth >= maxDepth.Value)
            return [];

        string[] entries;
        try
        {
            entries = Directory.GetFileSystemEntries(dirPath);
        }
        catch
        {
            return [];
        }

        var items = new List<TreeItem>(entries.Length);
        foreach (string e in entries)
        {
            string name = Path.GetFileName(e);
            if (name.Equals(outputFile, StringComparison.OrdinalIgnoreCase) ||
                name.Equals(".evc", StringComparison.OrdinalIgnoreCase))
                continue;

            bool isDir = Directory.Exists(e);

            if (noTests)
            {
                if (isDir && FileFilterService.IsTestDir(name))
                    continue;
                if (!isDir && FileFilterService.IsTestFile(name))
                    continue;
            }

            items.Add(new TreeItem(e, name, isDir));
        }

        items.Sort((a, b) =>
        {
            if (a.IsDirectory != b.IsDirectory)
                return a.IsDirectory ? -1 : 1;
            return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
        });

        var treeLines = new List<string>();

        for (int i = 0; i < items.Count; i++)
        {
            bool isLast = i == items.Count - 1;
            string pointer = isLast ? "└── " : "├── ";
            string nextPrefix = prefix + (isLast ? "    " : "│   ");

            string fullPath = items[i].FullPath;
            string name = items[i].Name;

            if (items[i].IsDirectory)
            {
                if (!_filter.IsDirAllowed(name, userIgnores))
                {
                    int fileCount = CountFilesRecursively(fullPath);
                    treeLines.Add($"{prefix}{pointer}folder*{name}* ({fileCount} файлов внутри пропущено)");
                }
                else
                {
                    treeLines.Add($"{prefix}{pointer}{name}/");
                    treeLines.AddRange(Generate(fullPath, userIgnores, outputFile, noTests, maxDepth, currentDepth + 1, nextPrefix));
                }
            }
            else
            {
                if (_filter.IsFileAllowed(name) && !userIgnores.Contains(name))
                {
                    treeLines.Add($"{prefix}{pointer}{name}");
                }
                else
                {
                    treeLines.Add($"{prefix}{pointer}{name} (файл пропущен)");
                }
            }
        }

        return treeLines;
    }

    public static int CountFilesRecursively(string dirPath)
    {
        try
        {
            return Directory.EnumerateFiles(dirPath, "*", new EnumerationOptions
            {
                RecurseSubdirectories = true,
                IgnoreInaccessible = true,
                AttributesToSkip = FileAttributes.ReparsePoint
            }).Count();
        }
        catch
        {
            return 0;
        }
    }
}
