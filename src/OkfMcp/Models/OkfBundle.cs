using System.Collections.Frozen;
using System.Text.Json;

namespace OkfMcp.Models;

public sealed record OkfConcept(
    string Id,
    string RelativePath,
    string Type,
    string Title,
    string? Description,
    string? Resource,
    IReadOnlyList<string> Tags,
    JsonElement Frontmatter,
    string Markdown,
    string Body,
    string FlattenedFrontmatter,
    IReadOnlyList<string> Links);

public sealed record DocumentationDirectory(
    string Path,
    IReadOnlyList<ConceptSummary> Entries);

public sealed class OkfBundle(
    FrozenDictionary<string, OkfConcept> concepts,
    FrozenDictionary<string, DocumentationDirectory> directories,
    FrozenDictionary<string, IReadOnlyList<string>> incomingLinks,
    string? okfVersion)
{
    public FrozenDictionary<string, OkfConcept> Concepts { get; } = concepts;

    public FrozenDictionary<string, DocumentationDirectory> Directories { get; } = directories;

    public FrozenDictionary<string, IReadOnlyList<string>> IncomingLinks { get; } = incomingLinks;

    public string? OkfVersion { get; } = okfVersion;
}
