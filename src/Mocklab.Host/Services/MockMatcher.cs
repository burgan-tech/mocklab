using Microsoft.EntityFrameworkCore;
using Mocklab.Host.Data;
using Mocklab.Host.Models;

namespace Mocklab.Host.Services;

/// <inheritdoc />
public class MockMatcher(MocklabDbContext dbContext) : IMockMatcher
{
    private readonly MocklabDbContext _dbContext = dbContext;

    public async Task<MockResponse?> FindAsync(string method, string path, string queryString, string? requestBody)
    {
        var query = _dbContext.MockResponses
            .Include(m => m.Responses)
            .Where(m => m.IsActive && m.HttpMethod == method);

        if (!string.IsNullOrEmpty(queryString))
            query = query.Where(m => string.IsNullOrEmpty(m.QueryString) || m.QueryString == queryString);

        var candidates = await query.ToListAsync();

        // 1) Exact route match
        var exact = candidates.Where(m => m.Route == path).ToList();
        if (exact.Count > 0)
            return SelectBestMatch(exact, requestBody);

        // 2) Parametric match: /api/users/{id} matches /api/users/123
        var parametric = candidates
            .Where(m => m.Route.Contains('{', StringComparison.Ordinal) &&
                        RuleEvaluator.GetRouteParameters(m.Route, path) != null)
            .ToList();
        if (parametric.Count > 0)
            return SelectBestMatch(parametric, requestBody);

        // 3) Fallback: path contains route
        var fallback = candidates
            .Where(m => !string.IsNullOrEmpty(m.Route) && path.Contains(m.Route, StringComparison.Ordinal))
            .ToList();
        return SelectBestMatch(fallback, requestBody);
    }

    /// <summary>Prefers a mock whose RequestBody fragment appears in the incoming body, otherwise the first body-less mock.</summary>
    private static MockResponse? SelectBestMatch(List<MockResponse> matches, string? requestBody)
    {
        if (matches.Count <= 1)
            return matches.FirstOrDefault();

        var withBody = matches.FirstOrDefault(m =>
            !string.IsNullOrEmpty(m.RequestBody) && !string.IsNullOrEmpty(requestBody) &&
            requestBody.Contains(m.RequestBody, StringComparison.OrdinalIgnoreCase));
        return withBody ?? matches.FirstOrDefault(m => string.IsNullOrEmpty(m.RequestBody));
    }
}
