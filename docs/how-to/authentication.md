# Authentication

Octopus customer REST calls use a dashboard **API key** sent as HTTP Basic authentication. The key is the username; the password is empty.

## Create an API key

Generate a key in the [Octopus dashboard](https://octopus.energy/dashboard/new/accounts/personal-details/api-access). Treat it as a secret. The SDK never logs API keys or JWTs.

## Construct the client

For account and consumption calls, pass the key at construction time:

```csharp
using OctopusEnergy.Client;

const string apiKey = "sk_test_not_a_real_key";
using var client = new OctopusEnergyClient(apiKey);
```

Public catalogue endpoints (for example products) work without a key. Use the parameterless constructor when you only need unauthenticated calls:

```csharp
using var client = new OctopusEnergyClient();
```

## Custom base URL

The default base URL is `https://api.octopus.energy/v1/`. Other Kraken retail hosts can be supplied for experimentation; the SDK does not claim multi-region support in v1:

```csharp
using var client = new OctopusEnergyClient(
    apiKey,
    new Uri("https://api.example.test/v1/"));
```

A trailing slash is applied when missing so relative REST paths resolve correctly.

## Hosted applications (`IHttpClientFactory`)

In ASP.NET Core or worker hosts, register a named `HttpClient` and resolve `IOctopusEnergyClient` from dependency injection.

The client package references `Microsoft.Extensions.Http` transitively. Your host project does not need a separate package reference when it already references `OctopusEnergy.Client`. Register the client via `AddOctopusEnergyClient` below (or call `services.AddHttpClient()` manually).

### Recommended registration

```csharp
using Microsoft.Extensions.DependencyInjection;
using OctopusEnergy.Client;
using OctopusEnergy.Client.DependencyInjection;

services.AddOctopusEnergyClient(options =>
{
    options.ApiKey = configuration["OctopusEnergy:ApiKey"];
    options.BaseAddress = new Uri(OctopusEnergyClient.DefaultBaseUrl);
});
```

`AddOctopusEnergyClient` registers a named `HttpClient`, attaches `OctopusEnergyClientHandler` when `ApiKey` is set, and exposes `IOctopusEnergyClient` as a singleton. The same `ApiKey` wires HTTP Basic on REST paths through the handler and initialises GraphQL-backed services on the client (Kraken JWT exchange uses the key on the client only). The handler does not send HTTP Basic on `/graphql/` requests so `obtainKrakenToken` can run without an `Authorization` header. Do not register a different key on another handler for that named client.

NuGet **1.2.1** and earlier still send HTTP Basic on GraphQL paths via the handler, which Kraken rejects as `KT-CT-1143` during token exchange. Use **1.2.2** or later for `AddOctopusEnergyClient` with GraphQL-backed services (`client.Viewer`, `client.RateLimits`, and so on).

Optional `OctopusEnergyClientOptions` members:

- `HttpClientName` - defaults to `OctopusEnergy`; must match if other code resolves the same named client from the factory.
- `RetryOptions` - HTTP 429/503 retry for REST calls (defaults to SDK retry policy). Set `OctopusEnergyRetryOptions.Disabled` when your host already retries - see [error handling](error-handling.md#rate-limiting-and-retries).

### Manual registration

When not using `AddOctopusEnergyClient`, choose how the named client is authenticated:

- **Handler carries auth** - REST Basic when other host code also resolves the named `HttpClient`. GraphQL (`Viewer`, `RateLimits`, and other GraphQL-backed services) still requires the API key on `OctopusEnergyClient`; `new OctopusEnergyClient(httpClient)` with handler-only auth does not run viewer discovery.
- **Client carries auth** - simpler when only `OctopusEnergyClient` uses the named client.

`AddOctopusEnergyClient` configures both when `ApiKey` is set (handler Basic on REST only; client key for GraphQL). Do not pass different keys to the handler and the client.

### Handler carries auth

Use this when other code in your host also resolves the named `HttpClient` and needs the same REST authentication. `OctopusEnergyClientHandler` adds HTTP Basic on REST paths only; it does not add `Authorization` on `/graphql/` requests.

```csharp
using Microsoft.Extensions.DependencyInjection;
using OctopusEnergy.Client;

const string apiKey = Environment.GetEnvironmentVariable("OCTOPUS_ENERGY_API_KEY")
    ?? throw new InvalidOperationException("Set OCTOPUS_ENERGY_API_KEY.");

services.AddHttpClient("OctopusEnergy", client =>
{
    client.BaseAddress = new Uri(OctopusEnergyClient.DefaultBaseUrl);
})
.AddHttpMessageHandler(() => new OctopusEnergyClientHandler(apiKey));

// Resolve from the factory when constructing the SDK client:
IHttpClientFactory httpClientFactory = services.BuildServiceProvider()
    .GetRequiredService<IHttpClientFactory>();
using HttpClient httpClient = httpClientFactory.CreateClient("OctopusEnergy");
using OctopusEnergyClient client = new(httpClient);
```

Pass `OctopusEnergyRetryOptions` to any `OctopusEnergyClient` constructor to customise or disable HTTP 429/503 retry behaviour; see [error handling](error-handling.md#rate-limiting-and-retries).

### Client carries auth

Use this when only `OctopusEnergyClient` consumes the named client:

```csharp
services.AddHttpClient("OctopusEnergy", client =>
{
    client.BaseAddress = new Uri(OctopusEnergyClient.DefaultBaseUrl);
});

IHttpClientFactory httpClientFactory = services.BuildServiceProvider()
    .GetRequiredService<IHttpClientFactory>();
using HttpClient httpClient = httpClientFactory.CreateClient("OctopusEnergy");
using OctopusEnergyClient client = new(apiKey, httpClient);
```

For public catalogue calls only, omit the API key on both the handler and the client:

```csharp
services.AddHttpClient("OctopusEnergy", client =>
{
    client.BaseAddress = new Uri(OctopusEnergyClient.DefaultBaseUrl);
})
.AddHttpMessageHandler(() => new OctopusEnergyClientHandler());
```

Set `BaseAddress` on the named client at registration time. The SDK normalises trailing slashes when resolving relative paths but does not rewrite `BaseAddress` on a factory-created instance.

Do not call `new HttpClient()` per request; resolve clients from the factory (or use `new OctopusEnergyClient()` for short-lived console tools).

## Supplying your own `HttpClient`

When you pass an `HttpClient` directly, the SDK does **not** modify `DefaultRequestHeaders` or `BaseAddress` on the instance you supply. Authentication, `Accept`, and `User-Agent` are applied per request. If `BaseAddress` is null, the default UK API URL is used internally for relative paths.

This is a behavioural change from earlier releases, which mutated `DefaultRequestHeaders` and `BaseAddress` on supplied clients. That mutation caused credential and header leakage when sharing a factory-created `HttpClient` across components.

```csharp
using var httpClient = new HttpClient { BaseAddress = new Uri("https://api.example.test/v1/") };
using var client = new OctopusEnergyClient(apiKey, httpClient);
```

When `DefaultRequestHeaders` already includes `Accept: application/json`, the SDK sets `Accept` on each request message instead. Per-request headers take precedence, so a duplicate `Accept` value is not sent on the wire.

See also [pagination](pagination.md#supplying-your-own-httpclient).

## Protect the key in your application

- Do not commit API keys to source control or test fixtures.
- Store keys in environment variables, user secrets, or your host's secret manager.
- Custom `HttpClient` handlers, logging middleware, or diagnostic tools may capture the `Authorization` header. Review anything that logs outbound HTTP requests before enabling it in production.

From NuGet **1.2.0** (milestone **v1.2**), an authenticated `OctopusEnergyClient` exchanges your dashboard API key for a Kraken JWT internally (`obtainKrakenToken` with `APIKey` only) on the first GraphQL-backed call that needs it - not when you construct the client. Callers still construct the client with HTTP Basic semantics only; you do not obtain or attach GraphQL tokens yourself. Package **1.1.0** on nuget.org does not include these accessors. See [coding notes §3](https://github.com/markheydon/octopus-energy-dotnet/blob/main/docs/planning/coding-notes.md) for the verified `Authorization` header scheme.

Public GraphQL-backed operations include `client.Viewer`, `client.RateLimits`, `client.MeterReadings`, `client.AccountBilling`, `client.Devices`, `client.SmartMeterTelemetry`, `client.Octoplus`, and `client.ProductSwitch` - see [REST and GraphQL](../explanation/rest-and-graphql.md) and [API coverage](../reference/api-coverage.md). How-tos: [account billing](account-billing.md), [devices](devices.md), [smart-meter telemetry](smart-meter-telemetry.md), [Octoplus](octoplus.md), [product switch](product-switch.md), and [meter readings](meter-readings.md).

See [coding notes](https://github.com/markheydon/octopus-energy-dotnet/blob/main/docs/planning/coding-notes.md) (section 3, REST).
