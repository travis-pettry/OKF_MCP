using System.Globalization;

namespace OkfMcp.Configuration;

public static class ServerPortConfiguration
{
    public const string ConfigurationKey = "Port";
    public const int DefaultPort = 2526;

    public static int Resolve(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var configuredPort = configuration[ConfigurationKey];
        if (string.IsNullOrWhiteSpace(configuredPort))
        {
            return DefaultPort;
        }

        if (!int.TryParse(configuredPort, NumberStyles.Integer, CultureInfo.InvariantCulture, out var port)
            || port is < 1 or > 65535)
        {
            throw new InvalidOperationException(
                $"{ConfigurationKey} must be an integer between 1 and 65535.");
        }

        return port;
    }
}
