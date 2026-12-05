namespace OctopusEnergy.Client.Tests.TestSupport;

/// <summary>
/// Classifies live API exceptions for shipped SDK contract checks. GraphQL document
/// validation (HTTP 400 without Kraken <c>errorCode</c>) must fail CI live tests.
/// </summary>
internal static class LiveApiContractExceptionGate
{
    internal const string UnentitledKrakenCode = "KT-CT-1111";

    internal const string DisabledFieldKrakenCode1113 = "KT-CT-1113";

    internal const string DisabledFieldKrakenCode4177 = "KT-CT-4177";

    internal static bool IsHardContractFailure(Exception exception)
    {
        return exception switch
        {
            OctopusEnergyParseException => true,
            OctopusEnergyKrakenException kraken => IsDisabledFieldKrakenFailure(kraken),
            OctopusEnergyApiException and not OctopusEnergyKrakenException => true,
            _ => false,
        };
    }

    internal static bool IsDisabledFieldKrakenFailure(OctopusEnergyKrakenException kraken)
    {
        string code = kraken.KrakenErrorCode;
        return code is DisabledFieldKrakenCode1113 or DisabledFieldKrakenCode4177;
    }

    internal static bool IsAcceptableUnentitled(OctopusEnergyKrakenException kraken)
    {
        return string.Equals(kraken.KrakenErrorCode, UnentitledKrakenCode, StringComparison.Ordinal);
    }
}
