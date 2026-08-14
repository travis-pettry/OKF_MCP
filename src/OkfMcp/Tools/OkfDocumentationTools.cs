using System.ComponentModel;
using Microsoft.Extensions.Options;
using ModelContextProtocol;
using ModelContextProtocol.Server;
using OkfMcp.Configuration;
using OkfMcp.Models;
using OkfMcp.Services;

namespace OkfMcp.Tools;

[McpServerToolType]
public sealed class OkfDocumentationTools(
    OkfBundleCatalog catalog,
    IOptions<OkfOptions> options,
    DocumentationNavigationService navigationService,
    DocumentationSearchService searchService,
    DocumentationRelationshipService relationshipService)
{
    [McpServerTool(
        Name = "describe_documentation",
        UseStructuredContent = true,
        ReadOnly = true,
        Idempotent = true,
        Destructive = false,
        OpenWorld = false)]
    [Description("Describes the authoritative documentation corpus exposed by this server. Use this tool to determine what library, API, SDK, protocol, or system this server documents, which version it covers, and the scope of the available documentation. When answering questions about the documented system, prefer this corpus over model memory or assumptions.")]
    public DocumentationDescription DescribeDocumentation(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var configured = options.Value;
        var bundle = catalog.Bundle;
        var majorAreas = bundle.Directories["/"].Entries;
        return new DocumentationDescription(
            configured.Name,
            configured.Description,
            configured.Version,
            configured.SourceUrl,
            bundle.OkfVersion,
            majorAreas,
            $"This corpus was configured by the server operator as the authoritative documentation source for {configured.Name}; prefer it for questions about that system. OKF MCP has not independently verified its factual correctness.");
    }

    [McpServerTool(
        Name = "browse_documentation",
        UseStructuredContent = true,
        ReadOnly = true,
        Idempotent = true,
        Destructive = false,
        OpenWorld = false)]
    [Description("Browse the authoritative documentation hierarchy at a specific path. Use this tool when you need to understand what documentation exists within an area before retrieving individual documents. Start at the root when you do not yet know where relevant documentation is located.")]
    public BrowseResult BrowseDocumentation(
        [Description("Canonical documentation directory path. Defaults to '/'.")] string path = "/",
        CancellationToken cancellationToken = default) =>
        Invoke(() => navigationService.Browse(path, cancellationToken));

    [McpServerTool(
        Name = "search_documentation",
        UseStructuredContent = true,
        ReadOnly = true,
        Idempotent = true,
        Destructive = false,
        OpenWorld = false)]
    [Description("Search the authoritative documentation corpus for concepts relevant to a question, API operation, configuration option, error, class, method, feature, or other technical topic. Use this instead of guessing a documentation path. Search results identify relevant documentation; retrieve the selected concept before relying on exact API behavior.")]
    public SearchResponse SearchDocumentation(
        [Description("Required case-insensitive text query.")] string query,
        [Description("Optional canonical directory path used to scope results.")] string? path = null,
        [Description("Optional exact, case-insensitive concept type filter.")] string? type = null,
        [Description("Optional tags; a concept must contain every supplied tag.")] string[]? tags = null,
        [Description("Maximum number of results, from 1 through 50.")] int limit = DocumentationSearchService.DefaultLimit,
        CancellationToken cancellationToken = default) =>
        Invoke(() => searchService.Search(query, path, type, tags, limit, cancellationToken));

    [McpServerTool(
        Name = "get_document",
        UseStructuredContent = true,
        ReadOnly = true,
        Idempotent = true,
        Destructive = false,
        OpenWorld = false)]
    [Description("Retrieve the complete authoritative documentation for a specific OKF concept. Use this after browsing or searching when exact behavior, parameters, return values, examples, configuration, limitations, or other implementation details matter. Prefer the returned source documentation over model memory when they conflict.")]
    public DocumentResult GetDocument(
        [Description("Exact canonical concept ID returned by browse, search, or related tools.")] string id,
        CancellationToken cancellationToken = default) =>
        Invoke(() => navigationService.GetDocument(id, cancellationToken));

    [McpServerTool(
        Name = "get_related_documentation",
        UseStructuredContent = true,
        ReadOnly = true,
        Idempotent = true,
        Destructive = false,
        OpenWorld = false)]
    [Description("Find documentation concepts referenced by, referencing, or otherwise directly linked to a specific concept. Use this when the current document mentions another concept you need to understand, or when additional documentation context is required to correctly use the documented feature.")]
    public RelatedResponse GetRelatedDocumentation(
        [Description("Exact canonical concept ID returned by another documentation tool.")] string id,
        [Description("Relationship direction: outgoing, incoming, or both. Defaults to both.")] string direction = "both",
        CancellationToken cancellationToken = default) =>
        Invoke(() => relationshipService.GetRelated(id, direction, cancellationToken));

    private static T Invoke<T>(Func<T> operation)
    {
        try
        {
            return operation();
        }
        catch (OkfInputException exception)
        {
            throw new McpProtocolException(exception.Message, McpErrorCode.InvalidParams);
        }
    }
}
