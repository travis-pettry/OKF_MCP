using Microsoft.Extensions.Options;
using ModelContextProtocol.AspNetCore;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using OkfMcp.Configuration;
using OkfMcp.Services;

var builder = WebApplication.CreateBuilder(args);
var port = ServerPortConfiguration.Resolve(builder.Configuration);
builder.WebHost.UseUrls($"http://localhost:{port}");

builder.Services
    .AddOptions<OkfOptions>()
    .Bind(builder.Configuration.GetSection(OkfOptions.SectionName))
    .ValidateOnStart();
builder.Services.AddSingleton<IValidateOptions<OkfOptions>, OkfOptionsValidator>();

builder.Services.AddSingleton<OkfBundleCatalog>();
builder.Services.AddSingleton<OkfBundleLoader>();
builder.Services.AddSingleton<DocumentationNavigationService>();
builder.Services.AddSingleton<DocumentationSearchService>();
builder.Services.AddSingleton<DocumentationRelationshipService>();
builder.Services.AddHostedService<OkfBundleInitializationService>();

builder.Services
    .AddMcpServer()
    .WithHttpTransport(options =>
    {
        options.SessionMode = HttpServerSessionMode.Stateless;
    })
    .WithToolsFromAssembly()
    .WithPromptsFromAssembly();
builder.Services
    .AddOptions<McpServerOptions>()
    .Configure<IOptions<OkfOptions>>((mcpOptions, okfOptions) =>
    {
        var configuredCorpus = okfOptions.Value;
        mcpOptions.ServerInfo = new Implementation
        {
            Name = configuredCorpus.Name,
            Title = configuredCorpus.Name,
            Description = configuredCorpus.Description,
            Version = typeof(Program).Assembly.GetName().Version?.ToString(3) ?? "1.0.0",
        };
    });

var app = builder.Build();

app.MapGet("/healthz", (OkfBundleCatalog catalog, IOptions<OkfOptions> options) =>
{
    if (!catalog.IsLoaded)
    {
        return Results.Json(
            new { status = "unhealthy", documentationLoaded = false },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    var bundle = catalog.Bundle;
    return Results.Json(new
    {
        status = "healthy",
        documentationLoaded = true,
        name = options.Value.Name,
        description = options.Value.Description,
        concepts = bundle.Concepts.Count,
        directories = bundle.Directories.Count,
    });
});

app.MapMcp("/mcp");

await app.RunAsync();

public partial class Program;
