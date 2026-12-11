using EzVibeCode.MCP.Models;

namespace EzVibeCode.MCP.Services;

/// <summary>
/// Сервис фильтрации файлов и директорий по белым/чёрным спискам из конфигурации.
/// </summary>
public class FileFilterService
{
    private readonly AppConfig _config;
    private readonly List<string> _compoundIgnoreExtensions;
    private readonly List<string> _compoundAllowedExtensions;

    public FileFilterService(AppConfig config)
    {
        _config = config;
        _compoundIgnoreExtensions = _config.IgnoreExtensions.Where(e => e.IndexOf('.', 1) != -1).ToList();
        _compoundAllowedExtensions = _config.AllowedExtensions.Where(e => e.IndexOf('.', 1) != -1).ToList();
    }

    public bool IsDirAllowed(string dirName, HashSet<string> userIgnores)
    {
        if (_config.IgnoreDirs.Contains(dirName) || userIgnores.Contains(dirName))
            return false;

        if (_config.AllowedDirs.Count > 0 && !_config.AllowedDirs.Contains(dirName))
            return false;

        return true;
    }

    public bool IsFileAllowed(string fileName)
    {
        if (_config.IgnoreFiles.Contains(fileName))
            return false;

        string ext = Path.GetExtension(fileName);
        if (_config.IgnoreExtensions.Contains(ext))
            return false;

        if (_compoundIgnoreExtensions.Count > 0)
        {
            foreach (string compoundExt in _compoundIgnoreExtensions)
            {
                if (fileName.EndsWith(compoundExt, StringComparison.OrdinalIgnoreCase))
                    return false;
            }
        }

        if (_config.AllowedFiles.Contains(fileName))
            return true;

        if (_config.AllowedExtensions.Contains(ext))
            return true;

        if (_compoundAllowedExtensions.Count > 0)
        {
            foreach (string compoundExt in _compoundAllowedExtensions)
            {
                if (fileName.EndsWith(compoundExt, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
        }

        return false;
    }

    public static bool IsTestDir(string dirName)
    {
        string name = dirName.ToLowerInvariant();
        return name == "test" || name == "tests" || name == "spec" || name == "specs" ||
               name == "__tests__" || name == "__mocks__" || name == ".pytest_cache" ||
               name == "unittests" || name == "unittest" ||
               name == "e2e" || name == "cypress" || name == "playwright" ||
               name.EndsWith(".tests") || name.EndsWith(".test") ||
               name.EndsWith("_tests") || name.EndsWith("_test") ||
               name.EndsWith("-tests") || name.EndsWith("-test");
    }

    public static bool IsTestFile(string fileName)
    {
        string name = fileName.ToLowerInvariant();

        if (name.EndsWith(".cs"))
            return name == "test.cs" || name == "tests.cs" ||
                   name.EndsWith(".test.cs") || name.EndsWith("_test.cs") || name.EndsWith("-test.cs") ||
                   name.EndsWith(".tests.cs") || name.EndsWith("_tests.cs") || name.EndsWith("-tests.cs") ||
                   fileName.EndsWith("Test.cs", StringComparison.Ordinal) ||
                   fileName.EndsWith("Tests.cs", StringComparison.Ordinal);

        if (name.EndsWith(".java"))
            return fileName.EndsWith("Test.java", StringComparison.Ordinal) ||
                   fileName.EndsWith("Tests.java", StringComparison.Ordinal) ||
                   fileName.EndsWith("Spec.java", StringComparison.Ordinal) ||
                   name == "test.java" || name == "tests.java";

        if (name.EndsWith(".kt") || name.EndsWith(".kts"))
            return fileName.EndsWith("Test.kt", StringComparison.Ordinal) ||
                   fileName.EndsWith("Tests.kt", StringComparison.Ordinal) ||
                   fileName.EndsWith("Spec.kt", StringComparison.Ordinal);

        if (name.EndsWith(".ts") || name.EndsWith(".tsx"))
            return name.EndsWith(".spec.ts") || name.EndsWith(".test.ts") ||
                   name.EndsWith(".spec.tsx") || name.EndsWith(".test.tsx");

        if (name.EndsWith(".js") || name.EndsWith(".jsx"))
            return name.EndsWith(".spec.js") || name.EndsWith(".test.js") ||
                   name.EndsWith(".spec.jsx") || name.EndsWith(".test.jsx");

        if (name.EndsWith(".go"))
            return name.EndsWith("_test.go");

        if (name.EndsWith(".py"))
            return name == "test.py" || name == "tests.py" ||
                   name.EndsWith("_test.py") ||
                   name.StartsWith("test_");

        if (name.EndsWith(".rb"))
            return name.EndsWith("_spec.rb") || name.EndsWith("_test.rb");

        return false;
    }
}
