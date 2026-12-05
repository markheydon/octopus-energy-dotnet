using OctopusEnergy.Client.Models.Accounts;

namespace OctopusEnergy.Client.Tests.TestSupport;

/// <summary>
/// Resolves import electricity and gas meter identifiers from account detail for live contract tests.
/// </summary>
internal static class LiveContractAccountMeters
{
    internal static bool TryResolveImportElectricity(
        Account account,
        out string? mpan,
        out string? meterSerialNumber)
    {
        mpan = null;
        meterSerialNumber = null;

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
                meterSerialNumber = meter.SerialNumber;
                return true;
            }
        }

        return false;
    }

    internal static bool TryResolveGas(
        Account account,
        out string? mprn,
        out string? meterSerialNumber)
    {
        mprn = null;
        meterSerialNumber = null;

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
                meterSerialNumber = meter.SerialNumber;
                return true;
            }
        }

        return false;
    }
}
