using OctopusEnergy.Client.Infrastructure.Configuration;
using OctopusEnergy.Client.Infrastructure.GraphQL;

namespace OctopusEnergy.Client.Tests.Infrastructure.GraphQL;

public sealed class GraphQlEndpointTests
{
    [Fact]
    public void FromRestBaseAddress_WhenV1Root_AppendsGraphQlPath()
    {
        Uri rest = HttpClientConfiguration.NormalizeBaseAddress(new Uri("https://api.octopus.energy/v1/"));

        Uri graphQl = GraphQlEndpoint.FromRestBaseAddress(rest);

        Assert.Equal("https://api.octopus.energy/v1/graphql/", graphQl.AbsoluteUri);
    }

    [Fact]
    public void RequestTargetsGraphQl_WhenAbsoluteGraphQlPath_ReturnsTrue()
    {
        Uri requestUri = new("https://api.octopus.energy/v1/graphql/");

        Assert.True(GraphQlEndpoint.RequestTargetsGraphQl(requestUri));
    }

    [Fact]
    public void RequestTargetsGraphQl_WhenAbsoluteRestPath_ReturnsFalse()
    {
        Uri requestUri = new("https://api.octopus.energy/v1/accounts/A-123/");

        Assert.False(GraphQlEndpoint.RequestTargetsGraphQl(requestUri));
    }

    [Fact]
    public void RequestTargetsGraphQl_WhenUriIsNull_ReturnsFalse()
    {
        Assert.False(GraphQlEndpoint.RequestTargetsGraphQl(null));
    }

    [Fact]
    public void RequestTargetsGraphQl_WhenUriIsNotAbsolute_ReturnsFalse()
    {
        Uri requestUri = new("/v1/graphql/", UriKind.Relative);

        Assert.False(GraphQlEndpoint.RequestTargetsGraphQl(requestUri));
    }
}
