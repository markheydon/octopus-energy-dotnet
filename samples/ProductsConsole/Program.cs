using System.Net.Http;
using OctopusEnergy.Client;
using OctopusEnergy.Client.Models.AccountBilling;
using OctopusEnergy.Client.Models.Accounts;
using OctopusEnergy.Client.Models.Common;
using OctopusEnergy.Client.Models.Consumption;
using OctopusEnergy.Client.Models.Devices;
using OctopusEnergy.Client.Models.Industry;
using OctopusEnergy.Client.Models.MeterReadings;
using OctopusEnergy.Client.Models.Octoplus;
using OctopusEnergy.Client.Models.Products;
using OctopusEnergy.Client.Models.RateLimits;
using OctopusEnergy.Client.Models.SmartMeterTelemetry;
using OctopusEnergy.Client.Models.Viewer;

const string ApiKeyEnvironmentVariable = "OCTOPUS_ENERGY_API_KEY";
const string AccountNumberEnvironmentVariable = "OCTOPUS_ENERGY_ACCOUNT_NUMBER";
const string PostcodeEnvironmentVariable = "OCTOPUS_ENERGY_POSTCODE";
const string MpanEnvironmentVariable = "OCTOPUS_ENERGY_MPAN";
const string ElectricityMeterSerialEnvironmentVariable = "OCTOPUS_ENERGY_ELECTRICITY_METER_SERIAL";
const string MprnEnvironmentVariable = "OCTOPUS_ENERGY_MPRN";
const string GasMeterSerialEnvironmentVariable = "OCTOPUS_ENERGY_GAS_METER_SERIAL";
const string DefaultPostcode = "W1 1AA";
const int MaxProductsToList = 5;
const int TariffRatesPageSize = 1;
const int ConsumptionPageSize = 1;
const string ProductSwitchSmokeSkipDetail =
    "InitiateAsync changes tariffs; not exercised in automated smoke (see docs/how-to/product-switch.md).";
const string MeterReadingMutationsEnvironmentVariable = "OCTOPUS_ENERGY_ENABLE_METER_READING_MUTATIONS";
const string MeterReadingMutationsSmokeSkipDetail =
    "Meter reading mutations are opt-in; set OCTOPUS_ENERGY_ENABLE_METER_READING_MUTATIONS=1 (see samples/README.md).";

using CancellationTokenSource cancellation = new();
Console.CancelKeyPress += (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    cancellation.Cancel();
};

string? apiKey = Environment.GetEnvironmentVariable(ApiKeyEnvironmentVariable);
string? accountNumber = Environment.GetEnvironmentVariable(AccountNumberEnvironmentVariable);
string postcode = Environment.GetEnvironmentVariable(PostcodeEnvironmentVariable) ?? DefaultPostcode;
string? mpanOverride = Environment.GetEnvironmentVariable(MpanEnvironmentVariable);
string? electricityMeterSerialOverride = Environment.GetEnvironmentVariable(ElectricityMeterSerialEnvironmentVariable);
string? mprnOverride = Environment.GetEnvironmentVariable(MprnEnvironmentVariable);
string? gasMeterSerialOverride = Environment.GetEnvironmentVariable(GasMeterSerialEnvironmentVariable);
CancellationToken cancellationToken = cancellation.Token;

SmokeRecorder recorder = new();

try
{
    bool hasApiKey = !string.IsNullOrWhiteSpace(apiKey);
    Account? account = null;
    string? accountMpan = null;
    ProductDetail? productDetail = null;

    if (hasApiKey)
    {
        if (await TryRunSectionAsync(
                recorder,
                "authenticated client",
                async () =>
                {
                    account = await RunAuthenticatedSmokeAsync(
                        recorder,
                        apiKey!,
                        accountNumber,
                        mpanOverride,
                        electricityMeterSerialOverride,
                        mprnOverride,
                        gasMeterSerialOverride,
                        cancellationToken);
                }))
        {
            recorder.WriteSummary();
            Console.WriteLine("Smoke check failed.");
            return 1;
        }

        if (account is not null)
        {
            TryResolveImportElectricityMpan(account, out accountMpan);
        }

        Console.WriteLine();
    }
    else
    {
        recorder.Skip("authenticated client", $"{ApiKeyEnvironmentVariable} not set");
        recorder.Skip("electricity consumption", "requires authenticated client");
        recorder.Skip("gas consumption", "requires authenticated client");
        recorder.Skip("rate limits", "requires authenticated client");
        recorder.Skip("viewer", "requires authenticated client");
        recorder.Skip("meter readings", "requires authenticated client");
        recorder.Skip("account billing", "requires authenticated client");
        recorder.Skip("smartflex devices", "requires authenticated client");
        recorder.Skip("smartflex planned dispatches", "requires authenticated client");
        recorder.Skip("smart meter telemetry discovery", "requires authenticated client");
        recorder.Skip("smart meter telemetry read", "requires authenticated client");
        recorder.Skip("product switch", "requires authenticated client");
    }

    if (await TryRunSectionAsync(
            recorder,
            "public catalogue",
            async () =>
            {
                productDetail = await RunProductsSmokeAsync(recorder, cancellationToken);
            }))
    {
        recorder.WriteSummary();
        Console.WriteLine("Smoke check failed.");
        return 1;
    }

    Console.WriteLine();

    if (await TryRunSectionAsync(
            recorder,
            "tariff rates",
            () => RunTariffRatesSmokeAsync(recorder, productDetail!, cancellationToken)))
    {
        recorder.WriteSummary();
        Console.WriteLine("Smoke check failed.");
        return 1;
    }

    Console.WriteLine();

    if (await TryRunSectionAsync(
            recorder,
            "industry lookups",
            () => RunIndustrySmokeAsync(recorder, postcode, mpanOverride, accountMpan, cancellationToken)))
    {
        recorder.WriteSummary();
        Console.WriteLine("Smoke check failed.");
        return 1;
    }

    Console.WriteLine();
    recorder.WriteSummary();

    if (!hasApiKey)
    {
        Console.WriteLine("=== Authenticated endpoints (skipped) ===");
        Console.WriteLine();
        WriteOptionalApiKeyHelp();
    }

    if (recorder.HasFailures)
    {
        Console.WriteLine("Smoke check failed.");
        return 1;
    }

    Console.WriteLine("Smoke check succeeded.");
    return 0;
}
catch (OperationCanceledException)
{
    return 130;
}

static async Task<bool> TryRunSectionAsync(SmokeRecorder recorder, string section, Func<Task> action)
{
    try
    {
        await action();
        return false;
    }
    catch (OperationCanceledException)
    {
        throw;
    }
    catch (HttpRequestException ex)
    {
        WriteSmokeFailure(section, ex.Message);
        recorder.Fail(section, ex.Message);
        return true;
    }
    catch (OctopusEnergyException ex)
    {
        WriteSmokeFailure(section, ex.Message);
        recorder.Fail(section, ex.Message);
        return true;
    }
}

static async Task<Account?> RunAuthenticatedSmokeAsync(
    SmokeRecorder recorder,
    string apiKey,
    string? accountNumber,
    string? mpanOverride,
    string? electricityMeterSerialOverride,
    string? mprnOverride,
    string? gasMeterSerialOverride,
    CancellationToken cancellationToken)
{
    Console.WriteLine("=== Authenticated client (API key) ===");
    Console.WriteLine();

    using OctopusEnergyClient authenticatedClient = new(apiKey);

    if (string.IsNullOrWhiteSpace(accountNumber))
    {
        Console.WriteLine(
            "Set {0} to fetch account detail and consumption. Listing one product to smoke-test HTTP Basic auth.",
            AccountNumberEnvironmentVariable);
        Console.WriteLine();
        WriteOptionalAccountNumberHelp();
        Console.WriteLine();

        string productCode = await RunProductsListAsync(
            authenticatedClient,
            1,
            cancellationToken);

        Console.WriteLine("Authenticated list succeeded (first product: {0}).", productCode);

        if (TryResolveElectricityConsumptionTarget(
                null,
                mpanOverride,
                electricityMeterSerialOverride,
                out string? mpan,
                out string? electricitySerial))
        {
            await RunElectricityConsumptionSmokeAsync(
                authenticatedClient,
                mpan!,
                electricitySerial!,
                cancellationToken);
            recorder.Pass("electricity consumption");
            await RunMeterReadingMutationsIfEnabledAsync(
                authenticatedClient,
                recorder,
                mpan!,
                electricitySerial!,
                mprn: null,
                gasSerial: null,
                cancellationToken);
            await RunReadingConsentSmokeAsync(
                authenticatedClient,
                recorder,
                mpan!,
                cancellationToken);
        }
        else
        {
            string reason =
                $"Set {AccountNumberEnvironmentVariable} or both {MpanEnvironmentVariable} and {ElectricityMeterSerialEnvironmentVariable}.";
            WriteConsumptionSkipped("electricity", reason);
            recorder.Skip("electricity consumption", reason);
            recorder.Skip("meter readings", reason);
            recorder.Skip("reading consent granularity", reason);
        }

        if (TryResolveGasConsumptionTarget(
                null,
                mprnOverride,
                gasMeterSerialOverride,
                out string? mprn,
                out string? gasSerial))
        {
            await RunGasConsumptionSmokeAsync(
                authenticatedClient,
                mprn!,
                gasSerial!,
                cancellationToken);
            recorder.Pass("gas consumption");
            if (IsMeterReadingMutationsEnabled())
            {
                await RunGasMeterReadingsSmokeAsync(
                    authenticatedClient,
                    recorder,
                    mprn!,
                    gasSerial!,
                    cancellationToken);
            }
            else
            {
                recorder.Skip("gas meter readings", MeterReadingMutationsSmokeSkipDetail);
            }
        }
        else
        {
            string reason =
                $"Set {AccountNumberEnvironmentVariable} or both {MprnEnvironmentVariable} and {GasMeterSerialEnvironmentVariable}.";
            WriteConsumptionSkipped("gas", reason);
            recorder.Skip("gas consumption", reason);
            recorder.Skip("gas meter readings", reason);
        }

        await RunViewerSmokeAsync(authenticatedClient, recorder, cancellationToken);
        await RunRateLimitsSmokeAsync(authenticatedClient, recorder, cancellationToken);
        string billingSkipReason =
            $"Set {AccountNumberEnvironmentVariable} to exercise GraphQL account billing lists.";
        WriteAccountBillingSkipped(billingSkipReason);
        recorder.Skip("account billing", billingSkipReason);
        WriteDevicesAndTelemetrySkipped(billingSkipReason);
        recorder.Skip("smartflex devices", billingSkipReason);
        recorder.Skip("smartflex planned dispatches", billingSkipReason);
        recorder.Skip("smart meter telemetry discovery", billingSkipReason);
        recorder.Skip("smart meter telemetry read", billingSkipReason);
        recorder.Skip("product switch", ProductSwitchSmokeSkipDetail);
        recorder.Pass("authenticated client");
        return null;
    }

    Console.WriteLine(
        "Fetching account detail with {0}(apiKey).",
        nameof(OctopusEnergyClient));
    Console.WriteLine();

    Account account = await authenticatedClient.Accounts.GetAsync(accountNumber, cancellationToken);
    WriteAccountSummary(account);

    if (TryResolveElectricityConsumptionTarget(
            account,
            mpanOverride,
            electricityMeterSerialOverride,
            out string? accountMpan,
            out string? accountElectricitySerial))
    {
        await RunElectricityConsumptionSmokeAsync(
            authenticatedClient,
            accountMpan!,
            accountElectricitySerial!,
            cancellationToken);
        recorder.Pass("electricity consumption");
        await RunMeterReadingMutationsIfEnabledAsync(
            authenticatedClient,
            recorder,
            accountMpan!,
            accountElectricitySerial!,
            mprn: null,
            gasSerial: null,
            cancellationToken);
        await RunReadingConsentSmokeAsync(
            authenticatedClient,
            recorder,
            accountMpan!,
            cancellationToken);
    }
    else
    {
        const string reason = "No import electricity meter with a serial number was returned on the account.";
        WriteConsumptionSkipped("electricity", reason);
        recorder.Skip("electricity consumption", reason);
        recorder.Skip("meter readings", reason);
        recorder.Skip("gas meter readings", reason);
        recorder.Skip("reading consent granularity", reason);
    }

    if (TryResolveGasConsumptionTarget(
            account,
            mprnOverride,
            gasMeterSerialOverride,
            out string? accountMprn,
            out string? accountGasSerial))
    {
        await RunGasConsumptionSmokeAsync(
            authenticatedClient,
            accountMprn!,
            accountGasSerial!,
            cancellationToken);
        recorder.Pass("gas consumption");
        if (IsMeterReadingMutationsEnabled())
        {
            await RunGasMeterReadingsSmokeAsync(
                authenticatedClient,
                recorder,
                accountMprn!,
                accountGasSerial!,
                cancellationToken);
        }
        else
        {
            recorder.Skip("gas meter readings", MeterReadingMutationsSmokeSkipDetail);
        }
    }
    else
    {
        const string reason = "No gas meter with a serial number was returned on the account.";
        WriteConsumptionSkipped("gas", reason);
        recorder.Skip("gas consumption", reason);
        recorder.Skip("gas meter readings", reason);
    }

    await RunViewerSmokeAsync(authenticatedClient, recorder, cancellationToken);
    await RunRateLimitsSmokeAsync(authenticatedClient, recorder, cancellationToken);
    await RunAccountBillingSmokeAsync(
        authenticatedClient,
        recorder,
        accountNumber,
        cancellationToken);
    await RunDevicesSmokeAsync(
        authenticatedClient,
        recorder,
        accountNumber,
        cancellationToken);
    await RunSmartMeterTelemetrySmokeAsync(
        authenticatedClient,
        recorder,
        accountNumber,
        cancellationToken);
    await RunOctoplusSmokeAsync(
        authenticatedClient,
        recorder,
        accountNumber,
        cancellationToken);
    recorder.Skip("product switch", ProductSwitchSmokeSkipDetail);
    recorder.Pass("authenticated client");
    return account;
}

static async Task RunViewerSmokeAsync(
    OctopusEnergyClient client,
    SmokeRecorder recorder,
    CancellationToken cancellationToken)
{
    Console.WriteLine();
    Console.WriteLine("Viewer (GraphQL-backed, API key):");

    ViewerDetail viewer = await client.Viewer.GetViewerAsync(cancellationToken);
    Console.WriteLine("  Linked accounts: {0}", viewer.AccountNumbers.Count);

    recorder.Pass("viewer");
}

static async Task RunAccountBillingSmokeAsync(
    OctopusEnergyClient client,
    SmokeRecorder recorder,
    string accountNumber,
    CancellationToken cancellationToken)
{
    const int first = 1;

    Console.WriteLine();
    Console.WriteLine("Account billing (GraphQL-backed, API key; first page only):");

    AccountBillListRequest billsRequest = new()
    {
        First = first,
        IncludeBillsWithoutPdf = true,
    };

    GraphQlRelayPage<AccountBill> bills = await client.AccountBilling.ListBillsPageAsync(
        accountNumber,
        billsRequest,
        cancellationToken);
    Console.WriteLine("  Bills: {0} on this page (has next: {1})", bills.Results.Count, bills.HasNextPage);

    GraphQlRelayPage<AccountTransaction> transactions = await client.AccountBilling.ListTransactionsPageAsync(
        accountNumber,
        new AccountTransactionListRequest { First = first },
        cancellationToken);
    Console.WriteLine(
        "  Transactions: {0} on this page (has next: {1})",
        transactions.Results.Count,
        transactions.HasNextPage);

    GraphQlRelayPage<AccountPayment> payments = await client.AccountBilling.ListPaymentsPageAsync(
        accountNumber,
        new AccountPaymentListRequest { First = first },
        cancellationToken);
    Console.WriteLine(
        "  Payments: {0} on this page (has next: {1})",
        payments.Results.Count,
        payments.HasNextPage);

    recorder.Pass("account billing");
}

static async Task RunRateLimitsSmokeAsync(
    OctopusEnergyClient client,
    SmokeRecorder recorder,
    CancellationToken cancellationToken)
{
    Console.WriteLine();
    Console.WriteLine("Rate limits (GraphQL-backed, API key):");

    RateLimitInfo info = await client.RateLimits.GetRateLimitInfoAsync(cancellationToken);
    PointsAllowanceRateLimit? allowance = info.PointsAllowanceRateLimit;

    if (allowance is null)
    {
        Console.WriteLine("  pointsAllowanceRateLimit: not returned");
    }
    else
    {
        Console.WriteLine(
            "  Hourly points: {0} remaining of {1}",
            allowance.Remaining,
            allowance.Limit);
    }

    recorder.Pass("rate limits");
}

static async Task RunDevicesSmokeAsync(
    OctopusEnergyClient client,
    SmokeRecorder recorder,
    string accountNumber,
    CancellationToken cancellationToken)
{
    Console.WriteLine();
    Console.WriteLine("SmartFlex devices (GraphQL-backed, API key):");

    IReadOnlyList<SmartFlexDevice> devices = await client.Devices.ListDevicesAsync(
        accountNumber,
        cancellationToken);
    Console.WriteLine("  Devices: {0}", devices.Count);
    recorder.Pass("smartflex devices");

    if (devices.Count == 0)
    {
        recorder.Skip("smartflex planned dispatches", "No SmartFlex devices on the account.");
        return;
    }

    SmartFlexDevice first = devices[0];
    Console.WriteLine(
        "  First device: {0} ({1})",
        string.IsNullOrWhiteSpace(first.Name) ? first.Id : first.Name,
        first.TypeName);

    if (string.IsNullOrWhiteSpace(first.Id))
    {
        recorder.Skip("smartflex planned dispatches", "Device list item had no id.");
        return;
    }

    try
    {
        IReadOnlyList<FlexPlannedDispatch> dispatches = await client.Devices.ListFlexPlannedDispatchesAsync(
            first.Id,
            cancellationToken);
        Console.WriteLine("  Planned dispatches: {0}", dispatches.Count);
        recorder.Pass("smartflex planned dispatches");
    }
    catch (OctopusEnergyKrakenException ex)
    {
        TryRecordExpectedKrakenQuery(recorder, "smartflex planned dispatches", ex);
    }
}

static async Task RunSmartMeterTelemetrySmokeAsync(
    OctopusEnergyClient client,
    SmokeRecorder recorder,
    string accountNumber,
    CancellationToken cancellationToken)
{
    Console.WriteLine();
    Console.WriteLine("Smart meter telemetry (GraphQL-backed, API key):");

    IReadOnlyList<SmartMeterDevice> devices = await client.SmartMeterTelemetry.ListSmartDevicesAsync(
        accountNumber,
        cancellationToken);
    Console.WriteLine("  Smart devices (EUI64): {0}", devices.Count);
    recorder.Pass("smart meter telemetry discovery");

    if (devices.Count == 0)
    {
        recorder.Skip("smart meter telemetry read", "No smart devices returned for telemetry discovery.");
        return;
    }

    string deviceId = devices[0].DeviceId;
    Console.WriteLine("  First EUI64: …{0}", LastFourDigits(deviceId.Replace("-", string.Empty, StringComparison.Ordinal)));

    try
    {
        IReadOnlyList<SmartMeterTelemetryReading> readings = await client.SmartMeterTelemetry.GetTelemetryAsync(
            deviceId,
            cancellationToken);
        Console.WriteLine("  Telemetry readings: {0}", readings.Count);
        recorder.Pass("smart meter telemetry read");
    }
    catch (OctopusEnergyKrakenException ex)
    {
        TryRecordExpectedKrakenQuery(recorder, "smart meter telemetry read", ex);
    }
}

static async Task RunOctoplusSmokeAsync(
    OctopusEnergyClient client,
    SmokeRecorder recorder,
    string accountNumber,
    CancellationToken cancellationToken)
{
    Console.WriteLine();
    Console.WriteLine("Octoplus (GraphQL-backed, API key):");

    try
    {
        OctoplusAccountInfo info = await client.Octoplus.GetAccountInfoAsync(accountNumber, cancellationToken);
        Console.WriteLine(
            "  Enrolment: {0} (loyalty user: {1})",
            info.EnrollmentStatus,
            info.IsLoyaltyPointsUser);
        recorder.Pass("octoplus account info");
    }
    catch (OctopusEnergyKrakenException ex)
    {
        TryRecordExpectedKrakenQuery(recorder, "octoplus account info", ex);
    }

    try
    {
        LoyaltyPointsBalance balance = await client.Octoplus.GetLoyaltyPointsBalanceAsync(
            accountNumber,
            cancellationToken: cancellationToken);
        Console.WriteLine("  Points: {0}", balance.Points);
        recorder.Pass("octoplus points balance");
    }
    catch (OctopusEnergyKrakenException ex)
    {
        TryRecordExpectedKrakenQuery(recorder, "octoplus points balance", ex);
    }
}

static bool IsMeterReadingMutationsEnabled()
{
    return string.Equals(
        Environment.GetEnvironmentVariable(MeterReadingMutationsEnvironmentVariable),
        "1",
        StringComparison.Ordinal);
}

static async Task RunMeterReadingMutationsIfEnabledAsync(
    OctopusEnergyClient client,
    SmokeRecorder recorder,
    string mpan,
    string electricitySerial,
    string? mprn,
    string? gasSerial,
    CancellationToken cancellationToken)
{
    if (!IsMeterReadingMutationsEnabled())
    {
        recorder.Skip("meter readings", MeterReadingMutationsSmokeSkipDetail);
        return;
    }

    await RunElectricityMeterReadingsSmokeAsync(
        client,
        recorder,
        mpan,
        electricitySerial,
        cancellationToken);
}

static bool TryRecordExpectedKrakenQuery(
    SmokeRecorder recorder,
    string section,
    OctopusEnergyKrakenException exception)
{
    string? code = exception.KrakenErrorCode;
    if (code is "KT-CT-1111")
    {
        Console.WriteLine("  Kraken response ({0}); expected on this account.", code);
        recorder.Pass(section);
        return true;
    }

    recorder.Fail(section, code ?? exception.Message);
    return false;
}

static bool TryRecordExpectedKrakenMutation(
    SmokeRecorder recorder,
    string section,
    OctopusEnergyKrakenException exception)
{
    string? code = exception.KrakenErrorCode;
    if (code is "KT-CT-1113" or "KT-CT-4177")
    {
        recorder.Fail(section, code);
        return false;
    }

    if (code is not null &&
        (code.StartsWith("KT-GB-", StringComparison.Ordinal) ||
         code.StartsWith("KT-CT-", StringComparison.Ordinal)))
    {
        Console.WriteLine("  Kraken response ({0}); mutation path responded.", code);
        recorder.Pass(section);
        return true;
    }

    recorder.Fail(section, code ?? exception.Message);
    return false;
}

static async Task RunElectricityMeterReadingsSmokeAsync(
    OctopusEnergyClient client,
    SmokeRecorder recorder,
    string mpan,
    string serialNumber,
    CancellationToken cancellationToken)
{
    Console.WriteLine();
    Console.WriteLine(
        "Electricity meter readings (GraphQL-backed, API key; historic probe  -  Kraken may persist if the mutation succeeds):");

    ElectricityMeterReadingCreate request = new()
    {
        Mpan = mpan,
        SerialNumber = serialNumber,
        ReadAt = new DateTimeOffset(2020, 1, 1, 0, 0, 0, TimeSpan.Zero),
        Readings = [new ElectricityRegisterReading { Reading = 1 }],
    };

    try
    {
        ElectricityMeterReadingResult result = await client.MeterReadings.CreateElectricityAsync(
            request,
            cancellationToken);

        if (result.ReadingErrors.Count > 0)
        {
            Console.WriteLine(
                "  Field validation errors returned ({0}); mutation path responded.",
                result.ReadingErrors.Count);
        }
        else
        {
            Console.WriteLine(
                "  Mutation completed without field validation errors (Kraken may have stored the probe reading).");
        }

        recorder.Pass("meter readings");
    }
    catch (OctopusEnergyKrakenException ex)
    {
        TryRecordExpectedKrakenMutation(recorder, "meter readings", ex);
    }
}

static async Task RunGasMeterReadingsSmokeAsync(
    OctopusEnergyClient client,
    SmokeRecorder recorder,
    string mprn,
    string serialNumber,
    CancellationToken cancellationToken)
{
    Console.WriteLine();
    Console.WriteLine(
        "Gas meter readings (GraphQL-backed, API key; historic probe  -  Kraken may persist if the mutation succeeds):");

    GasMeterReadingCreate request = new()
    {
        Mprn = mprn,
        SerialNumber = serialNumber,
        ReadAt = new DateTimeOffset(2020, 1, 1, 0, 0, 0, TimeSpan.Zero),
        Reading = 1,
    };

    try
    {
        GasMeterReadingResult result = await client.MeterReadings.CreateGasAsync(
            request,
            cancellationToken);

        if (result.ReadingErrors.Count > 0)
        {
            Console.WriteLine(
                "  Field validation errors returned ({0}); mutation path responded.",
                result.ReadingErrors.Count);
        }
        else
        {
            Console.WriteLine(
                "  Mutation completed without field validation errors (Kraken may have stored the probe reading).");
        }

        recorder.Pass("gas meter readings");
    }
    catch (OctopusEnergyKrakenException ex)
    {
        TryRecordExpectedKrakenMutation(recorder, "gas meter readings", ex);
    }
}

static async Task RunReadingConsentSmokeAsync(
    OctopusEnergyClient client,
    SmokeRecorder recorder,
    string mpan,
    CancellationToken cancellationToken)
{
    Console.WriteLine();
    Console.WriteLine("Reading consent granularity (GraphQL-backed, API key):");

    try
    {
        ReadingConsentGranularity consent = await client.MeterReadings.GetReadingConsentGranularityAsync(
            mpan,
            cancellationToken);

        if (string.IsNullOrWhiteSpace(consent.GranularityValue))
        {
            Console.WriteLine("  Query succeeded without a granularity value.");
        }
        else
        {
            Console.WriteLine("  Query returned a granularity value.");
        }

        recorder.Pass("reading consent granularity");
    }
    catch (OctopusEnergyKrakenException ex)
    {
        TryRecordExpectedKrakenQuery(recorder, "reading consent granularity", ex);
    }
}

static async Task<ProductDetail> RunProductsSmokeAsync(
    SmokeRecorder recorder,
    CancellationToken cancellationToken)
{
    Console.WriteLine("=== Public catalogue (no API key) ===");
    Console.WriteLine();
    Console.WriteLine(
        "Products are public. This section uses {0}().",
        nameof(OctopusEnergyClient));
    Console.WriteLine();

    using OctopusEnergyClient publicClient = new();
    string productCode = await RunProductsListAsync(
        publicClient,
        MaxProductsToList,
        cancellationToken);

    ProductDetail detail = await publicClient.Products.GetAsync(productCode, cancellationToken: cancellationToken);
    WriteProductDetail(detail);
    recorder.Pass("public catalogue");
    return detail;
}

static async Task RunTariffRatesSmokeAsync(
    SmokeRecorder recorder,
    ProductDetail detail,
    CancellationToken cancellationToken)
{
    Console.WriteLine("=== Tariff rates (no API key) ===");
    Console.WriteLine();

    string? tariffCodeValue = TryGetExampleTariffCode(detail);
    if (tariffCodeValue is null)
    {
        const string reason = "No single-register electricity tariff was returned on the product detail.";
        Console.WriteLine("Skipped: {0}", reason);
        recorder.Skip("tariff rates - standing charge", reason);
        recorder.Skip("tariff rates - standard unit rate", reason);
        return;
    }

    TariffCode tariffCode = TariffCode.Parse(tariffCodeValue);
    using OctopusEnergyClient client = new();

    TariffChargeListRequest request = new() { PageSize = TariffRatesPageSize };

    TariffCharge? standingCharge = await ReadFirstAsync(
        client.TariffRates.ListStandingChargesAsync(tariffCode, request, cancellationToken));

    if (standingCharge is null)
    {
        Console.WriteLine("Standing charges: none returned for {0}.", tariffCodeValue);
    }
    else
    {
        Console.WriteLine(
            "Standing charge ({0}): {1} p/day inc VAT from {2:u}{3}",
            tariffCodeValue,
            standingCharge.ValueIncVat,
            standingCharge.ValidFrom,
            FormatValidToSuffix(standingCharge.ValidTo));
    }

    recorder.Pass("tariff rates - standing charge");

    TariffCharge? unitRate = await ReadFirstAsync(
        client.TariffRates.ListStandardUnitRatesAsync(tariffCode, request, cancellationToken));

    if (unitRate is null)
    {
        Console.WriteLine("Standard unit rates: none returned for {0}.", tariffCodeValue);
    }
    else
    {
        Console.WriteLine(
            "Standard unit rate ({0}): {1} p/kWh inc VAT from {2:u}{3}",
            tariffCodeValue,
            unitRate.ValueIncVat,
            unitRate.ValidFrom,
            FormatValidToSuffix(unitRate.ValidTo));
    }

    recorder.Pass("tariff rates - standard unit rate");
}

static async Task RunIndustrySmokeAsync(
    SmokeRecorder recorder,
    string postcode,
    string? mpanOverride,
    string? accountMpan,
    CancellationToken cancellationToken)
{
    Console.WriteLine("=== Industry lookups (no API key) ===");
    Console.WriteLine();

    using OctopusEnergyClient client = new();

    Console.WriteLine("Grid supply points for postcode {0}:", postcode);
    GridSupplyPointLookup gspLookup = await ReadFirstAsync(
        client.Industry.ListGridSupplyPointsByPostcodeAsync(postcode, cancellationToken))
        ?? throw new OctopusEnergyException($"No grid supply points returned for postcode {postcode}.");

    Console.WriteLine(
        "  GSP {0}{1}",
        gspLookup.GridSupplyPoint,
        string.IsNullOrWhiteSpace(gspLookup.Mpan) ? string.Empty : $" (example MPAN {gspLookup.Mpan})");

    recorder.Pass("industry lookups - GSP by postcode");

    string? mpan = !string.IsNullOrWhiteSpace(mpanOverride)
        ? mpanOverride
        : !string.IsNullOrWhiteSpace(accountMpan)
            ? accountMpan
            : string.IsNullOrWhiteSpace(gspLookup.Mpan) ? null : gspLookup.Mpan;

    if (mpan is null)
    {
        string reason =
            $"Set {MpanEnvironmentVariable} or fetch account detail with {AccountNumberEnvironmentVariable}.";
        Console.WriteLine();
        Console.WriteLine(
            "Electricity meter point lookup (skipped): set {0} or fetch account detail with {1} to exercise {2}.",
            MpanEnvironmentVariable,
            AccountNumberEnvironmentVariable,
            nameof(client.Industry.GetElectricityMeterPointAsync));
        recorder.Skip("industry lookups - electricity meter point", reason);
        return;
    }

    Console.WriteLine();
    Console.WriteLine("Electricity meter point for MPAN ending …{0}:", LastFourDigits(mpan));

    ElectricityMeterPointLookup meterPoint = await client.Industry.GetElectricityMeterPointAsync(
        mpan,
        cancellationToken);

    Console.WriteLine(
        "  GSP {0}, profile class {1}",
        meterPoint.GridSupplyPoint,
        meterPoint.ProfileClass);

    recorder.Pass("industry lookups - electricity meter point");
}

static async Task RunElectricityConsumptionSmokeAsync(
    OctopusEnergyClient client,
    string mpan,
    string meterSerialNumber,
    CancellationToken cancellationToken)
{
    Console.WriteLine();
    Console.WriteLine(
        "Electricity consumption (MPAN ending …{0}, meter {1}):",
        LastFourDigits(mpan),
        meterSerialNumber);

    ConsumptionListRequest request = new()
    {
        PeriodFrom = DateTimeOffset.UtcNow.AddDays(-7),
        PeriodTo = DateTimeOffset.UtcNow,
        PageSize = ConsumptionPageSize,
        OrderBy = ConsumptionOrderBy.PeriodDescending,
    };

    ConsumptionInterval? interval = await ReadFirstAsync(
        client.Consumption.ListElectricityAsync(mpan, meterSerialNumber, request, cancellationToken));

    if (interval is null)
    {
        Console.WriteLine("  No intervals returned (non-smart meters may be empty).");
        return;
    }

    Console.WriteLine(
        "  Latest interval: {0} kWh from {1:u} to {2:u}",
        interval.Consumption,
        interval.IntervalStart,
        interval.IntervalEnd);
}

static async Task RunGasConsumptionSmokeAsync(
    OctopusEnergyClient client,
    string mprn,
    string meterSerialNumber,
    CancellationToken cancellationToken)
{
    Console.WriteLine();
    Console.WriteLine(
        "Gas consumption (MPRN ending …{0}, meter {1}):",
        LastFourDigits(mprn),
        meterSerialNumber);

    ConsumptionListRequest request = new()
    {
        PeriodFrom = DateTimeOffset.UtcNow.AddDays(-7),
        PeriodTo = DateTimeOffset.UtcNow,
        PageSize = ConsumptionPageSize,
        OrderBy = ConsumptionOrderBy.PeriodDescending,
    };

    ConsumptionInterval? interval = await ReadFirstAsync(
        client.Consumption.ListGasAsync(mprn, meterSerialNumber, request, cancellationToken));

    if (interval is null)
    {
        Console.WriteLine("  No intervals returned (non-smart meters may be empty).");
        return;
    }

    string units = string.IsNullOrWhiteSpace(interval.ConsumptionUnits) ? "units" : interval.ConsumptionUnits;
    Console.WriteLine(
        "  Latest interval: {0} {1} from {2:u} to {3:u}",
        interval.Consumption,
        units,
        interval.IntervalStart,
        interval.IntervalEnd);
}

static async Task<string> RunProductsListAsync(
    OctopusEnergyClient client,
    int maxProducts,
    CancellationToken cancellationToken)
{
    Console.WriteLine("Listing products (first {0}):", maxProducts);
    Console.WriteLine();

    List<Product> products = new();
    await foreach (Product product in client.Products.ListAsync(cancellationToken: cancellationToken))
    {
        products.Add(product);
        Console.WriteLine(
            "{0}: {1} ({2})",
            product.Code,
            product.DisplayName,
            product.Brand);

        if (products.Count >= maxProducts)
        {
            break;
        }
    }

    if (products.Count == 0)
    {
        throw new OctopusEnergyException("No products returned from the catalogue.");
    }

    return products[0].Code;
}

static bool TryResolveImportElectricityMpan(Account account, out string? mpan)
{
    mpan = null;

    foreach (AccountProperty property in account.Properties)
    {
        foreach (ElectricityMeterPoint meterPoint in property.ElectricityMeterPoints)
        {
            if (meterPoint.IsExport == true || string.IsNullOrWhiteSpace(meterPoint.Mpan))
            {
                continue;
            }

            mpan = meterPoint.Mpan;
            return true;
        }
    }

    return false;
}

static bool TryResolveElectricityConsumptionTarget(
    Account? account,
    string? mpanOverride,
    string? meterSerialOverride,
    out string? mpan,
    out string? meterSerialNumber)
{
    mpan = null;
    meterSerialNumber = null;

    if (!string.IsNullOrWhiteSpace(mpanOverride) && !string.IsNullOrWhiteSpace(meterSerialOverride))
    {
        mpan = mpanOverride;
        meterSerialNumber = meterSerialOverride;
        return true;
    }

    if (account is null)
    {
        return false;
    }

    foreach (AccountProperty property in account.Properties)
    {
        foreach (ElectricityMeterPoint meterPoint in property.ElectricityMeterPoints)
        {
            if (meterPoint.IsExport == true || string.IsNullOrWhiteSpace(meterPoint.Mpan))
            {
                continue;
            }

            ElectricityMeter? meter = meterPoint.Meters.FirstOrDefault(
                candidate => !string.IsNullOrWhiteSpace(candidate.SerialNumber));

            if (meter is null)
            {
                continue;
            }

            mpan = meterPoint.Mpan;
            meterSerialNumber = !string.IsNullOrWhiteSpace(meterSerialOverride)
                ? meterSerialOverride
                : meter.SerialNumber;
            return true;
        }
    }

    return false;
}

static bool TryResolveGasConsumptionTarget(
    Account? account,
    string? mprnOverride,
    string? meterSerialOverride,
    out string? mprn,
    out string? meterSerialNumber)
{
    mprn = null;
    meterSerialNumber = null;

    if (!string.IsNullOrWhiteSpace(mprnOverride) && !string.IsNullOrWhiteSpace(meterSerialOverride))
    {
        mprn = mprnOverride;
        meterSerialNumber = meterSerialOverride;
        return true;
    }

    if (account is null)
    {
        return false;
    }

    foreach (AccountProperty property in account.Properties)
    {
        foreach (GasMeterPoint meterPoint in property.GasMeterPoints)
        {
            if (string.IsNullOrWhiteSpace(meterPoint.Mprn))
            {
                continue;
            }

            GasMeter? meter = meterPoint.Meters.FirstOrDefault(
                candidate => !string.IsNullOrWhiteSpace(candidate.SerialNumber));

            if (meter is null)
            {
                continue;
            }

            mprn = meterPoint.Mprn;
            meterSerialNumber = !string.IsNullOrWhiteSpace(meterSerialOverride)
                ? meterSerialOverride
                : meter.SerialNumber;
            return true;
        }
    }

    return false;
}

static string? TryGetExampleTariffCode(ProductDetail detail)
{
    if (detail.SingleRegisterElectricityTariffs.TryGetValue(
            GridSupplyPoint.C,
            out ProductPaymentMethodTariffs? londonTariffs) &&
        londonTariffs.DirectDebitMonthly is ProductTariff londonDirectDebit)
    {
        return londonDirectDebit.Code;
    }

    foreach (ProductPaymentMethodTariffs tariffs in detail.SingleRegisterElectricityTariffs.Values)
    {
        if (tariffs.DirectDebitMonthly is ProductTariff tariff)
        {
            return tariff.Code;
        }
    }

    return null;
}

static async Task<T?> ReadFirstAsync<T>(IAsyncEnumerable<T> sequence)
{
    await foreach (T item in sequence)
    {
        return item;
    }

    return default;
}

static void WriteOptionalApiKeyHelp()
{
    Console.WriteLine(
        "Set {0} to exercise account detail and consumption.",
        ApiKeyEnvironmentVariable);
    Console.WriteLine(
        "Set {0} as well to fetch account detail and derive meter identifiers.",
        AccountNumberEnvironmentVariable);
    Console.WriteLine(
        "Optional overrides: {0}, {1}, {2}, {3}, {4}.",
        PostcodeEnvironmentVariable,
        MpanEnvironmentVariable,
        ElectricityMeterSerialEnvironmentVariable,
        MprnEnvironmentVariable,
        GasMeterSerialEnvironmentVariable);
    Console.WriteLine();
    Console.WriteLine("Create a key:");
    Console.WriteLine("  https://octopus.energy/dashboard/new/accounts/personal-details/api-access");
    Console.WriteLine();
    Console.WriteLine("Bash:");
    Console.WriteLine("  export {0}=\"your-key-here\"", ApiKeyEnvironmentVariable);
    Console.WriteLine("  export {0}=\"A-12345678\"", AccountNumberEnvironmentVariable);
    Console.WriteLine("  dotnet run --project samples/ProductsConsole");
    Console.WriteLine();
    Console.WriteLine("PowerShell:");
    Console.WriteLine("  $env:{0} = \"your-key-here\"", ApiKeyEnvironmentVariable);
    Console.WriteLine("  $env:{0} = \"A-12345678\"", AccountNumberEnvironmentVariable);
    Console.WriteLine("  dotnet run --project samples/ProductsConsole");
}

static void WriteOptionalAccountNumberHelp()
{
    Console.WriteLine(
        "Your account number is on your bill or in the Octopus dashboard (format A-XXXXXXXX).");
    Console.WriteLine();
    Console.WriteLine("Bash:");
    Console.WriteLine("  export {0}=\"A-12345678\"", AccountNumberEnvironmentVariable);
    Console.WriteLine();
    Console.WriteLine("PowerShell:");
    Console.WriteLine("  $env:{0} = \"A-12345678\"", AccountNumberEnvironmentVariable);
}

static void WriteConsumptionSkipped(string fuel, string reason)
{
    Console.WriteLine();
    Console.WriteLine("{0} consumption (skipped): {1}", Capitalize(fuel), reason);
}

static void WriteAccountBillingSkipped(string reason)
{
    Console.WriteLine();
    Console.WriteLine("Account billing (skipped): {0}", reason);
}

static void WriteDevicesAndTelemetrySkipped(string reason)
{
    Console.WriteLine();
    Console.WriteLine("SmartFlex devices and smart meter telemetry (skipped): {0}", reason);
}

static void WriteAccountSummary(Account account)
{
    int propertyCount = account.Properties.Count;
    int electricityPointCount = account.Properties.Sum(
        property => property.ElectricityMeterPoints.Count);
    int gasPointCount = account.Properties.Sum(
        property => property.GasMeterPoints.Count);

    Console.WriteLine("Account number: {0}", account.Number);
    Console.WriteLine("Properties: {0}", propertyCount);
    Console.WriteLine("Electricity meter points: {0}", electricityPointCount);
    Console.WriteLine("Gas meter points: {0}", gasPointCount);
}

static void WriteProductDetail(ProductDetail detail)
{
    Console.WriteLine();
    Console.WriteLine("Product detail for {0}:", detail.Code);
    Console.WriteLine();
    Console.WriteLine("Code: {0}", detail.Code);
    Console.WriteLine("Display name: {0}", detail.DisplayName);
    Console.WriteLine(
        "Tariffs active at: {0}",
        detail.TariffsActiveAt?.ToString("O") ?? "(not returned)");

    IReadOnlyDictionary<GridSupplyPoint, ProductPaymentMethodTariffs> tariffs =
        detail.SingleRegisterElectricityTariffs;

    if (tariffs.Count > 0)
    {
        Console.WriteLine("Single-register electricity GSP regions: {0}", tariffs.Count);
    }

    if (tariffs.TryGetValue(GridSupplyPoint.C, out ProductPaymentMethodTariffs? londonTariffs) &&
        londonTariffs.DirectDebitMonthly is ProductTariff londonDirectDebit)
    {
        Console.WriteLine("Example tariff (London, direct debit monthly): {0}", londonDirectDebit.Code);
    }
}

static void WriteSmokeFailure(string section, string message)
{
    Console.Error.WriteLine("Smoke check failed ({0}): {1}", section, message);
}

static string Capitalize(string value)
{
    if (string.IsNullOrEmpty(value))
    {
        return value;
    }

    return char.ToUpperInvariant(value[0]) + value[1..];
}

static string LastFourDigits(string value)
{
    return value.Length <= 4 ? value : value[^4..];
}

static string FormatValidToSuffix(DateTimeOffset? validTo)
{
    return validTo is null ? " (open-ended)" : $" to {validTo.Value:u}";
}

enum SmokeOutcome
{
    Pass,
    Skip,
    Fail,
}

readonly record struct SmokeCheck(string Name, SmokeOutcome Outcome, string? Detail);

sealed class SmokeRecorder
{
    private readonly List<SmokeCheck> _checks = new();

    public bool HasFailures => _checks.Exists(check => check.Outcome == SmokeOutcome.Fail);

    public void Pass(string name) => _checks.Add(new SmokeCheck(name, SmokeOutcome.Pass, null));

    public void Skip(string name, string? detail = null) =>
        _checks.Add(new SmokeCheck(name, SmokeOutcome.Skip, detail));

    public void Fail(string name, string? detail = null) =>
        _checks.Add(new SmokeCheck(name, SmokeOutcome.Fail, detail));

    public void WriteSummary()
    {
        Console.WriteLine("=== Smoke summary ===");
        Console.WriteLine();

        foreach (SmokeCheck check in _checks)
        {
            WriteSummaryLine(check);
        }

        int passed = _checks.Count(check => check.Outcome == SmokeOutcome.Pass);
        int skipped = _checks.Count(check => check.Outcome == SmokeOutcome.Skip);
        int failed = _checks.Count(check => check.Outcome == SmokeOutcome.Fail);

        Console.WriteLine();
        Console.WriteLine("Passed: {0}, Skipped: {1}, Failed: {2}", passed, skipped, failed);
        Console.WriteLine();
    }

    private static void WriteSummaryLine(SmokeCheck check)
    {
        string suffix = string.IsNullOrWhiteSpace(check.Detail) ? string.Empty : $" - {check.Detail}";

        switch (check.Outcome)
        {
            case SmokeOutcome.Pass:
                WriteSummarySymbol("✓", ConsoleColor.Green);
                Console.WriteLine(" {0}", check.Name);
                break;
            case SmokeOutcome.Skip:
                WriteSummarySymbol("-", ConsoleColor.Yellow);
                Console.WriteLine(" {0}{1}", check.Name, suffix);
                break;
            case SmokeOutcome.Fail:
                WriteSummarySymbol("✗", ConsoleColor.Red);
                Console.WriteLine(" {0}{1}", check.Name, suffix);
                break;
        }
    }

    private static void WriteSummarySymbol(string symbol, ConsoleColor colour)
    {
        Console.Write("  ");

        if (ConsoleColorSupport.IsEnabled)
        {
            Console.ForegroundColor = colour;
            Console.Write(symbol);
            Console.ResetColor();
        }
        else
        {
            Console.Write(symbol);
        }
    }
}

static class ConsoleColorSupport
{
    private static readonly Lazy<bool> Enabled = new(Detect);

    public static bool IsEnabled => Enabled.Value;

    private static bool Detect()
    {
        if (Console.IsOutputRedirected)
        {
            return false;
        }

        string? noColor = Environment.GetEnvironmentVariable("NO_COLOR");
        return string.IsNullOrEmpty(noColor);
    }
}
