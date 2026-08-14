using Microsoft.Extensions.Options;
using OkfMcp.Configuration;

namespace OkfMcp.Services;

public sealed class OkfBundleInitializationService(
    OkfBundleLoader loader,
    OkfBundleCatalog catalog,
    IOptions<OkfOptions> options,
    IHostEnvironment environment,
    ILogger<OkfBundleInitializationService> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var configuredOptions = options.Value;
        var bundle = await loader.LoadAsync(
            configuredOptions,
            environment.ContentRootPath,
            cancellationToken);

        catalog.Initialize(bundle);
        logger.LogInformation(
            "Loaded OKF corpus {CorpusName} with {ConceptCount} concepts and {DirectoryCount} directories.",
            configuredOptions.Name,
            bundle.Concepts.Count,
            bundle.Directories.Count);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
