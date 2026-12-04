using Microsoft.EntityFrameworkCore;
using Mocklab.Host.Data;
using Mocklab.Host.Models;

namespace Mocklab.Host.Services;

/// <inheritdoc />
public class MockMatcher(MocklabDbContext dbContext) : IMockMatcher
{
    private readonly MocklabDbContext _dbContext = dbContext;

    /// <summary>The columns matching needs; response bodies stay in the database until a mock is chosen.</summary>
    private sealed record Candidate(int Id, string Route, string? RequestBody);

    public async Task<MockResponse?> FindAsync(string method, string path, string queryString, string? requestBody)
    {
        var query = _dbContext.MockResponses
            .AsNoTracking()
            .Where(m => m.IsActive && m.HttpMethod == method);

        if (!string.IsNullOrEmpty(queryString))
            query = query.Where(m => string.IsNullOrEmpty(m.QueryString) || m.QueryString == queryString);

        // 1) Exact route match: the common case, answered by one indexed query that already carries the responses.
        //    The in-memory comparison keeps the match ordinal on databases with a case-insensitive collation.
        var exact = (await query
                .Where(m => m.Route == path)
                .Include(m => m.Responses)
                .OrderBy(m => m.Id)
                .ToListAsync())
            .Where(m => m.Route == path)
            .ToList();
        if (exact.Count > 0)
        {
            var best = SelectBestMatch(exact.Select(m => new Candidate(m.Id, m.Route, m.RequestBody)).ToList(), requestBody);
            return best == null ? null : exact.First(m => m.Id == best.Id);
        }

        var candidates = await query
            .OrderBy(m => m.Id)
            .Select(m => new Candidate(m.Id, m.Route, m.RequestBody))
            .ToListAsync();

        // 2) Parametric match: /api/users/{id} matches /api/users/123
        var matches = candidates
            .Where(m => m.Route.Contains('{', StringComparison.Ordinal) &&
                        RuleEvaluator.GetRouteParameters(m.Route, path) != null)
            .ToList();

        // 3) Fallback: path contains route
        if (matches.Count == 0)
        {
            matches = candidates
                .Where(m => !string.IsNullOrEmpty(m.Route) && path.Contains(m.Route, StringComparison.Ordinal))
                .ToList();
        }

        var chosen = SelectBestMatch(matches, requestBody);
        if (chosen == null)
            return null;

        return await _dbContext.MockResponses
            .AsNoTracking()
            .Include(m => m.Responses)
            .FirstOrDefaultAsync(m => m.Id == chosen.Id);
    }

    /// <summary>
    /// Prefers a mock whose RequestBody fragment appears in the incoming body, otherwise the first body-less mock.
    /// Candidates arrive ordered by id, so "first" means the oldest mock.
    /// </summary>
    private static Candidate? SelectBestMatch(List<Candidate> matches, string? requestBody)
    {
        if (matches.Count <= 1)
            return matches.FirstOrDefault();

        var withBody = matches.FirstOrDefault(m =>
            !string.IsNullOrEmpty(m.RequestBody) && !string.IsNullOrEmpty(requestBody) &&
            requestBody.Contains(m.RequestBody, StringComparison.OrdinalIgnoreCase));
        return withBody ?? matches.FirstOrDefault(m => string.IsNullOrEmpty(m.RequestBody));
    }
}
