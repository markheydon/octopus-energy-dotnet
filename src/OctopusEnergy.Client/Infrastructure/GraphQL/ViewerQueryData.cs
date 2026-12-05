using System.Text.Json.Serialization;

namespace OctopusEnergy.Client.Infrastructure.GraphQL;

internal sealed class ViewerQueryData
{
    [JsonPropertyName("viewer")]
    public ViewerWire? Viewer { get; init; }
}

internal sealed class ViewerPortfolioAccountsQueryData
{
    [JsonPropertyName("viewer")]
    public ViewerPortfolioAccountsViewerWire? Viewer { get; init; }
}

internal sealed class ViewerPortfolioAccountsViewerWire
{
    [JsonPropertyName("portfolios")]
    public RelayConnectionWire<ViewerPortfolioNodeWire>? Portfolios { get; init; }
}

internal sealed class ViewerWire
{
    [JsonPropertyName("id")]
    public string? Id { get; init; }

    [JsonPropertyName("accounts")]
    public IReadOnlyList<ViewerAccountWire>? Accounts { get; init; }

    [JsonPropertyName("portfolios")]
    public RelayConnectionWire<ViewerPortfolioNodeWire>? Portfolios { get; init; }
}

internal sealed class ViewerPortfolioNodeWire
{
    [JsonPropertyName("accounts")]
    public RelayConnectionWire<ViewerAccountWire>? Accounts { get; init; }
}

internal sealed class ViewerAccountWire
{
    [JsonPropertyName("number")]
    public string? Number { get; init; }
}

internal sealed class ViewerQueryVariables
{
    [JsonPropertyName("first")]
    public required int First { get; init; }

    [JsonPropertyName("portfoliosAfter")]
    public string? PortfoliosAfter { get; init; }
}

internal sealed class ViewerPortfolioAccountsQueryVariables
{
    [JsonPropertyName("first")]
    public required int First { get; init; }

    [JsonPropertyName("portfoliosAfter")]
    public string? PortfoliosAfter { get; init; }

    [JsonPropertyName("accountsAfter")]
    public string? AccountsAfter { get; init; }
}
