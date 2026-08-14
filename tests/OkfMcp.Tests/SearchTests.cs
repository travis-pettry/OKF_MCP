using OkfMcp.Services;

namespace OkfMcp.Tests;

public sealed class SearchTests
{
    [Theory]
    [InlineData("Create Payment", "/api/payments/create")]
    [InlineData("credential requirements", "/authentication")]
    [InlineData("idempotency key", "/api/payments/create")]
    [InlineData("forty-two", "/configuration")]
    public async Task SearchesTitlesDescriptionsBodiesAndUnknownFrontmatter(string query, string expectedId)
    {
        var services = await TestBundle.CreateServicesAsync();

        var response = services.Search.Search(query, null, null, null, 10);

        Assert.NotEmpty(response.Results);
        Assert.Equal(expectedId, response.Results[0].Id);
        Assert.False(string.IsNullOrWhiteSpace(response.Results[0].Snippet));
    }

    [Fact]
    public async Task AppliesPathTypeAndTagFiltersCaseInsensitively()
    {
        var services = await TestBundle.CreateServicesAsync();

        var response = services.Search.Search(
            "PAYMENT",
            "/api/payments",
            "api endpoint",
            ["PAYMENTS", "READ"],
            10);

        var result = Assert.Single(response.Results);
        Assert.Equal("/api/payments/get", result.Id);
    }

    [Fact]
    public async Task RankingAndLimitAreDeterministic()
    {
        var services = await TestBundle.CreateServicesAsync();

        var first = services.Search.Search("payment operation", null, null, null, 1);
        var second = services.Search.Search("payment operation", null, null, null, 1);

        Assert.Single(first.Results);
        Assert.Equal(first.Results, second.Results);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(51)]
    public async Task RejectsInvalidLimits(int limit)
    {
        var services = await TestBundle.CreateServicesAsync();

        Assert.Throws<OkfInputException>(() => services.Search.Search("payment", null, null, null, limit));
    }

    [Fact]
    public async Task RejectsMissingSearchScope()
    {
        var services = await TestBundle.CreateServicesAsync();

        var exception = Assert.Throws<OkfInputException>(
            () => services.Search.Search("payment", "/missing", null, null, 10));
        Assert.Equal("Directory '/missing' was not found.", exception.Message);
    }
}
