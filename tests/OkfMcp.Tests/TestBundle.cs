using Microsoft.Extensions.Logging.Abstractions;
using OkfMcp.Configuration;
using OkfMcp.Models;
using OkfMcp.Services;

namespace OkfMcp.Tests;

internal static class TestBundle
{
    public static string Root => Path.Combine(AppContext.BaseDirectory, "Fixtures", "OkfBundle");

    public static OkfOptions CreateOptions(string? root = null) => new()
    {
        Root = root ?? Root,
        Name = "Example SDK",
        Description = "Authoritative documentation for the Example SDK",
        Version = "2.x",
        SourceUrl = "https://example.test/docs",
    };

    public static async Task<OkfBundle> LoadAsync(OkfOptions? options = null) =>
        await new OkfBundleLoader(NullLogger<OkfBundleLoader>.Instance)
            .LoadAsync(options ?? CreateOptions(), AppContext.BaseDirectory);

    public static async Task<TestServices> CreateServicesAsync()
    {
        var catalog = new OkfBundleCatalog();
        catalog.Initialize(await LoadAsync());
        var navigation = new DocumentationNavigationService(catalog);
        return new TestServices(
            catalog,
            navigation,
            new DocumentationSearchService(catalog),
            new DocumentationRelationshipService(catalog, navigation));
    }

    public static string CopyToTemporaryDirectory()
    {
        var destination = Path.Combine(Path.GetTempPath(), "okf-mcp-tests", Guid.NewGuid().ToString("N"));
        CopyDirectory(Root, destination);
        return destination;
    }

    private static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var file in Directory.EnumerateFiles(source))
        {
            File.Copy(file, Path.Combine(destination, Path.GetFileName(file)));
        }

        foreach (var directory in Directory.EnumerateDirectories(source))
        {
            CopyDirectory(directory, Path.Combine(destination, Path.GetFileName(directory)));
        }
    }
}

internal sealed record TestServices(
    OkfBundleCatalog Catalog,
    DocumentationNavigationService Navigation,
    DocumentationSearchService Search,
    DocumentationRelationshipService Relationships);
