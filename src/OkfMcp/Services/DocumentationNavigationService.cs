using OkfMcp.Models;

namespace OkfMcp.Services;

public sealed class DocumentationNavigationService(OkfBundleCatalog catalog)
{
    public BrowseResult Browse(string? path, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var canonicalPath = OkfPath.ValidateDirectoryPath(path);
        if (!catalog.Bundle.Directories.TryGetValue(canonicalPath, out var directory))
        {
            throw new OkfInputException($"Directory '{canonicalPath}' was not found.");
        }

        return new BrowseResult(directory.Path, directory.Entries);
    }

    public DocumentResult GetDocument(string? id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var concept = GetConcept(id);
        return new DocumentResult(
            concept.Id,
            concept.Type,
            concept.Title,
            concept.Description,
            concept.Resource,
            concept.Tags,
            concept.Frontmatter,
            concept.Markdown,
            concept.Links);
    }

    public OkfConcept GetConcept(string? id)
    {
        var canonicalId = OkfPath.ValidateConceptId(id);
        if (!catalog.Bundle.Concepts.TryGetValue(canonicalId, out var concept))
        {
            throw new OkfInputException($"Concept '{canonicalId}' was not found.");
        }

        return concept;
    }
}
