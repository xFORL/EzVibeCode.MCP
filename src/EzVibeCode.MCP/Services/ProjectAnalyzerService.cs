using EzVibeCode.MCP.Models;

namespace EzVibeCode.MCP.Services;

/// <summary>
/// Сервис для авто-определения профиля проекта и чтения .gitignore.
/// </summary>
public class ProjectAnalyzerService
{
    public string? DetectProfile(string currentDir)
    {
        try
        {
            var files = Directory.GetFiles(currentDir, "*", SearchOption.TopDirectoryOnly)
                .Select(f => Path.GetFileName(f)!)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            if (files.Contains("package.json"))
                return "node";

            if (files.Contains("requirements.txt") || files.Contains("pyproject.toml") || files.Contains("Pipfile") ||
                files.Contains("main.py") || files.Contains("setup.py") || files.Contains("manage.py"))
                return "python";

            if (files.Contains("go.mod"))
                return "go";

            if (files.Contains("Cargo.toml"))
                return "rust";

            if (files.Contains("pom.xml") || files.Contains("build.gradle") || files.Contains("build.gradle.kts"))
                return "java";

            if (files.Any(f => f.EndsWith(".sln", StringComparison.OrdinalIgnoreCase) ||
                               f.EndsWith(".slnx", StringComparison.OrdinalIgnoreCase) ||
                               f.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase)))
            {
                if (IsRazorDirectory(currentDir))
                    return "razor";

                try
                {
                    foreach (var subDir in Directory.GetDirectories(currentDir, "*", SearchOption.TopDirectoryOnly))
                    {
                        string subDirName = Path.GetFileName(subDir);
                        if (subDirName.StartsWith('.') ||
                            subDirName.Equals("bin", StringComparison.OrdinalIgnoreCase) ||
                            subDirName.Equals("obj", StringComparison.OrdinalIgnoreCase) ||
                            subDirName.Equals("packages", StringComparison.OrdinalIgnoreCase) ||
                            subDirName.Equals("node_modules", StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        if (IsRazorDirectory(subDir))
                            return "razor";
                    }
                }
                catch { }

                return "dotnet";
            }
        }
        catch { }

        return null;
    }

    private static bool IsRazorDirectory(string dirPath)
    {
        try
        {
            var files = Directory.GetFiles(dirPath, "*", SearchOption.TopDirectoryOnly)
                .Select(d => Path.GetFileName(d)!)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            if (files.Any(f => f.EndsWith(".cshtml", StringComparison.OrdinalIgnoreCase) ||
                               f.EndsWith(".razor", StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }

            var dirs = Directory.GetDirectories(dirPath, "*", SearchOption.TopDirectoryOnly)
                .Select(d => Path.GetFileName(d)!)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            if (dirs.Contains("Pages") || dirs.Contains("Views") || dirs.Contains("Areas") || dirs.Contains("Components"))
            {
                return true;
            }
        }
        catch { }

        return false;
    }

    public void ParseGitIgnore(string currentDir, AppConfig config)
    {
        string gitignorePath = Path.Combine(currentDir, ".gitignore");
        if (!File.Exists(gitignorePath))
            return;

        try
        {
            foreach (var line in File.ReadAllLines(gitignorePath))
            {
                string rule = line.Trim();
                if (string.IsNullOrWhiteSpace(rule) || rule.StartsWith('#') || rule.StartsWith('!'))
                    continue;

                rule = rule.Replace('\\', '/');
                if (rule.StartsWith('/'))
                    rule = rule[1..];

                if (rule.StartsWith("*.") && !rule.Contains('/'))
                {
                    config.IgnoreExtensions.Add(rule[1..]);
                    continue;
                }

                if (rule.EndsWith('/'))
                {
                    string dirName = rule.TrimEnd('/');
                    if (!dirName.Contains('/'))
                        config.IgnoreDirs.Add(dirName);
                }
                else
                {
                    bool isDotPrefixedSingleToken = rule.StartsWith('.') && !rule[1..].Contains('.') && !rule.Contains('/') && !rule.Contains('*');

                    if ((!rule.Contains('.') && !rule.Contains('/')) || isDotPrefixedSingleToken)
                    {
                        config.IgnoreDirs.Add(rule);
                        config.IgnoreFiles.Add(rule);
                    }
                    else if (!rule.Contains('/') && !rule.Contains('*'))
                    {
                        config.IgnoreFiles.Add(rule);
                    }
                }
            }
        }
        catch { }
    }
}
