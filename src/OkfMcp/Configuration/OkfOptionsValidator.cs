using Microsoft.Extensions.Options;

namespace OkfMcp.Configuration;

public sealed class OkfOptionsValidator(IHostEnvironment environment) : IValidateOptions<OkfOptions>
{
    public ValidateOptionsResult Validate(string? name, OkfOptions options)
    {
        var failures = new List<string>();

        if (string.IsNullOrWhiteSpace(options.Root))
        {
            failures.Add("Okf:Root is required.");
        }

        if (string.IsNullOrWhiteSpace(options.Name))
        {
            failures.Add("Okf:Name is required.");
        }

        if (string.IsNullOrWhiteSpace(options.Description))
        {
            failures.Add("Okf:Description is required.");
        }

        if (!string.IsNullOrWhiteSpace(options.Root))
        {
            try
            {
                var root = OkfRootResolver.Resolve(options.Root, environment.ContentRootPath);
                if (!Directory.Exists(root))
                {
                    failures.Add("Okf:Root does not exist or is not a directory.");
                }
            }
            catch (Exception exception) when (exception is ArgumentException or IOException or NotSupportedException)
            {
                failures.Add($"Okf:Root is invalid: {exception.Message}");
            }
        }

        return failures.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(failures);
    }
}
