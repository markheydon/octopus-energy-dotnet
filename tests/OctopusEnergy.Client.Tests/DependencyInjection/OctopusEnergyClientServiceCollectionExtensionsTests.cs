using System.Net;
using Microsoft.Extensions.DependencyInjection;
using OctopusEnergy.Client.DependencyInjection;
using OctopusEnergy.Client.Infrastructure.Authentication;
using OctopusEnergy.Client.Models.Products;
using OctopusEnergy.Client.Models.Viewer;

namespace OctopusEnergy.Client.Tests.DependencyInjection;

public sealed class OctopusEnergyClientServiceCollectionExtensionsTests
{
    private const string ProbeApiKey = "probe-key";

    [Fact]
    public void AddOctopusEnergyClient_RegistersClient()
    {
        ServiceCollection services = new();
        services.AddOctopusEnergyClient(options =>
        {
            options.ApiKey = ProbeApiKey;
            options.BaseAddress = new Uri(OctopusEnergyClient.DefaultBaseUrl);
        });

        using ServiceProvider provider = services.BuildServiceProvider();
        IOctopusEnergyClient client = provider.GetRequiredService<IOctopusEnergyClient>();

        Assert.NotNull(client);
        Assert.NotNull(client.Products);

        OctopusEnergyClient concrete = Assert.IsType<OctopusEnergyClient>(client);
        Assert.NotNull(concrete.GraphQl);
    }

    [Fact]
    public async Task AddOctopusEnergyClient_WithApiKey_GetViewerAsync_ExchangesTokenWithoutBasicOnObtainKrakenToken()
    {
        const string expectedToken =
            "eyJhbGciOiJub25lIiwidHlwIjoiSldUIn0.eyJleHAiOjQ3MDAwMDAwMDB9.test-access-signature";

        QueuedHttpMessageHandler innerHandler = new();
        innerHandler.Enqueue(HttpStatusCode.OK, FixtureFile.Read("graphql-obtain-token.json"));
        innerHandler.Enqueue(HttpStatusCode.OK, FixtureFile.Read("graphql-allow-list-viewer.json"));

        await using ServiceProvider provider = BuildProviderWithQueuedHandler(innerHandler);
        IOctopusEnergyClient client = provider.GetRequiredService<IOctopusEnergyClient>();

        ViewerDetail viewer = await client.Viewer.GetViewerAsync(CancellationToken.None);

        Assert.Equal("viewer-id-redacted", viewer.Id);
        Assert.Equal(["A-TEST0001", "A-TEST0002", "A-TEST0003"], viewer.AccountNumbers);
        Assert.Equal(2, innerHandler.SentRequests.Count);

        HttpRequestMessage obtainRequest = innerHandler.SentRequests[0];
        Assert.Null(obtainRequest.Headers.Authorization);

        HttpRequestMessage viewerRequest = innerHandler.SentRequests[1];
        Assert.True(
            viewerRequest.Headers.TryGetValues("Authorization", out IEnumerable<string>? authValues),
            "Expected a raw Kraken Authorization header on the viewer request.");
        Assert.Equal(expectedToken, Assert.Single(authValues));
    }

    [Fact]
    public async Task AddOctopusEnergyClient_WithApiKey_ListProductsAsync_SendsBasicOnRest()
    {
        QueuedHttpMessageHandler innerHandler = new();
        innerHandler.Enqueue(HttpStatusCode.OK, FixtureFile.Read("products-list-page-2.json"));

        await using ServiceProvider provider = BuildProviderWithQueuedHandler(innerHandler);
        IOctopusEnergyClient client = provider.GetRequiredService<IOctopusEnergyClient>();

        await foreach (Product _ in client.Products.ListAsync(cancellationToken: CancellationToken.None))
        {
            break;
        }

        HttpRequestMessage request = Assert.Single(innerHandler.SentRequests);
        Assert.Equal("Basic", request.Headers.Authorization?.Scheme);
        Assert.Equal(
            BasicApiKeyHeader.Create(ProbeApiKey).Parameter,
            request.Headers.Authorization?.Parameter);
    }

    private static ServiceProvider BuildProviderWithQueuedHandler(QueuedHttpMessageHandler innerHandler)
    {
        ServiceCollection services = new();
        services.AddHttpClient(OctopusEnergyClientOptions.DefaultHttpClientName)
            .ConfigurePrimaryHttpMessageHandler(() => innerHandler);

        services.AddOctopusEnergyClient(options =>
        {
            options.ApiKey = ProbeApiKey;
            options.BaseAddress = new Uri("https://api.example.test/v1/");
        });

        return services.BuildServiceProvider();
    }
}
