using Microsoft.Extensions.Configuration;
using OkfMcp.Configuration;

namespace OkfMcp.Tests;

public sealed class ServerPortConfigurationTests
{
    [Fact]
    public void ResolveUsesDefaultWhenPortIsNotConfigured()
    {
        var configuration = new ConfigurationBuilder().Build();

        var port = ServerPortConfiguration.Resolve(configuration);

        Assert.Equal(ServerPortConfiguration.DefaultPort, port);
    }

    [Theory]
    [InlineData("1")]
    [InlineData("8080")]
    [InlineData("65535")]
    public void ResolveReturnsConfiguredPort(string configuredPort)
    {
        var configuration = CreateConfiguration(configuredPort);

        var port = ServerPortConfiguration.Resolve(configuration);

        Assert.Equal(int.Parse(configuredPort), port);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("65536")]
    [InlineData("not-a-port")]
    public void ResolveRejectsInvalidPort(string configuredPort)
    {
        var configuration = CreateConfiguration(configuredPort);

        var exception = Assert.Throws<InvalidOperationException>(
            () => ServerPortConfiguration.Resolve(configuration));

        Assert.Equal("Port must be an integer between 1 and 65535.", exception.Message);
    }

    private static IConfiguration CreateConfiguration(string port) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [ServerPortConfiguration.ConfigurationKey] = port,
            })
            .Build();
}
