using System.Collections;
using System.Collections.Frozen;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using Microsoft.Extensions.FileSystemGlobbing;
using OkfMcp.Configuration;
using OkfMcp.Models;
using YamlDotNet.Serialization;

namespace OkfMcp.Services;

public sealed class OkfBundleLoader(ILogger<OkfBundleLoader> logger)
{
    private readonly MarkdownPipeline _markdownPipeline = new MarkdownPipelineBuilder()
        .UsePreciseSourceLocation()
        .Build();
    private readonly IDeserializer _yamlDeserializer = new DeserializerBuilder().Build();

    public async Task<OkfBundle> LoadAsync(
        OkfOptions options,
        string contentRootPath,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);

        string root;
        try
        {
            root = OkfRootResolver.Resolve(options.Root, contentRootPath);
        }
        catch (Exception exception) when (exception is ArgumentException or IOException or NotSupportedException)
        {
            throw new OkfBundleLoadException([$"The configured root is invalid: {exception.Message}"]);
        }

        if (!Directory.Exists(root))
        {
            throw new OkfBundleLoadException(["The configured root does not exist or is not a directory."]);
        }

        Matcher matcher;
        try
        {
            matcher = CreateMatcher(options);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            throw new OkfBundleLoadException([$"The include/exclude configuration is invalid: {exception.Message}"]);
        }

        var diagnostics = new List<string>();
        var loadedConcepts = new Dictionary<string, LoadedConcept>(StringComparer.Ordinal);
        var indexDocuments = new Dictionary<string, IndexDocument>(StringComparer.Ordinal);
        string? okfVersion = null;

        var enumerationOptions = new EnumerationOptions
        {
            AttributesToSkip = FileAttributes.ReparsePoint,
            IgnoreInaccessible = false,
            RecurseSubdirectories = true,
            ReturnSpecialDirectories = false,
        };

        string[] files;
        try
        {
            files = Directory
                .EnumerateFiles(root, "*", enumerationOptions)
                .Where(path => Path.GetExtension(path).Equals(".md", StringComparison.OrdinalIgnoreCase))
                .Select(Path.GetFullPath)
                .Order(StringComparer.Ordinal)
                .ToArray();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new OkfBundleLoadException([$"The documentation tree could not be enumerated: {exception.Message}"]);
        }

        foreach (var file in files)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!OkfPath.IsWithinRoot(root, file, out var relativePath))
            {
                diagnostics.Add("A documentation file resolved outside the configured root.");
                continue;
            }

            relativePath = relativePath.Replace('\\', '/');
            if (!matcher.Match(relativePath).HasMatches)
            {
                continue;
            }

            var fileName = Path.GetFileName(relativePath);
            var isIndex = fileName.Equals("index.md", StringComparison.OrdinalIgnoreCase);
            var isLog = fileName.Equals("log.md", StringComparison.OrdinalIgnoreCase);
            if (isLog)
            {
                continue;
            }

            string source;
            try
            {
                source = await ReadUtf8Async(file, cancellationToken);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or DecoderFallbackException)
            {
                LogParsingError(relativePath, exception.Message);
                diagnostics.Add($"{relativePath}: could not be read as UTF-8 Markdown.");
                continue;
            }

            if (isIndex)
            {
                var directoryPath = GetDirectoryPath(relativePath);
                var indexBody = source;
                if (StartsWithFrontmatter(source))
                {
                    try
                    {
                        var frontmatterParts = ExtractFrontmatter(source);
                        indexBody = frontmatterParts.Body;
                        if (directoryPath == "/")
                        {
                            var frontmatter = ParseYaml(frontmatterParts.Yaml);
                            okfVersion = GetOptionalString(frontmatter, "okf_version");
                        }
                    }
                    catch (Exception exception) when (exception is FormatException or YamlDotNet.Core.YamlException)
                    {
                        logger.LogWarning(
                            "Could not parse optional frontmatter in index document {RelativePath}: {Message}",
                            relativePath,
                            exception.Message);
                    }
                }

                indexDocuments[directoryPath] = new IndexDocument(
                    directoryPath,
                    ParseIndexLinks(indexBody, directoryPath));
                continue;
            }

            try
            {
                var id = OkfPath.ToConceptId(relativePath);
                if (loadedConcepts.ContainsKey(id))
                {
                    throw new FormatException($"Duplicate canonical concept ID '{id}'.");
                }

                var frontmatterParts = ExtractFrontmatter(source);
                var frontmatter = ParseYaml(frontmatterParts.Yaml);
                var type = GetRequiredType(frontmatter);
                var fallbackTitle = Path.GetFileNameWithoutExtension(relativePath);
                var title = GetOptionalString(frontmatter, "title") ?? fallbackTitle;
                var description = GetOptionalString(frontmatter, "description");
                var resource = GetOptionalString(frontmatter, "resource");
                var tags = GetTags(frontmatter);
                var baseDirectory = OkfPath.GetParent(id);
                var linkCandidates = ParseLinks(frontmatterParts.Body, baseDirectory);

                loadedConcepts.Add(id, new LoadedConcept(
                    id,
                    relativePath,
                    type,
                    title,
                    description,
                    resource,
                    tags,
                    frontmatter,
                    source,
                    frontmatterParts.Body,
                    FlattenFrontmatter(frontmatter),
                    linkCandidates));
            }
            catch (Exception exception) when (
                exception is FormatException or ArgumentException or YamlDotNet.Core.YamlException)
            {
                LogParsingError(relativePath, exception.Message);
                diagnostics.Add($"{relativePath}: {exception.Message}");
            }
        }

        if (diagnostics.Count > 0)
        {
            throw new OkfBundleLoadException(diagnostics);
        }

        var knownIds = loadedConcepts.Keys.ToFrozenSet(StringComparer.Ordinal);
        var concepts = loadedConcepts.Values
            .Select(concept => concept.ToConcept(knownIds))
            .ToFrozenDictionary(concept => concept.Id, StringComparer.Ordinal);

        var directories = BuildDirectories(concepts, indexDocuments);
        var incomingLinks = BuildIncomingLinks(concepts);

        return new OkfBundle(concepts, directories, incomingLinks, okfVersion);
    }

    private static Matcher CreateMatcher(OkfOptions options)
    {
        var matcher = new Matcher(StringComparison.OrdinalIgnoreCase);
        var include = options.Include is { Length: > 0 } ? options.Include : ["**/*.md"];
        matcher.AddIncludePatterns(include.Where(pattern => !string.IsNullOrWhiteSpace(pattern)));
        matcher.AddExcludePatterns(options.Exclude.Where(pattern => !string.IsNullOrWhiteSpace(pattern)));
        return matcher;
    }

    private static async Task<string> ReadUtf8Async(string path, CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 4096,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        using var reader = new StreamReader(
            stream,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true),
            detectEncodingFromByteOrderMarks: true);
        return await reader.ReadToEndAsync(cancellationToken);
    }

    private JsonElement ParseYaml(string yaml)
    {
        var deserialized = _yamlDeserializer.Deserialize<object?>(yaml);
        var normalized = NormalizeYamlValue(deserialized);
        var element = JsonSerializer.SerializeToElement(normalized);
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw new FormatException("YAML frontmatter must be a mapping.");
        }

        return element;
    }

    private static object? NormalizeYamlValue(object? value)
    {
        if (value is null || value is string || value.GetType().IsPrimitive || value is decimal)
        {
            return value;
        }

        if (value is DateTime dateTime)
        {
            return dateTime.ToString("O", CultureInfo.InvariantCulture);
        }

        if (value is DateTimeOffset dateTimeOffset)
        {
            return dateTimeOffset.ToString("O", CultureInfo.InvariantCulture);
        }

        if (value is IDictionary dictionary)
        {
            var normalized = new Dictionary<string, object?>(StringComparer.Ordinal);
            foreach (DictionaryEntry item in dictionary)
            {
                if (item.Key is not string key || string.IsNullOrEmpty(key))
                {
                    throw new FormatException("YAML frontmatter keys must be non-empty strings.");
                }

                if (!normalized.TryAdd(key, NormalizeYamlValue(item.Value)))
                {
                    throw new FormatException($"YAML frontmatter contains duplicate key '{key}'.");
                }
            }

            return normalized;
        }

        if (value is IEnumerable enumerable)
        {
            return enumerable.Cast<object?>().Select(NormalizeYamlValue).ToArray();
        }

        return Convert.ToString(value, CultureInfo.InvariantCulture);
    }

    private static FrontmatterParts ExtractFrontmatter(string source)
    {
        var start = source.Length > 0 && source[0] == '\uFEFF' ? 1 : 0;
        var firstLine = ReadLine(source, start, out var nextLine);
        if (!firstLine.SequenceEqual("---"))
        {
            throw new FormatException("Concept document is missing YAML frontmatter.");
        }

        var yamlStart = nextLine;
        var cursor = nextLine;
        while (cursor <= source.Length)
        {
            var lineStart = cursor;
            var line = ReadLine(source, cursor, out nextLine);
            if (line.SequenceEqual("---"))
            {
                var yamlEnd = lineStart;
                if (yamlEnd > yamlStart && source[yamlEnd - 1] == '\n')
                {
                    yamlEnd--;
                    if (yamlEnd > yamlStart && source[yamlEnd - 1] == '\r')
                    {
                        yamlEnd--;
                    }
                }

                return new FrontmatterParts(
                    source[yamlStart..yamlEnd],
                    nextLine <= source.Length ? source[nextLine..] : string.Empty);
            }

            if (nextLine <= cursor || nextLine >= source.Length)
            {
                break;
            }

            cursor = nextLine;
        }

        throw new FormatException("YAML frontmatter is missing its closing delimiter.");
    }

    private static ReadOnlySpan<char> ReadLine(string source, int start, out int nextLine)
    {
        if (start >= source.Length)
        {
            nextLine = source.Length;
            return [];
        }

        var lineFeed = source.IndexOf('\n', start);
        var end = lineFeed < 0 ? source.Length : lineFeed;
        if (end > start && source[end - 1] == '\r')
        {
            end--;
        }

        nextLine = lineFeed < 0 ? source.Length : lineFeed + 1;
        return source.AsSpan(start, end - start);
    }

    private static bool StartsWithFrontmatter(string source)
    {
        var start = source.Length > 0 && source[0] == '\uFEFF' ? 1 : 0;
        return ReadLine(source, start, out _).SequenceEqual("---");
    }

    private List<string> ParseLinks(string markdown, string baseDirectory)
    {
        var document = Markdown.Parse(markdown, _markdownPipeline);
        var links = new List<string>();

        foreach (var link in document.Descendants<LinkInline>())
        {
            if (link.IsImage ||
                !OkfPath.TryResolveLink(link.Url, baseDirectory, out var resolved, out var directoryHint) ||
                directoryHint ||
                resolved == "/")
            {
                continue;
            }

            links.Add(resolved);
        }

        return links;
    }

    private IReadOnlyList<IndexLink> ParseIndexLinks(string markdown, string baseDirectory)
    {
        var document = Markdown.Parse(markdown, _markdownPipeline);
        var links = new List<IndexLink>();

        foreach (var link in document.Descendants<LinkInline>())
        {
            if (link.IsImage ||
                !OkfPath.TryResolveLink(link.Url, baseDirectory, out var resolved, out _))
            {
                continue;
            }

            links.Add(new IndexLink(
                resolved,
                ExtractInlineText(link),
                ExtractIndexDescription(markdown, link.Span.End + 1)));
        }

        return links;
    }

    private static string ExtractInlineText(LinkInline link)
    {
        var builder = new StringBuilder();
        AppendInlineText(link, builder);
        return builder.ToString().Trim();
    }

    private static void AppendInlineText(ContainerInline container, StringBuilder builder)
    {
        foreach (var inline in container)
        {
            switch (inline)
            {
                case LiteralInline literal:
                    builder.Append(literal.Content);
                    break;
                case CodeInline code:
                    builder.Append(code.Content);
                    break;
                case LineBreakInline:
                    builder.Append(' ');
                    break;
                case ContainerInline nested:
                    AppendInlineText(nested, builder);
                    break;
            }
        }
    }

    private static string? ExtractIndexDescription(string markdown, int start)
    {
        if (start >= markdown.Length)
        {
            return null;
        }

        var end = markdown.IndexOf('\n', start);
        if (end < 0)
        {
            end = markdown.Length;
        }

        var description = markdown[start..end].Trim();
        description = description.TrimStart('-', '–', '—', ':').Trim();
        return description.Length == 0 ? null : description;
    }

    private static string GetRequiredType(JsonElement frontmatter)
    {
        var type = GetOptionalString(frontmatter, "type");
        if (string.IsNullOrWhiteSpace(type))
        {
            throw new FormatException("Concept frontmatter requires a non-empty string 'type' field.");
        }

        return type;
    }

    private static string? GetOptionalString(JsonElement frontmatter, string propertyName)
    {
        return frontmatter.TryGetProperty(propertyName, out var value) &&
               value.ValueKind == JsonValueKind.String &&
               !string.IsNullOrWhiteSpace(value.GetString())
            ? value.GetString()
            : null;
    }

    private static IReadOnlyList<string> GetTags(JsonElement frontmatter)
    {
        if (!frontmatter.TryGetProperty("tags", out var value) || value.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return value.EnumerateArray()
            .Where(item => item.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(item.GetString()))
            .Select(item => item.GetString()!)
            .ToArray();
    }

    private static string FlattenFrontmatter(JsonElement frontmatter)
    {
        var values = new List<string>();
        AddJsonValues(frontmatter, values);
        return string.Join('\n', values);
    }

    private static void AddJsonValues(JsonElement element, List<string> values)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    AddJsonValues(property.Value, values);
                }

                break;
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    AddJsonValues(item, values);
                }

                break;
            case JsonValueKind.String:
                values.Add(element.GetString()!);
                break;
            case JsonValueKind.Number:
            case JsonValueKind.True:
            case JsonValueKind.False:
                values.Add(element.GetRawText());
                break;
        }
    }

    private static FrozenDictionary<string, DocumentationDirectory> BuildDirectories(
        FrozenDictionary<string, OkfConcept> concepts,
        IReadOnlyDictionary<string, IndexDocument> indexDocuments)
    {
        var directoryPaths = new HashSet<string>(StringComparer.Ordinal) { "/" };

        foreach (var concept in concepts.Values)
        {
            var directory = OkfPath.GetParent(concept.Id);
            while (directoryPaths.Add(directory) && directory != "/")
            {
                directory = OkfPath.GetParent(directory);
            }
        }

        foreach (var indexPath in indexDocuments.Keys)
        {
            var directory = indexPath;
            while (directoryPaths.Add(directory) && directory != "/")
            {
                directory = OkfPath.GetParent(directory);
            }
        }

        var directories = new Dictionary<string, DocumentationDirectory>(StringComparer.Ordinal);
        foreach (var directoryPath in directoryPaths.Order(StringComparer.Ordinal))
        {
            var candidates = new Dictionary<string, ConceptSummary>(StringComparer.Ordinal);

            foreach (var concept in concepts.Values.Where(concept => OkfPath.GetParent(concept.Id) == directoryPath))
            {
                candidates.Add(concept.Id, ToSummary(concept));
            }

            foreach (var childDirectory in directoryPaths.Where(path => path != "/" && OkfPath.GetParent(path) == directoryPath))
            {
                candidates.Add(childDirectory, new ConceptSummary(
                    childDirectory,
                    childDirectory[(childDirectory.LastIndexOf('/') + 1)..],
                    null,
                    null,
                    [],
                    "directory"));
            }

            var ordered = new List<ConceptSummary>();
            var added = new HashSet<string>(StringComparer.Ordinal);
            if (indexDocuments.TryGetValue(directoryPath, out var index))
            {
                foreach (var link in index.Links)
                {
                    if (!candidates.TryGetValue(link.Id, out var candidate) || !added.Add(link.Id))
                    {
                        continue;
                    }

                    ordered.Add(candidate with
                    {
                        Title = string.IsNullOrWhiteSpace(link.Title) ? candidate.Title : link.Title,
                        Description = link.Description ?? candidate.Description,
                    });
                }
            }

            ordered.AddRange(candidates.Values
                .Where(candidate => added.Add(candidate.Id))
                .OrderBy(candidate => candidate.Id, StringComparer.Ordinal));

            directories.Add(directoryPath, new DocumentationDirectory(directoryPath, ordered));
        }

        return directories.ToFrozenDictionary(StringComparer.Ordinal);
    }

    private static FrozenDictionary<string, IReadOnlyList<string>> BuildIncomingLinks(
        FrozenDictionary<string, OkfConcept> concepts)
    {
        var incoming = concepts.Keys.ToDictionary(
            id => id,
            _ => new List<string>(),
            StringComparer.Ordinal);

        foreach (var concept in concepts.Values)
        {
            foreach (var target in concept.Links)
            {
                incoming[target].Add(concept.Id);
            }
        }

        return incoming.ToFrozenDictionary(
            pair => pair.Key,
            pair => (IReadOnlyList<string>)pair.Value.Order(StringComparer.Ordinal).ToArray(),
            StringComparer.Ordinal);
    }

    private static ConceptSummary ToSummary(OkfConcept concept) => new(
        concept.Id,
        concept.Title,
        concept.Description,
        concept.Type,
        concept.Tags,
        "concept");

    private static string GetDirectoryPath(string relativePath)
    {
        var separator = relativePath.LastIndexOf('/');
        return separator < 0 ? "/" : "/" + relativePath[..separator];
    }

    private void LogParsingError(string relativePath, string message)
    {
        logger.LogError(
            "Failed to parse OKF document {RelativePath}: {Message}",
            relativePath,
            message);
    }

    private sealed record FrontmatterParts(string Yaml, string Body);

    private sealed record IndexLink(string Id, string Title, string? Description);

    private sealed record IndexDocument(string Path, IReadOnlyList<IndexLink> Links);

    private sealed record LoadedConcept(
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
        IReadOnlyList<string> LinkCandidates)
    {
        public OkfConcept ToConcept(IReadOnlySet<string> knownIds) => new(
            Id,
            RelativePath,
            Type,
            Title,
            Description,
            Resource,
            Tags,
            Frontmatter,
            Markdown,
            Body,
            FlattenedFrontmatter,
            LinkCandidates
                .Where(knownIds.Contains)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)
                .ToArray());
    }
}
