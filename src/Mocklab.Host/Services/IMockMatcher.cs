using Mocklab.Host.Models;

namespace Mocklab.Host.Services;

/// <summary>
/// Finds the mock that should answer an incoming request.
/// </summary>
public interface IMockMatcher
{
    /// <summary>
    /// Matching order: exact route, then parametric route (<c>/api/users/{id}</c>), then "path contains route".
    /// Within a tier a mock whose <see cref="MockResponse.RequestBody"/> is contained in the incoming body wins,
    /// otherwise the first body-less mock; "first" is the mock with the lowest id (the oldest). Mocks with a query string only match when the request has the same
    /// query string; a request without a query string matches any mock.
    /// </summary>
    /// <param name="method">HTTP method (upper case)</param>
    /// <param name="path">Request path with the route prefix already stripped</param>
    /// <param name="queryString">Raw query string including the leading '?', or empty</param>
    /// <param name="requestBody">Request body when already read, otherwise null</param>
    /// <returns>The matched mock with its responses loaded, or null</returns>
    Task<MockResponse?> FindAsync(string method, string path, string queryString, string? requestBody);
}
