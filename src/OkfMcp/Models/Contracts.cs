using System.Text.Json;
using System.Text.Json.Serialization;

namespace OkfMcp.Models;

public sealed record ConceptSummary(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("description")] string? Description,
    [property: JsonPropertyName("type")] string? Type,
    [property: JsonPropertyName("tags")] IReadOnlyList<string> Tags,
    [property: JsonPropertyName("kind")] string Kind);

public sealed record DocumentationDescription(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("description")] string Description,
    [property: JsonPropertyName("version")] string? Version,
    [property: JsonPropertyName("sourceUrl")] string? SourceUrl,
    [property: JsonPropertyName("okfVersion")] string? OkfVersion,
    [property: JsonPropertyName("majorAreas")] IReadOnlyList<ConceptSummary> MajorAreas,
    [property: JsonPropertyName("authority")] string Authority);

public sealed record BrowseResult(
    [property: JsonPropertyName("path")] string Path,
    [property: JsonPropertyName("entries")] IReadOnlyList<ConceptSummary> Entries);

public sealed record SearchResult(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("description")] string? Description,
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("tags")] IReadOnlyList<string> Tags,
    [property: JsonPropertyName("snippet")] string Snippet,
    [property: JsonPropertyName("score")] int Score);

public sealed record SearchResponse(
    [property: JsonPropertyName("results")] IReadOnlyList<SearchResult> Results);

public sealed record DocumentResult(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("description")] string? Description,
    [property: JsonPropertyName("resource")] string? Resource,
    [property: JsonPropertyName("tags")] IReadOnlyList<string> Tags,
    [property: JsonPropertyName("frontmatter")] JsonElement Frontmatter,
    [property: JsonPropertyName("markdown")] string Markdown,
    [property: JsonPropertyName("links")] IReadOnlyList<string> Links);

public sealed record RelatedConcept(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("description")] string? Description,
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("tags")] IReadOnlyList<string> Tags,
    [property: JsonPropertyName("relationship")] string Relationship);

public sealed record RelatedResponse(
    [property: JsonPropertyName("relations")] IReadOnlyList<RelatedConcept> Relations);
