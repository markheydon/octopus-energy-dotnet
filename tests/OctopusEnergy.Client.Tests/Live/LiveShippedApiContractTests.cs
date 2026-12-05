using OctopusEnergy.Client.Models.AccountBilling;
using OctopusEnergy.Client.Models.Accounts;
using OctopusEnergy.Client.Models.Consumption;
using OctopusEnergy.Client.Models.Devices;
using OctopusEnergy.Client.Models.Industry;
using OctopusEnergy.Client.Models.SmartMeterTelemetry;
using OctopusEnergy.Client.Tests.TestSupport;

namespace OctopusEnergy.Client.Tests.Live;

/// <summary>
/// Live contract checks for shipped customer SDK reads. Fails on GraphQL document validation
/// and other contract breaks; see <see cref="LiveApiContractExceptionGate"/>.
/// </summary>
public sealed class LiveShippedApiContractTests
{
    private const string AccountNumberEnvironmentVariable = "OCTOPUS_ENERGY_ACCOUNT_NUMBER";

    private const int RelayFirst = 1;

    private const int ConsumptionPageSize = 1;

    [Fact]
    public async Task ShippedCustomerReads_WhenLiveEnabled_MatchLiveApiContract()
    {
        LiveTestGate.SkipUnlessEnabled();

        string? apiKey = Environment.GetEnvironmentVariable(LiveTestGate.ApiKeyEnvironmentVariable);
        Assert.False(string.IsNullOrWhiteSpace(apiKey), $"Set {LiveTestGate.ApiKeyEnvironmentVariable}.");

        string? accountNumber = Environment.GetEnvironmentVariable(AccountNumberEnvironmentVariable);
        Assert.False(
            string.IsNullOrWhiteSpace(accountNumber),
            $"Set {AccountNumberEnvironmentVariable} for live contract tests.");

        accountNumber = accountNumber!.Trim();

        using OctopusEnergyClient client = new(apiKey!);

        await LiveApiContractTestSupport.RunShippedReadAsync(
            nameof(OctopusEnergyClient.Viewer) + ".GetViewerAsync",
            () => client.Viewer.GetViewerAsync(CancellationToken.None));

        await LiveApiContractTestSupport.RunShippedReadAsync(
            nameof(OctopusEnergyClient.RateLimits) + ".GetRateLimitInfoAsync",
            () => client.RateLimits.GetRateLimitInfoAsync(CancellationToken.None));

        Account account = await LoadAccountAsync(client, accountNumber);

        string? postcode = TryResolvePostcode(account);
        if (string.IsNullOrWhiteSpace(postcode))
        {
            Assert.Fail("Live contract account has no property postcode for industry GSP lookup.");
        }

        await LiveApiContractTestSupport.RunShippedReadAsync(
            nameof(OctopusEnergyClient.Industry) + ".ListGridSupplyPointsByPostcodeAsync",
            async () =>
            {
                await foreach (GridSupplyPointLookup _ in client.Industry.ListGridSupplyPointsByPostcodeAsync(
                                   postcode!,
                                   CancellationToken.None))
                {
                    break;
                }
            });

        await LiveApiContractTestSupport.RunShippedReadAsync(
            nameof(OctopusEnergyClient.AccountBilling) + ".ListBillsPageAsync",
            () => client.AccountBilling.ListBillsPageAsync(
                accountNumber,
                new AccountBillListRequest { First = RelayFirst, IncludeBillsWithoutPdf = true },
                CancellationToken.None));

        await LiveApiContractTestSupport.RunShippedReadAsync(
            nameof(OctopusEnergyClient.AccountBilling) + ".ListTransactionsPageAsync",
            () => client.AccountBilling.ListTransactionsPageAsync(
                accountNumber,
                new AccountTransactionListRequest { First = RelayFirst },
                CancellationToken.None));

        await LiveApiContractTestSupport.RunShippedReadAsync(
            nameof(OctopusEnergyClient.AccountBilling) + ".ListPaymentsPageAsync",
            () => client.AccountBilling.ListPaymentsPageAsync(
                accountNumber,
                new AccountPaymentListRequest { First = RelayFirst },
                CancellationToken.None));

        IReadOnlyList<SmartFlexDevice> devices = Array.Empty<SmartFlexDevice>();

        await LiveApiContractTestSupport.RunShippedReadAsync(
            nameof(OctopusEnergyClient.Devices) + ".ListDevicesAsync",
            async () =>
            {
                devices = await client.Devices.ListDevicesAsync(accountNumber, CancellationToken.None);
            });

        IReadOnlyList<SmartMeterDevice> smartDevices = Array.Empty<SmartMeterDevice>();

        await LiveApiContractTestSupport.RunShippedReadAsync(
            nameof(OctopusEnergyClient.SmartMeterTelemetry) + ".ListSmartDevicesAsync",
            async () =>
            {
                smartDevices = await client.SmartMeterTelemetry.ListSmartDevicesAsync(
                    accountNumber,
                    CancellationToken.None);
            });

        if (!LiveContractAccountMeters.TryResolveImportElectricity(
                account,
                out string? mpan,
                out string? electricitySerial))
        {
            Assert.Fail(
                "Live contract probe account has no import electricity meter for meter-reading, industry, and consumption checks.");
        }

        await LiveApiContractTestSupport.RunShippedReadAsync(
            nameof(OctopusEnergyClient.MeterReadings) + ".GetReadingConsentGranularityAsync",
            () => client.MeterReadings.GetReadingConsentGranularityAsync(mpan!, CancellationToken.None));

        await LiveApiContractTestSupport.RunShippedReadAsync(
            nameof(OctopusEnergyClient.Industry) + ".GetElectricityMeterPointAsync",
            () => client.Industry.GetElectricityMeterPointAsync(mpan!, CancellationToken.None));

        await LiveApiContractTestSupport.RunShippedReadAsync(
            nameof(OctopusEnergyClient.Consumption) + ".ListElectricityAsync",
            async () =>
            {
                ConsumptionListRequest request = new()
                {
                    PeriodFrom = DateTimeOffset.UtcNow.AddDays(-7),
                    PeriodTo = DateTimeOffset.UtcNow,
                    PageSize = ConsumptionPageSize,
                    OrderBy = ConsumptionOrderBy.PeriodDescending,
                };

                await foreach (ConsumptionInterval _ in client.Consumption.ListElectricityAsync(
                                   mpan!,
                                   electricitySerial!,
                                   request,
                                   CancellationToken.None))
                {
                    break;
                }
            });

        if (LiveContractAccountMeters.TryResolveGas(account, out string? mprn, out string? gasSerial))
        {
            await LiveApiContractTestSupport.RunShippedReadAsync(
                nameof(OctopusEnergyClient.Consumption) + ".ListGasAsync",
                async () =>
                {
                    ConsumptionListRequest request = new()
                    {
                        PeriodFrom = DateTimeOffset.UtcNow.AddDays(-7),
                        PeriodTo = DateTimeOffset.UtcNow,
                        PageSize = ConsumptionPageSize,
                        OrderBy = ConsumptionOrderBy.PeriodDescending,
                    };

                    await foreach (ConsumptionInterval _ in client.Consumption.ListGasAsync(
                                       mprn!,
                                       gasSerial!,
                                       request,
                                       CancellationToken.None))
                    {
                        break;
                    }
                });
        }

        if (devices.Count > 0 && !string.IsNullOrWhiteSpace(devices[0].Id))
        {
            await LiveApiContractTestSupport.RunShippedReadAsync(
                nameof(OctopusEnergyClient.Devices) + ".ListFlexPlannedDispatchesAsync",
                () => client.Devices.ListFlexPlannedDispatchesAsync(devices[0].Id!, CancellationToken.None),
                allowUnentitledKraken1111: true);
        }

        if (smartDevices.Count > 0 && !string.IsNullOrWhiteSpace(smartDevices[0].DeviceId))
        {
            await LiveApiContractTestSupport.RunShippedReadAsync(
                nameof(OctopusEnergyClient.SmartMeterTelemetry) + ".GetTelemetryAsync",
                () => client.SmartMeterTelemetry.GetTelemetryAsync(
                    smartDevices[0].DeviceId,
                    CancellationToken.None),
                allowUnentitledKraken1111: true);
        }

        await LiveApiContractTestSupport.RunShippedReadAsync(
            nameof(OctopusEnergyClient.Octoplus) + ".GetAccountInfoAsync",
            () => client.Octoplus.GetAccountInfoAsync(accountNumber, CancellationToken.None),
            allowUnentitledKraken1111: true);

        await LiveApiContractTestSupport.RunShippedReadAsync(
            nameof(OctopusEnergyClient.Octoplus) + ".ListLoyaltyPointLedgersAsync",
            () => client.Octoplus.ListLoyaltyPointLedgersAsync(CancellationToken.None),
            allowUnentitledKraken1111: true);

        await LiveApiContractTestSupport.RunShippedReadAsync(
            nameof(OctopusEnergyClient.Octoplus) + ".GetLoyaltyPointsBalanceAsync",
            () => client.Octoplus.GetLoyaltyPointsBalanceAsync(accountNumber, cancellationToken: CancellationToken.None),
            allowUnentitledKraken1111: true);

        await LiveApiContractTestSupport.RunShippedReadAsync(
            nameof(OctopusEnergyClient.Octoplus) + ".GetWheelOfFortuneSpinsAsync",
            () => client.Octoplus.GetWheelOfFortuneSpinsAsync(accountNumber, CancellationToken.None),
            allowUnentitledKraken1111: true);
    }

    private static async Task<Account> LoadAccountAsync(OctopusEnergyClient client, string accountNumber)
    {
        Account? account = null;

        await LiveApiContractTestSupport.RunShippedReadAsync(
            nameof(OctopusEnergyClient.Accounts) + ".GetAsync",
            async () =>
            {
                account = await client.Accounts.GetAsync(accountNumber, CancellationToken.None);
            });

        return account ?? throw new InvalidOperationException("Account load succeeded but returned null.");
    }

    private static string? TryResolvePostcode(Account account)
    {
        foreach (AccountProperty property in account.Properties)
        {
            if (!string.IsNullOrWhiteSpace(property.Postcode))
            {
                return property.Postcode.Trim();
            }
        }

        return null;
    }
}
