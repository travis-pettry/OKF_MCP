using System.Text.RegularExpressions;
using OkfMcp.Models;

namespace OkfMcp.Services;

public sealed class DocumentationSearchService(OkfBundleCatalog catalog)
{
    public const int DefaultLimit = 10;
    public const int MaximumLimit = 50;

    public SearchResponse Search(
        string? query,
        string? path,
        string? type,
        IReadOnlyList<string>? tags,
        int limit,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(query))
        {
            throw new OkfInputException("Search query must not be empty.");
        }

        if (limit is < 1 or > MaximumLimit)
        {
            throw new OkfInputException($"Search limit must be between 1 and {MaximumLimit}.");
        }

        var normalizedQuery = CollapseWhitespace(query.Trim());
        var terms = normalizedQuery.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var bundle = catalog.Bundle;

        string? canonicalPath = null;
        if (path is not null)
        {
            canonicalPath = OkfPath.ValidateDirectoryPath(path);
            if (!bundle.Directories.ContainsKey(canonicalPath))
            {
                throw new OkfInputException($"Directory '{canonicalPath}' was not found.");
            }
        }

        if (type is not null && string.IsNullOrWhiteSpace(type))
        {
            throw new OkfInputException("Type filter must not be empty.");
        }

        if (tags is not null && tags.Any(string.IsNullOrWhiteSpace))
        {
            throw new OkfInputException("Tag filters must not contain empty values.");
        }

        var results = new List<SearchResult>();
        foreach (var concept in bundle.Concepts.Values)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (canonicalPath is not null && canonicalPath != "/" &&
                !concept.Id.StartsWith(canonicalPath + "/", StringComparison.Ordinal))
            {
                continue;
            }

            if (type is not null && !concept.Type.Equals(type, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (tags is not null && tags.Any(requiredTag =>
                    !concept.Tags.Contains(requiredTag, StringComparer.OrdinalIgnoreCase)))
            {
                continue;
            }

            var searchable = string.Join('\n',
                concept.Id,
                concept.RelativePath,
                concept.Title,
                concept.Description,
                concept.Type,
                string.Join(' ', concept.Tags),
                concept.Body,
                concept.FlattenedFrontmatter);

            if (terms.Any(term => !Contains(searchable, term)))
            {
                continue;
            }

            results.Add(new SearchResult(
                concept.Id,
                concept.Title,
                concept.Description,
                concept.Type,
                concept.Tags,
                CreateSnippet(concept, normalizedQuery, terms),
                CalculateScore(concept, normalizedQuery, terms)));
        }

        return new SearchResponse(results
            .OrderByDescending(result => result.Score)
            .ThenBy(result => result.Id, StringComparer.Ordinal)
            .Take(limit)
            .ToArray());
    }

    private static int CalculateScore(OkfConcept concept, string query, IReadOnlyList<string> terms)
    {
        var score = 0;
        if (concept.Title.Equals(query, StringComparison.OrdinalIgnoreCase))
        {
            score += 1000;
        }

        if (Contains(concept.Title, query))
        {
            score += 500;
        }

        if (Contains(concept.Id, query) || Contains(concept.RelativePath, query))
        {
            score += 250;
        }

        if (concept.Type.Equals(query, StringComparison.OrdinalIgnoreCase) ||
            concept.Tags.Contains(query, StringComparer.OrdinalIgnoreCase))
        {
            score += 200;
        }

        if (Contains(concept.Description, query))
        {
            score += 100;
        }

        if (Contains(concept.FlattenedFrontmatter, query))
        {
            score += 50;
        }

        if (Contains(concept.Body, query))
        {
            score += 25;
        }

        foreach (var term in terms)
        {
            if (Contains(concept.Title, term))
            {
                score += 40;
            }

            if (Contains(concept.Id, term) || Contains(concept.RelativePath, term))
            {
                score += 25;
            }

            if (Contains(concept.Type, term) || concept.Tags.Any(tag => Contains(tag, term)))
            {
                score += 20;
            }

            if (Contains(concept.Description, term))
            {
                score += 10;
            }

            if (Contains(concept.FlattenedFrontmatter, term))
            {
                score += 5;
            }

            if (Contains(concept.Body, term))
            {
                score += 1;
            }
        }

        return score;
    }

    private static string CreateSnippet(
        OkfConcept concept,
        string query,
        IReadOnlyList<string> terms)
    {
        var sources = new[]
        {
            concept.Description,
            concept.Body,
            concept.FlattenedFrontmatter,
        };

        foreach (var source in sources)
        {
            if (string.IsNullOrWhiteSpace(source))
            {
                continue;
            }

            var collapsed = CollapseWhitespace(source);
            var match = collapsed.IndexOf(query, StringComparison.OrdinalIgnoreCase);
            if (match < 0)
            {
                match = terms
                    .Select(term => collapsed.IndexOf(term, StringComparison.OrdinalIgnoreCase))
                    .Where(index => index >= 0)
                    .DefaultIfEmpty(-1)
                    .Min();
            }

            if (match >= 0)
            {
                return CreateExcerpt(collapsed, match);
            }
        }

        return concept.Description ?? concept.Title;
    }

    private static string CreateExcerpt(string source, int match)
    {
        const int maximumLength = 240;
        if (source.Length <= maximumLength)
        {
            return source;
        }

        var start = Math.Max(0, match - 80);
        var length = Math.Min(maximumLength, source.Length - start);
        var excerpt = source.Substring(start, length).Trim();
        return (start > 0 ? "…" : string.Empty) +
               excerpt +
               (start + length < source.Length ? "…" : string.Empty);
    }

    private static string CollapseWhitespace(string value) => Regex.Replace(value, @"\s+", " ");

    private static bool Contains(string? value, string query) =>
        value?.Contains(query, StringComparison.OrdinalIgnoreCase) is true;
}
