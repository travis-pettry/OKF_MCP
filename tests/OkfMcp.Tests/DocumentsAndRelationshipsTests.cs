using OkfMcp.Services;

namespace OkfMcp.Tests;

public sealed class DocumentsAndRelationshipsTests
{
    [Fact]
    public async Task GetDocumentReturnsCompleteOriginalMarkdownAndParsedFrontmatter()
    {
        var services = await TestBundle.CreateServicesAsync();
        var expected = await File.ReadAllTextAsync(Path.Combine(TestBundle.Root, "configuration.md"));

        var result = services.Navigation.GetDocument("/configuration");

        Assert.Equal(expected, result.Markdown);
        Assert.StartsWith("---", result.Markdown, StringComparison.Ordinal);
        Assert.Equal("Configuration", result.Frontmatter.GetProperty("type").GetString());
        Assert.Equal("forty-two", result.Frontmatter.GetProperty("x-extra").GetProperty("answer").GetString());
    }

    [Fact]
    public async Task GetDocumentReturnsOnlyResolvableInternalLinks()
    {
        var services = await TestBundle.CreateServicesAsync();

        var result = services.Navigation.GetDocument("/authentication");

        Assert.Equal(["/api/payments/create", "/configuration"], result.Links);
    }

    [Fact]
    public async Task GetDocumentReportsNotFoundUsingCanonicalId()
    {
        var services = await TestBundle.CreateServicesAsync();

        var exception = Assert.Throws<OkfInputException>(() => services.Navigation.GetDocument("/api/missing"));

        Assert.Equal("Concept '/api/missing' was not found.", exception.Message);
    }

    [Fact]
    public async Task TraversesOutgoingIncomingAndBothDirections()
    {
        var services = await TestBundle.CreateServicesAsync();

        var outgoing = services.Relationships.GetRelated("/api/payments/create", "outgoing");
        var incoming = services.Relationships.GetRelated("/api/payments/create", "incoming");
        var both = services.Relationships.GetRelated("/api/payments/create", "both");

        Assert.Equal(
            ["/api/payments/get", "/authentication"],
            outgoing.Relations.Select(relation => relation.Id));
        Assert.All(outgoing.Relations, relation => Assert.Equal("references", relation.Relationship));

        Assert.Equal(
            ["/api/payments/get", "/authentication", "/examples/quickstart"],
            incoming.Relations.Select(relation => relation.Id));
        Assert.All(incoming.Relations, relation => Assert.Equal("referenced_by", relation.Relationship));
        Assert.Equal(outgoing.Relations.Count + incoming.Relations.Count, both.Relations.Count);
    }

    [Fact]
    public async Task RejectsInvalidRelationshipDirection()
    {
        var services = await TestBundle.CreateServicesAsync();

        Assert.Throws<OkfInputException>(
            () => services.Relationships.GetRelated("/authentication", "depends_on"));
    }
}
