using OctopusEnergy.Client.Infrastructure.Configuration;
using OctopusEnergy.Client.Infrastructure.GraphQL;
using OctopusEnergy.Client.Infrastructure.Http;
using OctopusEnergy.Client.Services.AccountBilling;
using OctopusEnergy.Client.Services.Accounts;
using OctopusEnergy.Client.Services.Consumption;
using OctopusEnergy.Client.Services.Devices;
using OctopusEnergy.Client.Services.Industry;
using OctopusEnergy.Client.Services.MeterReadings;
using OctopusEnergy.Client.Services.Octoplus;
using OctopusEnergy.Client.Services.Products;
using OctopusEnergy.Client.Services.ProductSwitch;
using OctopusEnergy.Client.Services.RateLimits;
using OctopusEnergy.Client.Services.SmartMeterTelemetry;
using OctopusEnergy.Client.Services.Viewer;

namespace OctopusEnergy.Client;

/// <summary>
/// Customer-facing client for the public Octopus Energy (Kraken) APIs.
/// </summary>
/// <remarks>
/// Catalogue, account, consumption, industry, and tariff operations use REST
/// (<see cref="DefaultBaseUrl"/> by default) with shared pagination and error handling.
/// When constructed with a dashboard API key, GraphQL-backed resource services
/// (<see cref="Viewer"/>, <see cref="RateLimits"/>, <see cref="MeterReadings"/>,
/// <see cref="AccountBilling"/>, <see cref="Devices"/>, <see cref="SmartMeterTelemetry"/>, <see cref="Octoplus"/>, <see cref="ProductSwitch"/>) exchange the key for a Kraken JWT
/// internally on first use - callers do not choose transport per call or attach tokens.
/// </remarks>
public sealed class OctopusEnergyClient : IOctopusEnergyClient
{
    /// <summary>
    /// Default UK REST API base URL.
    /// </summary>
    public const string DefaultBaseUrl = "https://api.octopus.energy/v1/";

    private readonly HttpClient _httpClient;
    private readonly bool _ownsHttpClient;
    private readonly GraphQlClient? _graphQl;

    /// <summary>
    /// Creates a client with the default UK API base URL.
    /// </summary>
    /// <param name="retryOptions">
    /// Optional retry policy for HTTP 429 and 503 responses. When omitted,
    /// <see cref="OctopusEnergyRetryOptions.Default"/> is used.
    /// </param>
    /// <remarks>
    /// Public catalogue endpoints work without authentication. Account and consumption
    /// calls require an API key; use the <see cref="OctopusEnergyClient(string, OctopusEnergyRetryOptions?)"/> overload.
    /// </remarks>
    public OctopusEnergyClient(OctopusEnergyRetryOptions? retryOptions = null)
        : this(CreateOwnedHttpClient(baseAddress: null), ownsHttpClient: true, apiKey: null, retryOptions)
    {
    }

    /// <summary>
    /// Creates an authenticated client with the default UK API base URL.
    /// </summary>
    /// <param name="apiKey">
    /// Dashboard API key. Sent as HTTP Basic authentication with an empty password.
    /// Treat as a secret; the SDK never logs it.
    /// </param>
    /// <param name="retryOptions">
    /// Optional retry policy for HTTP 429 and 503 responses. When omitted,
    /// <see cref="OctopusEnergyRetryOptions.Default"/> is used.
    /// </param>
    public OctopusEnergyClient(string apiKey, OctopusEnergyRetryOptions? retryOptions = null)
        : this(ValidateApiKey(apiKey), new Uri(DefaultBaseUrl), retryOptions)
    {
    }

    /// <summary>
    /// Creates an authenticated client with a custom API base URL.
    /// </summary>
    /// <param name="apiKey">
    /// Dashboard API key. Sent as HTTP Basic authentication with an empty password.
    /// Treat as a secret; the SDK never logs it.
    /// </param>
    /// <param name="baseAddress">
    /// REST API base URL. Must be an absolute URI. A trailing slash is applied when missing.
    /// </param>
    /// <param name="retryOptions">
    /// Optional retry policy for HTTP 429 and 503 responses. When omitted,
    /// <see cref="OctopusEnergyRetryOptions.Default"/> is used.
    /// </param>
    public OctopusEnergyClient(string apiKey, Uri baseAddress, OctopusEnergyRetryOptions? retryOptions = null)
        : this(ValidateApiKey(apiKey), CreateOwnedHttpClient(ValidateBaseAddress(baseAddress)), ownsHttpClient: true, retryOptions)
    {
    }

    /// <summary>
    /// Creates a client that uses the supplied <see cref="HttpClient"/>.
    /// </summary>
    /// <param name="httpClient">
    /// The HTTP client to use. When <see cref="HttpClient.BaseAddress"/> is null, the SDK uses
    /// <see cref="DefaultBaseUrl"/> for relative REST paths without mutating the supplied instance.
    /// Authentication, <c>Accept</c>, and <c>User-Agent</c> are applied per request.
    /// </param>
    /// <param name="retryOptions">
    /// Optional retry policy for HTTP 429 and 503 responses. When omitted,
    /// <see cref="OctopusEnergyRetryOptions.Default"/> is used.
    /// </param>
    /// <remarks>
    /// Public catalogue endpoints work without authentication. No <c>Authorization</c> header
    /// is added unless an API key constructor is used.
    /// For <c>IHttpClientFactory</c>, register <see cref="OctopusEnergyClientHandler"/> on the
    /// named client and set <see cref="HttpClient.BaseAddress"/> at registration time. The handler
    /// adds HTTP Basic on REST paths only; GraphQL-backed calls need an API key on this client.
    /// </remarks>
    public OctopusEnergyClient(HttpClient httpClient, OctopusEnergyRetryOptions? retryOptions = null)
        : this(httpClient, ownsHttpClient: false, apiKey: null, retryOptions)
    {
    }

    /// <summary>
    /// Creates an authenticated client that uses the supplied <see cref="HttpClient"/>.
    /// </summary>
    /// <param name="apiKey">
    /// Dashboard API key. Sent as HTTP Basic authentication with an empty password.
    /// Treat as a secret; the SDK never logs it.
    /// </param>
    /// <param name="httpClient">
    /// The HTTP client to use. When <see cref="HttpClient.BaseAddress"/> is null, the SDK uses
    /// <see cref="DefaultBaseUrl"/> for relative REST paths without mutating the supplied instance.
    /// Authentication, <c>Accept</c>, and <c>User-Agent</c> are applied per request and do not
    /// replace headers on <see cref="HttpClient.DefaultRequestHeaders"/>.
    /// When both this constructor and <see cref="OctopusEnergyClientHandler"/> supply an API key,
    /// REST calls use HTTP Basic from the client; the handler adds Basic only on REST paths and
    /// does not replace an existing <c>Authorization</c> header (including the raw Kraken JWT on
    /// GraphQL). GraphQL token exchange uses the key from this constructor only.
    /// </param>
    /// <param name="retryOptions">
    /// Optional retry policy for HTTP 429 and 503 responses. When omitted,
    /// <see cref="OctopusEnergyRetryOptions.Default"/> is used.
    /// </param>
    public OctopusEnergyClient(string apiKey, HttpClient httpClient, OctopusEnergyRetryOptions? retryOptions = null)
        : this(ValidateApiKey(apiKey), httpClient, ownsHttpClient: false, retryOptions)
    {
    }

    private OctopusEnergyClient(string apiKey, HttpClient httpClient, bool ownsHttpClient, OctopusEnergyRetryOptions? retryOptions = null)
        : this(httpClient, ownsHttpClient, apiKey, retryOptions)
    {
    }

    private static string ValidateApiKey(string apiKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(apiKey);
        return apiKey;
    }

    private static Uri ValidateBaseAddress(Uri baseAddress)
    {
        ArgumentNullException.ThrowIfNull(baseAddress);
        return baseAddress;
    }

    private OctopusEnergyClient(
        HttpClient httpClient,
        bool ownsHttpClient,
        string? apiKey = null,
        OctopusEnergyRetryOptions? retryOptions = null)
    {
        ArgumentNullException.ThrowIfNull(httpClient);

        _httpClient = httpClient;
        _ownsHttpClient = ownsHttpClient;

        Uri baseAddress = ResolveBaseAddress(httpClient.BaseAddress);

        Rest = new RestClient(_httpClient, baseAddress, apiKey, retryOptions: retryOptions);

        if (apiKey is not null)
        {
            Uri graphQlEndpoint = GraphQlEndpoint.FromRestBaseAddress(baseAddress);
            GraphQlHttpTransport graphQlTransport = new(_httpClient, graphQlEndpoint);
            KrakenTokenProvider tokenProvider = new(graphQlTransport, apiKey);
            _graphQl = new GraphQlClient(graphQlTransport, tokenProvider);
        }

        Accounts = new AccountService(Rest);
        Consumption = new ConsumptionService(Rest);
        Industry = new IndustryService(Rest);
        Products = new ProductService(Rest);
        TariffRates = new TariffRatesService(Rest);
        RateLimits = new RateLimitService(_graphQl);
        MeterReadings = new MeterReadingService(_graphQl);
        Viewer = new ViewerService(_graphQl);
        AccountBilling = new AccountBillingService(_graphQl);
        Devices = new DeviceService(_graphQl);
        SmartMeterTelemetry = new SmartMeterTelemetryService(_graphQl);
        Octoplus = new OctoplusService(_graphQl);
        ProductSwitch = new ProductSwitchService(_graphQl);
    }

    /// <summary>
    /// Customer account detail.
    /// </summary>
    public IAccountService Accounts { get; }

    /// <summary>
    /// Electricity and gas consumption intervals.
    /// </summary>
    public IConsumptionService Consumption { get; }

    /// <summary>
    /// Public industry lookups (postcode GSP and MPAN metadata).
    /// </summary>
    public IIndustryService Industry { get; }

    /// <summary>
    /// Product catalogue and product detail.
    /// </summary>
    public IProductService Products { get; }

    /// <summary>
    /// Standing charges and unit rates for product tariffs.
    /// </summary>
    public ITariffRatesService TariffRates { get; }

    /// <summary>
    /// Kraken hourly points allowance and related rate-limit information.
    /// </summary>
    /// <remarks>
    /// Requires a dashboard API key. Uses GraphQL internally; callers do not supply JWTs or queries.
    /// </remarks>
    public IRateLimitService RateLimits { get; }

    /// <summary>
    /// GraphQL meter reading mutations for the authenticated dashboard API key.
    /// </summary>
    /// <remarks>
    /// Requires a dashboard API key. Uses GraphQL internally; callers do not supply JWTs or queries.
    /// <see cref="IMeterReadingService.CreateGasAsync"/> is implemented from the public schema and unit fixtures;
    /// live allow-list verification remains <strong>Not probed</strong> until a gas-capable dashboard key is available.
    /// See <see href="https://github.com/markheydon/octopus-energy-dotnet/blob/main/docs/planning/graphql-customer-allow-list.md">GraphQL customer allow-list</see>.
    /// </remarks>
    public IMeterReadingService MeterReadings { get; }

    /// <summary>
    /// GraphQL viewer discovery for account numbers linked to the dashboard API key.
    /// </summary>
    /// <remarks>
    /// Requires a dashboard API key. Uses GraphQL internally; callers do not supply JWTs or queries.
    /// </remarks>
    public IViewerService Viewer { get; }

    /// <summary>
    /// GraphQL account bills, ledger transactions, and payments for the authenticated dashboard API key.
    /// </summary>
    /// <remarks>
    /// Requires a dashboard API key. Uses GraphQL internally; callers do not supply JWTs or queries.
    /// Each list uses a separate query to stay under the complexity cap (200).
    /// </remarks>
    public IAccountBillingService AccountBilling { get; }

    /// <summary>
    /// GraphQL SmartFlex devices and <c>flexPlannedDispatches</c> for the authenticated dashboard API key.
    /// </summary>
    /// <remarks>
    /// Requires a dashboard API key. Uses GraphQL internally; callers do not supply JWTs or queries.
    /// Uses <c>flexPlannedDispatches</c> only (not deprecated <c>plannedDispatches</c>).
    /// </remarks>
    public IDeviceService Devices { get; }

    /// <summary>
    /// GraphQL Home Mini / CAD <c>smartMeterTelemetry</c> and EUI64 discovery for the authenticated dashboard API key.
    /// </summary>
    /// <remarks>
    /// Requires a dashboard API key. Uses GraphQL internally; callers do not supply JWTs or queries.
    /// Field rate limits apply; the SDK does not retry <c>KT-CT-1199</c> automatically.
    /// </remarks>
    public ISmartMeterTelemetryService SmartMeterTelemetry { get; }

    /// <summary>
    /// Optional GraphQL Octoplus enrolment, loyalty points, and wheel-of-fortune helpers.
    /// </summary>
    /// <remarks>
    /// Requires a dashboard API key. Saving-session joins are not on the public Kraken GraphQL host; see <see cref="Services.Octoplus.IOctoplusService"/> remarks.
    /// </remarks>
    public IOctoplusService Octoplus { get; }

    /// <summary>
    /// GraphQL <c>initiateProductSwitch</c> for the authenticated dashboard API key.
    /// </summary>
    /// <remarks>
    /// Requires a dashboard API key with permission to switch product or manage account renewals.
    /// Uses GraphQL internally; callers do not supply JWTs or queries. Obtain quote or offer identifiers from Octopus quoting flows outside this SDK.
    /// </remarks>
    public IProductSwitchService ProductSwitch { get; }

    internal RestClient Rest { get; }

    /// <summary>
    /// GraphQL transport and Kraken token handling. Internal; callers use resource services such as
    /// <see cref="Viewer"/> and <see cref="RateLimits"/> instead of choosing REST or GraphQL per call.
    /// </summary>
    internal GraphQlClient? GraphQl => _graphQl;

    /// <inheritdoc />
    public void Dispose()
    {
        _graphQl?.Dispose();

        if (_ownsHttpClient)
        {
            _httpClient.Dispose();
        }
    }

    private static HttpClient CreateOwnedHttpClient(Uri? baseAddress)
    {
        HttpClient httpClient = new(new HttpClientHandler(), disposeHandler: true);
        HttpClientConfiguration.ApplyBaseAddress(httpClient, baseAddress, DefaultBaseUrl);

        return httpClient;
    }

    private static Uri ResolveBaseAddress(Uri? httpClientBaseAddress)
    {
        if (httpClientBaseAddress is not null)
        {
            return HttpClientConfiguration.NormalizeBaseAddress(httpClientBaseAddress);
        }

        return HttpClientConfiguration.NormalizeBaseAddress(new Uri(DefaultBaseUrl));
    }
}
