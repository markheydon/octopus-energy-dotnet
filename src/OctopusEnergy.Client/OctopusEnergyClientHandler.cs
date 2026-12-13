using OctopusEnergy.Client.Infrastructure.GraphQL;
using OctopusEnergy.Client.Infrastructure.Http;

namespace OctopusEnergy.Client;

/// <summary>
/// Adds Octopus Energy SDK request headers for use with <c>IHttpClientFactory</c>.
/// </summary>
/// <remarks>
/// Register this handler when configuring a named or typed <see cref="HttpClient"/> so
/// authentication, <c>Accept</c>, and <c>User-Agent</c> are applied per request without
/// mutating shared <see cref="HttpClient.DefaultRequestHeaders"/>.
/// HTTP Basic is applied to REST requests only. GraphQL requests whose path contains
/// <c>/graphql</c> do not receive Basic so <c>obtainKrakenToken</c> can run without an
/// <c>Authorization</c> header; authenticated GraphQL calls attach the raw Kraken JWT on the
/// request message before this handler runs. When both this handler and
/// <see cref="OctopusEnergyClient"/> are configured with an API key, REST uses Basic from the
/// client or handler, and this handler does not replace an existing <c>Authorization</c> header.
/// Use the same key in both places when using <c>AddOctopusEnergyClient</c>.
/// See <see href="https://github.com/markheydon/octopus-energy-dotnet/blob/main/docs/how-to/authentication.md">authentication</see>
/// for a hosted registration example.
/// </remarks>
public sealed class OctopusEnergyClientHandler : DelegatingHandler
{
    private readonly string? _apiKey;

    /// <summary>
    /// Creates a handler for unauthenticated public catalogue calls.
    /// </summary>
    public OctopusEnergyClientHandler()
    {
    }

    /// <summary>
    /// Creates a handler that sends the API key as HTTP Basic authentication on REST requests.
    /// </summary>
    /// <param name="apiKey">
    /// Dashboard API key. On REST paths, sent as HTTP Basic authentication with an empty password.
    /// GraphQL paths do not receive Basic from this handler. Treat as a secret; the SDK never logs it.
    /// </param>
    public OctopusEnergyClientHandler(string apiKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(apiKey);
        _apiKey = apiKey;
    }

    /// <inheritdoc />
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        string? apiKeyForBasic = GraphQlEndpoint.RequestTargetsGraphQl(request.RequestUri)
            ? null
            : _apiKey;
        OctopusEnergyRequestHeaders.Apply(request, apiKeyForBasic);
        return base.SendAsync(request, cancellationToken);
    }
}
