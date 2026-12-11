# EzVibeCode.MCP

## Назначение
MCP-сервер (Model Context Protocol, stdio transport) на базе логики **EzVibeCode (EVC)**, позволяющий LLM-клиентам (Claude Desktop, Cursor, Antigravity, Codex и др.) анализировать структуру проектов, считать токены (GPT-4o `o200k_base`) и собирать отфильтрованный контекст исходного кода без ручного копирования.

## Стек
- **.NET 10** (`net10.0`, C# 14)
- **ModelContextProtocol** `2.2.0` (официальный C# MCP SDK)
- **Microsoft.Extensions.Hosting** `10.0.13`
- **Microsoft.ML.Tokenizers** + **Microsoft.ML.Tokenizers.Data.O200kBase** `2.0.0`

## Архитектура
- `src/EzVibeCode.MCP/Program.cs` — точка входа, DI-контейнер, логирование в `stderr`, stdio-транспорт MCP, флаг `--test-tools`.
- `src/EzVibeCode.MCP/config.json` — правила фильтрации по умолчанию и профили (`dotnet`, `razor`, `node`, `python`, `java`, `go`, `rust`).
- `src/EzVibeCode.MCP/Models/` — `AppConfig` (с `Clone()` для потокобезопасной изоляции запросов), `OutputFormat` (`Xml`, `Markdown`, `Classic`).
- `src/EzVibeCode.MCP/Services/`:
  - `ConfigService` — загрузка `config.json` и сборка изолированной конфигурации под конкретный проект/профиль.
  - `ProjectAnalyzerService` — авто-детект профиля и парсинг `.gitignore`.
  - `FileFilterService` — фильтрация директорий, файлов, составных расширений и тестовых файлов.
  - `TreeGeneratorService` — генерация текстового дерева структуры проекта (с поддержкой `maxDepth`).
  - `ContextAggregatorService` — подсчёт статистики, сборка контекста (с нарезкой по токенам и опциональным сохранением в `.evc/`), безопасное чтение выбранных файлов.
- `src/EzVibeCode.MCP/Tools/EvcTools.cs` — MCP-инструменты:
  - `evc_tree`
  - `evc_stats`
  - `evc_collect`
  - `evc_read_files`
  - `evc_list_profiles`
