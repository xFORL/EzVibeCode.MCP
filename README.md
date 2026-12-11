# EzVibeCode.MCP

MCP-сервер (stdio) для LLM, переделанный из CLI-агрегатора **EzVibeCode (EVC)**. Позволяет нейросетям самостоятельно изучать структуру репозитория, оценивать размер кодовой базы в токенах (`o200k_base`) и собирать нужный контекст с учётом `.gitignore` и профилей стека.

## Инструменты (MCP Tools)

| Инструмент | Описание |
|---|---|
| `evc_tree` | Дерево файлов и папок проекта с учётом `.gitignore` и профиля стека (поддерживает `maxDepth` и `noTests`). |
| `evc_stats` | Авто-детект профиля, количество файлов и точный подсчёт токенов (`o200k_base`) по расширениям. |
| `evc_collect` | Сборка контекста в формате `xml` / `markdown` / `classic` с минификацией, `grepPattern`, нарезкой по `splitLimit` и выбором `part`. |
| `evc_read_files` | Безопасное чтение указанных файлов по относительным путям с подсчётом токенов. |
| `evc_list_profiles` | Список доступных профилей фильтрации из `config.json`. |

## Сборка и публикация

### Windows / локальная сборка
```powershell
dotnet build EzVibeCode.MCP.slnx -c Release
```

### Публикация под Linux (x64, self-contained)
```powershell
dotnet publish src/EzVibeCode.MCP/EzVibeCode.MCP.csproj -c Release -r linux-x64 --self-contained true -p:PublishSingleFile=true -o publish/linux-x64
```

После переноса на Linux не забудь выдать права на запуск:
```bash
chmod +x ./EzVibeCode.MCP
```

Проверка зарегистрированных инструментов:

```powershell
dotnet run --project src/EzVibeCode.MCP/EzVibeCode.MCP.csproj -c Release -- --test-tools
```

## Подключение к MCP-клиенту

Windows:
```json
{
  "mcpServers": {
    "ezvibecode": {
      "command": "C:\\Users\\FORL\\source\\reposVS\\EzVibeCode.MCP\\src\\EzVibeCode.MCP\\bin\\Release\\net10.0\\EzVibeCode.MCP.exe"
    }
  }
}
```

Linux:
```json
{
  "mcpServers": {
    "ezvibecode": {
      "command": "/path/to/EzVibeCode.MCP"
    }
  }
}
```
