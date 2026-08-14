namespace OkfMcp.Configuration;

public static class OkfRootResolver
{
    public static string Resolve(string root, string contentRootPath)
    {
        var combined = Path.IsPathFullyQualified(root)
            ? root
            : Path.Combine(contentRootPath, root);

        var fullPath = Path.GetFullPath(combined);
        var directory = new DirectoryInfo(fullPath);

        if (directory.Exists && directory.Attributes.HasFlag(FileAttributes.ReparsePoint))
        {
            var target = directory.ResolveLinkTarget(returnFinalTarget: true);
            if (target is not null)
            {
                fullPath = Path.GetFullPath(target.FullName);
            }
        }

        return Path.TrimEndingDirectorySeparator(fullPath);
    }
}
