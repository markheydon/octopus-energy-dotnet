using System.Net;

namespace OctopusEnergy.Client.Tests.TestSupport;

public sealed class LiveApiContractExceptionGateTests
{
    [Fact]
    public void IsHardContractFailure_WhenViewerPortfoliosValidation_ReturnsTrue()
    {
        var exception = new OctopusEnergyApiException(
            HttpStatusCode.BadRequest,
            "Cannot query field 'accounts' on type 'PortfolioConnectionTypeConnection'.");

        Assert.True(LiveApiContractExceptionGate.IsHardContractFailure(exception));
    }

    [Fact]
    public void IsHardContractFailure_WhenKrakenUnentitled_ReturnsFalse()
    {
        var exception = new OctopusEnergyKrakenException(
            LiveApiContractExceptionGate.UnentitledKrakenCode,
            "Not entitled.");

        Assert.False(LiveApiContractExceptionGate.IsHardContractFailure(exception));
    }

    [Fact]
    public void IsHardContractFailure_WhenKrakenDisabledField_ReturnsTrue()
    {
        var exception = new OctopusEnergyKrakenException(
            LiveApiContractExceptionGate.DisabledFieldKrakenCode1113,
            "Field disabled.");

        Assert.True(LiveApiContractExceptionGate.IsHardContractFailure(exception));
    }

    [Fact]
    public void IsAcceptableUnentitled_WhenKtCt1111_ReturnsTrue()
    {
        var exception = new OctopusEnergyKrakenException(
            LiveApiContractExceptionGate.UnentitledKrakenCode,
            "Not entitled.");

        Assert.True(LiveApiContractExceptionGate.IsAcceptableUnentitled(exception));
    }
}
