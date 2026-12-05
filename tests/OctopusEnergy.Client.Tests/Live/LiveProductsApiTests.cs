using OctopusEnergy.Client;
using OctopusEnergy.Client.Models.Products;
using OctopusEnergy.Client.Tests.TestSupport;

namespace OctopusEnergy.Client.Tests.Live;

/// <summary>
/// Optional smoke tests against the live UK API. Skipped unless
/// <see cref="LiveTestGate.EnableEnvironmentVariable"/> is set.
/// </summary>
public sealed class LiveProductsApiTests
{
    private const int MaxProductsToScanForTariff = 5;

    private const int TariffRatesPageSize = 1;

    [Fact]
    public async Task ListAsync_WhenEnabled_ReturnsAtLeastOneProduct()
    {
        LiveTestGate.SkipUnlessEnabled();

        using OctopusEnergyClient client = new();
        Product? first = null;

        await foreach (Product product in client.Products.ListAsync(cancellationToken: CancellationToken.None))
        {
            first = product;
            break;
        }

        Assert.NotNull(first);
        Assert.False(string.IsNullOrWhiteSpace(first.Code));
    }

    [Fact]
    public async Task ProductDetailAndStandingCharges_WhenEnabled_MatchLiveApiContract()
    {
        LiveTestGate.SkipUnlessEnabled();

        using OctopusEnergyClient client = new();
        TariffCode? tariffCode = null;
        int scanned = 0;

        await LiveApiContractTestSupport.RunShippedReadAsync(
            nameof(OctopusEnergyClient.Products) + ".ListAsync (catalogue scan)",
            async () =>
            {
                await foreach (Product product in client.Products.ListAsync(cancellationToken: CancellationToken.None))
                {
                    if (scanned >= MaxProductsToScanForTariff)
                    {
                        break;
                    }

                    scanned++;

                    if (string.IsNullOrWhiteSpace(product.Code))
                    {
                        continue;
                    }

                    ProductDetail detail = await client.Products.GetAsync(
                        product.Code,
                        cancellationToken: CancellationToken.None);

                    if (TryFindParseableTariffCode(detail, out TariffCode parsed))
                    {
                        tariffCode = parsed;
                        break;
                    }
                }
            });

        if (tariffCode is null)
        {
            Assert.Fail(
                $"No parseable tariff code found after scanning up to {MaxProductsToScanForTariff} live catalogue products.");
        }

        bool readOneCharge = false;

        await LiveApiContractTestSupport.RunShippedReadAsync(
            nameof(OctopusEnergyClient.TariffRates) + ".ListStandingChargesAsync",
            async () =>
            {
                await foreach (TariffCharge _ in client.TariffRates.ListStandingChargesAsync(
                                     tariffCode.Value,
                                     new TariffChargeListRequest { PageSize = TariffRatesPageSize },
                                     CancellationToken.None))
                {
                    readOneCharge = true;
                    break;
                }
            });

        Assert.True(readOneCharge, "Expected at least one standing charge for the resolved live tariff.");
    }

    private static bool TryFindParseableTariffCode(ProductDetail detail, out TariffCode tariffCode)
    {
        foreach (ProductTariff? tariff in EnumerateCatalogueTariffs(detail))
        {
            if (tariff?.ParsedTariffCode is { } parsed)
            {
                tariffCode = parsed;
                return true;
            }
        }

        tariffCode = default;
        return false;
    }

    private static IEnumerable<ProductTariff?> EnumerateCatalogueTariffs(ProductDetail detail)
    {
        foreach (IReadOnlyDictionary<GridSupplyPoint, ProductPaymentMethodTariffs> byRegion in new[]
                 {
                     detail.SingleRegisterElectricityTariffs,
                     detail.DualRegisterElectricityTariffs,
                     detail.SingleRegisterGasTariffs,
                 })
        {
            foreach (ProductPaymentMethodTariffs paymentMethodTariffs in byRegion.Values)
            {
                yield return paymentMethodTariffs.DirectDebitMonthly;
                yield return paymentMethodTariffs.DirectDebitQuarterly;
                yield return paymentMethodTariffs.NonDirectDebit;
            }
        }
    }
}
