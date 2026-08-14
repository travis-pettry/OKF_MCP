using OkfMcp.Models;
using OkfMcp.Services;

namespace OkfMcp.Tests;

public sealed class BundleLoaderTests
{
    [Fact]
    public async Task DiscoversConceptsAndBuildsCanonicalIds()
    {
        var bundle = await TestBundle.LoadAsync();

        Assert.Equal(5, bundle.Concepts.Count);
        Assert.Equal(
            [
                "/api/payments/create",
                "/api/payments/get",
                "/authentication",
                "/configuration",
                "/examples/quickstart",
            ],
            bundle.Concepts.Keys.Order(StringComparer.Ordinal));
        Assert.DoesNotContain(bundle.Concepts.Keys, id => id.EndsWith("index", StringComparison.Ordinal));
        Assert.DoesNotContain(bundle.Concepts.Keys, id => id.EndsWith("log", StringComparison.Ordinal));
        Assert.Equal("0.2", bundle.OkfVersion);
    }

    [Fact]
    public async Task PreservesUnknownFrontmatterAndUnknownTypes()
    {
        var bundle = await TestBundle.LoadAsync();
        var configuration = bundle.Concepts["/configuration"];

        Assert.Equal(
            "forty-two",
            configuration.Frontmatter
                .GetProperty("x-extra")
                .GetProperty("answer")
                .GetString());
        Assert.Equal("Example Walkthrough", bundle.Concepts["/examples/quickstart"].Type);
    }

    [Fact]
    public async Task AppliesExcludePatternsBeforeIndexing()
    {
        var options = TestBundle.CreateOptions();
        options.Exclude = ["api/**"];

        var bundle = await TestBundle.LoadAsync(options);

        Assert.DoesNotContain(bundle.Concepts.Keys, id => id.StartsWith("/api/", StringComparison.Ordinal));
        Assert.False(bundle.Directories.ContainsKey("/api"));
    }

    [Fact]
    public async Task ReportsMalformedConceptUsingRelativePath()
    {
        var temporaryRoot = TestBundle.CopyToTemporaryDirectory();
        try
        {
            await File.WriteAllTextAsync(
                Path.Combine(temporaryRoot, "malformed.md"),
                "---\ntitle: Missing type\n---\n\n# Invalid");

            var exception = await Assert.ThrowsAsync<OkfBundleLoadException>(
                () => TestBundle.LoadAsync(TestBundle.CreateOptions(temporaryRoot)));

            Assert.Contains("malformed.md", exception.Message, StringComparison.Ordinal);
            Assert.DoesNotContain(temporaryRoot, exception.Message, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            Directory.Delete(temporaryRoot, recursive: true);
        }
    }

    [Theory]
    [InlineData("../secret")]
    [InlineData("/api/../secret")]
    [InlineData("C:\\secret")]
    [InlineData("/api//payments")]
    public void RejectsUnsafeClientPaths(string path)
    {
        Assert.Throws<OkfInputException>(() => OkfPath.ValidateDirectoryPath(path));
    }
}
