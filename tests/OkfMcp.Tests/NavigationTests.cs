using OkfMcp.Services;

namespace OkfMcp.Tests;

public sealed class NavigationTests
{
    [Fact]
    public async Task RootBrowseHonorsIndexThenAppendsOmittedDirectories()
    {
        var services = await TestBundle.CreateServicesAsync();

        var result = services.Navigation.Browse("/");

        Assert.Equal(
            ["/authentication", "/api", "/configuration", "/examples"],
            result.Entries.Select(entry => entry.Id));
        Assert.Equal("Indexed authentication guidance.", result.Entries[0].Description);
        Assert.Equal("directory", result.Entries[^1].Kind);
    }

    [Fact]
    public async Task NestedBrowsePreservesIndexOrdering()
    {
        var services = await TestBundle.CreateServicesAsync();

        var result = services.Navigation.Browse("/api/payments");

        Assert.Equal(["/api/payments/get", "/api/payments/create"], result.Entries.Select(entry => entry.Id));
    }

    [Fact]
    public async Task SynthesizesNavigationWhenIndexIsMissing()
    {
        var services = await TestBundle.CreateServicesAsync();

        var result = services.Navigation.Browse("/examples");

        var entry = Assert.Single(result.Entries);
        Assert.Equal("/examples/quickstart", entry.Id);
        Assert.Equal("concept", entry.Kind);
    }

    [Fact]
    public async Task ReportsMissingDirectoryWithoutFilesystemDetails()
    {
        var services = await TestBundle.CreateServicesAsync();

        var exception = Assert.Throws<OkfInputException>(() => services.Navigation.Browse("/missing"));

        Assert.Equal("Directory '/missing' was not found.", exception.Message);
    }
}
