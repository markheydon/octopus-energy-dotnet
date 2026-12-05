namespace OctopusEnergy.Client.Tests.TestSupport;

/// <summary>
/// Runs a shipped SDK call under live contract rules and fails the test on schema rejection.
/// </summary>
internal static class LiveApiContractTestSupport
{
    internal static async Task RunShippedReadAsync(
        string operationName,
        Func<Task> action,
        bool allowUnentitledKraken1111 = false)
    {
        try
        {
            await action().ConfigureAwait(false);
        }
        catch (OctopusEnergyKrakenException ex) when (allowUnentitledKraken1111
            && LiveApiContractExceptionGate.IsAcceptableUnentitled(ex))
        {
        }
        catch (Exception ex) when (LiveApiContractExceptionGate.IsHardContractFailure(ex))
        {
            Assert.Fail($"{operationName} failed the live API contract check: {ex.Message}");
        }
    }
}
