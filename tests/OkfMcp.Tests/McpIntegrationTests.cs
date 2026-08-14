using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using ModelContextProtocol.Client;
using System.Net.Http.Json;
using System.Text.Json;

namespace OkfMcp.Tests;

public sealed class McpIntegrationTests
{
    [Fact]
    public async Task ApplicationStartsAndExposesExactlyFiveToolsOverStreamableHttp()
    {
        await using var factory = CreateFactory();
        using var httpClient = factory.CreateClient();

        var health = await httpClient.GetAsync("/healthz");
        health.EnsureSuccessStatusCode();
        var healthBody = await health.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Example SDK", healthBody.GetProperty("name").GetString());
        Assert.Equal(
            "Authoritative documentation for the Example SDK",
            healthBody.GetProperty("description").GetString());

        await using var transport = new HttpClientTransport(
            new HttpClientTransportOptions
            {
                Endpoint = new Uri(httpClient.BaseAddress!, "mcp"),
                Name = "OKF MCP integration test",
                TransportMode = HttpTransportMode.StreamableHttp,
                EnableStandaloneGetStream = false,
            },
            httpClient);
        await using var client = await McpClient.CreateAsync(transport);

        Assert.Equal("Example SDK", client.ServerInfo?.Name);
        Assert.Equal("Example SDK", client.ServerInfo?.Title);
        Assert.Equal(
            "Authoritative documentation for the Example SDK",
            client.ServerInfo?.Description);

        var tools = await client.ListToolsAsync();

        Assert.Equal(
            [
                "browse_documentation",
                "describe_documentation",
                "get_document",
                "get_related_documentation",
                "search_documentation",
            ],
            tools.Select(tool => tool.Name).Order(StringComparer.Ordinal));
        Assert.All(tools, tool => Assert.NotNull(tool.ProtocolTool.OutputSchema));

        var result = await client.CallToolAsync(
            "describe_documentation",
            new Dictionary<string, object?>());
        Assert.NotEqual(true, result.IsError);
        Assert.NotNull(result.StructuredContent);
        Assert.Equal("Example SDK", result.StructuredContent!.Value.GetProperty("name").GetString());
    }

    private static WebApplicationFactory<Program> CreateFactory() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, configuration) =>
            {
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Okf:Root"] = TestBundle.Root,
                    ["Okf:Name"] = "Example SDK",
                    ["Okf:Description"] = "Authoritative documentation for the Example SDK",
                    ["Okf:Version"] = "2.x",
                    ["Okf:SourceUrl"] = "https://example.test/docs",
                });
            });
        });
}
