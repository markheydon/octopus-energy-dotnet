namespace OctopusEnergy.Client.Tests.TestSupport;

/// <summary>
/// Fails opt-in allow-list probe runs when shipped SDK GraphQL would be rejected by the live API.
/// </summary>
internal static class LiveApiAllowListProbeContract
{
    private static readonly HashSet<string> NonShippedOperations = new(StringComparer.Ordinal)
    {
        "partnerViewer",
        "leads",
        "savingSessions",
        "joinSavingSessionsEvent",
    };

    private static readonly HashSet<string> EntitlementGatedOperations = new(StringComparer.Ordinal)
    {
        "flexPlannedDispatches",
        "smartMeterTelemetry",
        "loyaltyPointsBalance",
        "loyaltyPointLedgers",
        "octoplusAccountInfo",
        "wheelOfFortuneSpins",
        "joinOctoplusCampaign",
        "redeemLoyaltyPointsForAccountCredit",
    };

    internal static void AssertResults(IReadOnlyList<GraphQlAllowListProbeResult> results)
    {
        GraphQlAllowListProbeResult? tokenRow = results.FirstOrDefault(result =>
            string.Equals(result.Operation, "obtainKrakenToken", StringComparison.Ordinal));

        if (tokenRow is { Outcome: GraphQlProbeOutcome.TokenObtainFailed })
        {
            Assert.Fail($"obtainKrakenToken failed: {tokenRow.Note}");
        }

        GraphQlAllowListProbeResult? viewer = results.FirstOrDefault(result =>
            string.Equals(result.Operation, "viewer", StringComparison.Ordinal));

        Assert.NotNull(viewer);
        Assert.Equal(
            GraphQlProbeOutcome.Success,
            viewer!.Outcome);

        foreach (GraphQlAllowListProbeResult result in results)
        {
            if (NonShippedOperations.Contains(result.Operation))
            {
                continue;
            }

            if (result.Outcome == GraphQlProbeOutcome.Skipped
                || result.Outcome == GraphQlProbeOutcome.Success)
            {
                continue;
            }

            if (result.Outcome == GraphQlProbeOutcome.HttpError)
            {
                Assert.Fail(
                    $"{result.Operation} probe returned HTTP or document validation failure: {result.Note}");
            }

            if (result.Outcome == GraphQlProbeOutcome.GraphQlError)
            {
                if (ContainsDisabledFieldCode(result.ErrorCodes))
                {
                    Assert.Fail(
                        $"{result.Operation} probe returned disabled-field Kraken code(s): " +
                        string.Join(", ", result.ErrorCodes));
                }

                if (EntitlementGatedOperations.Contains(result.Operation)
                    && IsOnlyUnentitledCode(result.ErrorCodes))
                {
                    continue;
                }

                if (IsShippedMutation(result.Operation))
                {
                    continue;
                }

                Assert.Fail(
                    $"{result.Operation} probe returned unexpected GraphQL error(s): " +
                    string.Join(", ", result.ErrorCodes));
            }

            if (result.Outcome == GraphQlProbeOutcome.TokenObtainFailed)
            {
                Assert.Fail(
                    $"Token obtain failed during probe ({result.Operation}): {result.Note}");
            }
        }
    }

    private static bool IsShippedMutation(string operation)
    {
        return operation is "createElectricityMeterReading"
            or "createGasMeterReading"
            or "initiateProductSwitch"
            or "joinOctoplusCampaign"
            or "redeemLoyaltyPointsForAccountCredit";
    }

    private static bool ContainsDisabledFieldCode(IReadOnlyList<string> codes)
    {
        return codes.Any(code =>
            code is LiveApiContractExceptionGate.DisabledFieldKrakenCode1113
                or LiveApiContractExceptionGate.DisabledFieldKrakenCode4177);
    }

    private static bool IsOnlyUnentitledCode(IReadOnlyList<string> codes)
    {
        return codes.Count > 0
            && codes.All(code =>
                string.Equals(code, LiveApiContractExceptionGate.UnentitledKrakenCode, StringComparison.Ordinal));
    }
}
