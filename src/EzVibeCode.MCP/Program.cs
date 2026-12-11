using EzVibeCode.MCP.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Server;

var builder = Host.CreateApplicationBuilder(args);

// ВАЖНО: все логи отправляются в stderr, чтобы не засорять JSON-RPC поток в stdout.
builder.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);

builder.Services.AddSingleton<ConfigService>();
builder.Services.AddSingleton<ProjectAnalyzerService>();
builder.Services.AddSingleton<ContextAggregatorService>();

builder.Services.AddMcpServer()
    .WithStdioServerTransport()
    .WithToolsFromAssembly();

var host = builder.Build();

if (args.Contains("--test-tools", StringComparer.OrdinalIgnoreCase))
{
    var options = host.Services.GetService<IOptions<McpServerOptions>>()?.Value;
    if (options?.ToolCollection != null)
    {
        Console.WriteLine($"Registered MCP tools ({options.ToolCollection.Count}):");
        foreach (var tool in options.ToolCollection)
        {
            Console.WriteLine($" - {tool.ProtocolTool.Name}: {tool.ProtocolTool.Description}");
        }
    }
    return;
}

await host.RunAsync();
