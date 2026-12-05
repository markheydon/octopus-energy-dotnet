namespace OctopusEnergy.Client.Infrastructure.GraphQL;

internal static class ViewerQueries
{
    /// <summary>
    /// Relay page size for viewer portfolio and nested account connections.
    /// Kept modest to stay under the Kraken complexity cap per request.
    /// </summary>
    internal const int PageSize = 5;

    internal const string GetViewer = """
        query Viewer($first: Int!, $portfoliosAfter: String) {
          viewer {
            id
            accounts {
              number
            }
            portfolios(first: $first, after: $portfoliosAfter) {
              pageInfo {
                hasNextPage
                endCursor
              }
              edges {
                cursor
                node {
                  accounts(first: $first) {
                    pageInfo {
                      hasNextPage
                      endCursor
                    }
                    edges {
                      node {
                        number
                      }
                    }
                  }
                }
              }
            }
          }
        }
        """;

    internal const string GetViewerPortfolioAccounts = """
        query ViewerPortfolioAccounts(
          $first: Int!
          $portfoliosAfter: String
          $accountsAfter: String
        ) {
          viewer {
            portfolios(first: 1, after: $portfoliosAfter) {
              edges {
                node {
                  accounts(first: $first, after: $accountsAfter) {
                    pageInfo {
                      hasNextPage
                      endCursor
                    }
                    edges {
                      node {
                        number
                      }
                    }
                  }
                }
              }
            }
          }
        }
        """;
}
