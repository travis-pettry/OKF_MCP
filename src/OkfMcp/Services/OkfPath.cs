namespace OkfMcp.Services;

public static class OkfPath
{
    private static readonly char[] ForbiddenClientCharacters = ['\\', ':', '?', '#'];

    public static string ToConceptId(string relativePath)
    {
        var normalized = relativePath.Replace('\\', '/');
        if (!normalized.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("A concept path must have a .md extension.", nameof(relativePath));
        }

        normalized = normalized[..^3];
        var id = "/" + normalized.TrimStart('/');
        ValidateCanonicalPath(id, allowRoot: false, conceptId: true, generated: true);
        return id;
    }

    public static string ValidateDirectoryPath(string? path)
    {
        path = string.IsNullOrWhiteSpace(path) ? "/" : path;
        ValidateCanonicalPath(path, allowRoot: true, conceptId: false, generated: false);
        return path;
    }

    public static string ValidateConceptId(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new OkfInputException("A canonical concept ID is required.");
        }

        ValidateCanonicalPath(id, allowRoot: false, conceptId: true, generated: false);
        return id;
    }

    public static string GetParent(string path)
    {
        if (path == "/")
        {
            return "/";
        }

        var separator = path.LastIndexOf('/');
        return separator <= 0 ? "/" : path[..separator];
    }

    public static bool TryResolveLink(
        string? target,
        string baseDirectory,
        out string resolvedPath,
        out bool directoryHint)
    {
        resolvedPath = string.Empty;
        directoryHint = false;

        if (string.IsNullOrWhiteSpace(target))
        {
            return false;
        }

        target = target.Trim();
        if (target.StartsWith("#", StringComparison.Ordinal) ||
            target.StartsWith("?", StringComparison.Ordinal) ||
            target.StartsWith("//", StringComparison.Ordinal) ||
            target.Contains('\\'))
        {
            return false;
        }

        if (!target.StartsWith("/", StringComparison.Ordinal) &&
            Uri.TryCreate(target, UriKind.Absolute, out var absoluteUri) &&
            !string.IsNullOrEmpty(absoluteUri.Scheme))
        {
            return false;
        }

        var delimiter = target.IndexOfAny(['#', '?']);
        if (delimiter >= 0)
        {
            target = target[..delimiter];
        }

        if (target.Length == 0)
        {
            return false;
        }

        directoryHint = target.EndsWith("/", StringComparison.Ordinal);

        try
        {
            target = Uri.UnescapeDataString(target);
        }
        catch (UriFormatException)
        {
            return false;
        }

        if (target.Contains(':'))
        {
            return false;
        }

        var segments = target.StartsWith("/", StringComparison.Ordinal)
            ? new List<string>()
            : baseDirectory.Split('/', StringSplitOptions.RemoveEmptyEntries).ToList();

        foreach (var segment in target.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            if (segment == ".")
            {
                continue;
            }

            if (segment == "..")
            {
                if (segments.Count == 0)
                {
                    return false;
                }

                segments.RemoveAt(segments.Count - 1);
                continue;
            }

            if (segment.ContainsAny(['?', '#', '\\', ':']))
            {
                return false;
            }

            segments.Add(segment);
        }

        if (segments.Count == 0)
        {
            resolvedPath = "/";
            return directoryHint;
        }

        var last = segments[^1];
        if (last.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
        {
            segments[^1] = last[..^3];
            directoryHint = false;
        }

        resolvedPath = "/" + string.Join('/', segments);
        return true;
    }

    public static bool IsWithinRoot(string root, string candidate, out string relativePath)
    {
        relativePath = Path.GetRelativePath(root, candidate);
        return relativePath != ".." &&
               !relativePath.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal) &&
               !Path.IsPathFullyQualified(relativePath);
    }

    private static void ValidateCanonicalPath(
        string path,
        bool allowRoot,
        bool conceptId,
        bool generated)
    {
        void Throw(string message)
        {
            if (generated)
            {
                throw new ArgumentException(message, nameof(path));
            }

            throw new OkfInputException(message);
        }

        if (!path.StartsWith("/", StringComparison.Ordinal))
        {
            Throw("OKF paths must begin with '/'.");
        }

        if (path == "/")
        {
            if (!allowRoot)
            {
                Throw("The root path is not a concept ID.");
            }

            return;
        }

        if (path.EndsWith("/", StringComparison.Ordinal))
        {
            Throw("OKF paths must not end with '/'.");
        }

        if (path.IndexOfAny(ForbiddenClientCharacters) >= 0)
        {
            Throw("OKF paths cannot contain filesystem, query, or fragment syntax.");
        }

        var segments = path[1..].Split('/');
        if (segments.Any(segment => segment.Length == 0 || segment is "." or ".."))
        {
            Throw("OKF paths cannot contain empty or traversal segments.");
        }

        if (conceptId && path.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
        {
            Throw("Canonical concept IDs must not include the .md extension.");
        }
    }
}
