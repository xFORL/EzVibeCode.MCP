namespace EzVibeCode.MCP.Models;

/// <summary>
/// Форматы вывода агрегированного кода.
/// </summary>
public enum OutputFormat
{
    /// <summary>
    /// XML-теги &lt;file path="..."&gt;&lt;/file&gt;. Оптимально для LLM.
    /// </summary>
    Xml,

    /// <summary>
    /// Markdown блоки кода (### file и ```).
    /// </summary>
    Markdown,

    /// <summary>
    /// Классические ASCII-рамочки.
    /// </summary>
    Classic
}
