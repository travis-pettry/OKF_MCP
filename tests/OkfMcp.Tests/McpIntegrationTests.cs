using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using System.Net.Http.Json;
using System.Text.Json;

namespace OkfMcp.Tests;

public sealed class McpIntegrationTests
{
    [Fact]
    public async Task ApplicationStartsAndExposesToolsAndPromptsOverStreamableHttp()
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

        var prompts = await client.ListPromptsAsync();

        Assert.Equal(
            [
                "answer_with_documentation",
                "build_from_documentation",
                "review_against_documentation",
                "troubleshoot_with_documentation",
            ],
            prompts.Select(prompt => prompt.Name).Order(StringComparer.Ordinal));

        var answerPrompt = Assert.Single(
            prompts,
            prompt => prompt.Name == "answer_with_documentation");
        Assert.Equal("Answer with Documentation", answerPrompt.Title);
        Assert.Equal(
            [("question", true), ("audience", false)],
            answerPrompt.ProtocolPrompt.Arguments!
                .Select(argument => (argument.Name, argument.Required))
                .ToArray());

        AssertPromptArguments(
            prompts,
            "build_from_documentation",
            ("task", true),
            ("environment", false),
            ("constraints", false));
        AssertPromptArguments(
            prompts,
            "troubleshoot_with_documentation",
            ("problem", true),
            ("context", false));
        AssertPromptArguments(
            prompts,
            "review_against_documentation",
            ("artifact", true),
            ("intent", false));

        var promptResult = await answerPrompt.GetAsync(
            new Dictionary<string, object?>
            {
                ["question"] = "How do I authenticate?",
                ["audience"] = "A new SDK user",
            });

        var message = Assert.Single(promptResult.Messages);
        var content = Assert.IsType<TextContentBlock>(message.Content);
        Assert.Contains("Example SDK", content.Text, StringComparison.Ordinal);
        Assert.Contains("How do I authenticate?", content.Text, StringComparison.Ordinal);
        Assert.Contains("A new SDK user", content.Text, StringComparison.Ordinal);
        Assert.Contains("describe_documentation", content.Text, StringComparison.Ordinal);
        Assert.Contains("canonical concept ID", content.Text, StringComparison.Ordinal);

        await AssertPromptRendersAsync(
            prompts,
            "build_from_documentation",
            "task",
            "Add payment creation",
            "ordered implementation steps");
        await AssertPromptRendersAsync(
            prompts,
            "troubleshoot_with_documentation",
            "problem",
            "Authentication returns 401",
            "likely documented causes");
        await AssertPromptRendersAsync(
            prompts,
            "review_against_documentation",
            "artifact",
            "client.CreatePayment()",
            "confirmed usages");
    }

    private static void AssertPromptArguments(
        IEnumerable<McpClientPrompt> prompts,
        string promptName,
        params (string Name, bool? Required)[] expected)
    {
        var prompt = Assert.Single(prompts, prompt => prompt.Name == promptName);
        Assert.Equal(
            expected,
            prompt.ProtocolPrompt.Arguments!
                .Select(argument => (argument.Name, argument.Required))
                .ToArray());
    }

    private static async Task AssertPromptRendersAsync(
        IEnumerable<McpClientPrompt> prompts,
        string promptName,
        string argumentName,
        string argumentValue,
        string expectedWorkflowText)
    {
        var prompt = Assert.Single(prompts, prompt => prompt.Name == promptName);
        var result = await prompt.GetAsync(
            new Dictionary<string, object?> { [argumentName] = argumentValue });
        var message = Assert.Single(result.Messages);
        var content = Assert.IsType<TextContentBlock>(message.Content);

        Assert.Contains("Example SDK", content.Text, StringComparison.Ordinal);
        Assert.Contains("Version scope: 2.x", content.Text, StringComparison.Ordinal);
        Assert.Contains(argumentValue, content.Text, StringComparison.Ordinal);
        Assert.Contains(expectedWorkflowText, content.Text, StringComparison.Ordinal);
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
