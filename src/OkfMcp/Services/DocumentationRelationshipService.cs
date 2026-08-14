using OkfMcp.Models;

namespace OkfMcp.Services;

public sealed class DocumentationRelationshipService(
    OkfBundleCatalog catalog,
    DocumentationNavigationService navigationService)
{
    public RelatedResponse GetRelated(
        string? id,
        string? direction,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var concept = navigationService.GetConcept(id);
        direction = string.IsNullOrWhiteSpace(direction) ? "both" : direction.ToLowerInvariant();
        if (direction is not ("outgoing" or "incoming" or "both"))
        {
            throw new OkfInputException("Direction must be 'outgoing', 'incoming', or 'both'.");
        }

        var bundle = catalog.Bundle;
        var relations = new List<RelatedConcept>();
        if (direction is "outgoing" or "both")
        {
            relations.AddRange(concept.Links.Select(target => ToRelated(bundle.Concepts[target], "references")));
        }

        if (direction is "incoming" or "both")
        {
            relations.AddRange(bundle.IncomingLinks[concept.Id]
                .Select(source => ToRelated(bundle.Concepts[source], "referenced_by")));
        }

        return new RelatedResponse(relations
            .OrderBy(relation => relation.Id, StringComparer.Ordinal)
            .ThenBy(relation => relation.Relationship, StringComparer.Ordinal)
            .ToArray());
    }

    private static RelatedConcept ToRelated(OkfConcept concept, string relationship) => new(
        concept.Id,
        concept.Title,
        concept.Description,
        concept.Type,
        concept.Tags,
        relationship);
}
