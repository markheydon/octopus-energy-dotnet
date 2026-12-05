using OctopusEnergy.Client.Infrastructure.GraphQL;
using OctopusEnergy.Client.Models.Viewer;

namespace OctopusEnergy.Client.Services.Viewer;

/// <summary>
/// GraphQL viewer discovery for the authenticated dashboard API key.
/// </summary>
public sealed class ViewerService : IViewerService
{
    private readonly GraphQlClient? _graphQl;

    internal ViewerService(GraphQlClient? graphQl)
    {
        _graphQl = graphQl;
    }

    /// <inheritdoc />
    public async Task<ViewerDetail> GetViewerAsync(CancellationToken cancellationToken = default)
    {
        if (_graphQl is null)
        {
            throw new OctopusEnergyRequestException(
                "A dashboard API key is required to query the viewer.");
        }

        GraphQlRelayLimits.ValidateFirst(ViewerQueries.PageSize);

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var numbers = new List<string>();
        string? viewerId = null;
        string? portfoliosAfter = null;
        bool collectDirectAccounts = true;

        while (true)
        {
            ViewerQueryData data = await _graphQl.ExecuteAsync<ViewerQueryData, ViewerQueryVariables>(
                ViewerQueries.GetViewer,
                new ViewerQueryVariables
                {
                    First = ViewerQueries.PageSize,
                    PortfoliosAfter = portfoliosAfter,
                },
                cancellationToken).ConfigureAwait(false);

            ViewerWire? wire = data.Viewer
                ?? throw new OctopusEnergyParseException("The viewer query returned no data.");

            if (collectDirectAccounts)
            {
                viewerId = wire.Id;
                CollectDirectAccountNumbers(wire, seen, numbers);
                collectDirectAccounts = false;
            }

            RelayConnectionWire<ViewerPortfolioNodeWire>? portfolios = wire.Portfolios;
            IReadOnlyList<RelayEdgeWire<ViewerPortfolioNodeWire>>? edges = portfolios?.Edges;
            if (edges is null or { Count: 0 })
            {
                if (portfolios?.PageInfo is { HasNextPage: true })
                {
                    portfoliosAfter = portfolios.PageInfo.EndCursor
                        ?? throw new OctopusEnergyParseException(
                            "The viewer portfolios connection reported another page but returned no end cursor.");
                    continue;
                }

                break;
            }

            string? portfolioEdgeAnchor = portfoliosAfter;

            foreach (RelayEdgeWire<ViewerPortfolioNodeWire> edge in edges)
            {
                await CollectPortfolioEdgeAccountsAsync(
                    _graphQl,
                    edge,
                    portfolioEdgeAnchor,
                    seen,
                    numbers,
                    cancellationToken).ConfigureAwait(false);

                portfolioEdgeAnchor = edge.Cursor
                    ?? throw new OctopusEnergyParseException(
                        "The viewer portfolios connection returned an edge without a cursor.");
            }

            RelayPageInfoWire? pageInfo = portfolios!.PageInfo;
            if (pageInfo is not { HasNextPage: true })
            {
                break;
            }

            portfoliosAfter = pageInfo.EndCursor
                ?? throw new OctopusEnergyParseException(
                    "The viewer portfolios connection reported another page but returned no end cursor.");
        }

        return new ViewerDetail
        {
            Id = viewerId,
            AccountNumbers = numbers,
        };
    }

    private static void CollectDirectAccountNumbers(
        ViewerWire wire,
        HashSet<string> seen,
        List<string> numbers)
    {
        if (wire.Accounts is null)
        {
            return;
        }

        foreach (ViewerAccountWire account in wire.Accounts)
        {
            AddAccountNumber(account.Number, seen, numbers);
        }
    }

    private static async Task CollectPortfolioEdgeAccountsAsync(
        GraphQlClient graphQl,
        RelayEdgeWire<ViewerPortfolioNodeWire> edge,
        string? portfolioEdgeAnchor,
        HashSet<string> seen,
        List<string> numbers,
        CancellationToken cancellationToken)
    {
        RelayConnectionWire<ViewerAccountWire>? accounts = edge.Node?.Accounts;
        if (accounts is null)
        {
            return;
        }

        AppendAccountConnectionPage(accounts, seen, numbers);

        while (accounts.PageInfo is { HasNextPage: true })
        {
            string? accountsAfter = accounts.PageInfo.EndCursor
                ?? throw new OctopusEnergyParseException(
                    "A portfolio accounts connection reported another page but returned no end cursor.");

            ViewerPortfolioAccountsQueryData data = await graphQl
                .ExecuteAsync<ViewerPortfolioAccountsQueryData, ViewerPortfolioAccountsQueryVariables>(
                    ViewerQueries.GetViewerPortfolioAccounts,
                    new ViewerPortfolioAccountsQueryVariables
                    {
                        First = ViewerQueries.PageSize,
                        PortfoliosAfter = portfolioEdgeAnchor,
                        AccountsAfter = accountsAfter,
                    },
                    cancellationToken).ConfigureAwait(false);

            RelayConnectionWire<ViewerPortfolioNodeWire>? followPortfolios = data.Viewer?.Portfolios;
            IReadOnlyList<RelayEdgeWire<ViewerPortfolioNodeWire>>? followEdges = followPortfolios?.Edges;
            RelayEdgeWire<ViewerPortfolioNodeWire>? followEdge = followEdges is { Count: > 0 } list
                ? list[0]
                : null;
            accounts = followEdge?.Node?.Accounts
                ?? throw new OctopusEnergyParseException(
                    "The portfolio accounts follow-up query returned no accounts connection.");

            AppendAccountConnectionPage(accounts, seen, numbers);
        }
    }

    private static void AppendAccountConnectionPage(
        RelayConnectionWire<ViewerAccountWire> accounts,
        HashSet<string> seen,
        List<string> numbers)
    {
        if (accounts.Edges is null)
        {
            return;
        }

        foreach (RelayEdgeWire<ViewerAccountWire> accountEdge in accounts.Edges)
        {
            AddAccountNumber(accountEdge.Node?.Number, seen, numbers);
        }
    }

    private static void AddAccountNumber(string? number, HashSet<string> seen, List<string> numbers)
    {
        if (string.IsNullOrWhiteSpace(number))
        {
            return;
        }

        if (seen.Add(number))
        {
            numbers.Add(number);
        }
    }
}
