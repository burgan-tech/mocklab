using Mocklab.Host.Models;

namespace Mocklab.Host.Services;

/// <summary>
/// Evaluates conditional responses against incoming HTTP requests.
/// Candidates are evaluated in <see cref="ResponseVariant.Order"/> order (ascending); the first match wins.
/// </summary>
public interface IRuleEvaluator
{
    /// <summary>
    /// Evaluates the given conditional responses against the current HTTP request.
    /// </summary>
    /// <param name="conditionals">Conditional responses to evaluate (any order; sorted by Order internally)</param>
    /// <param name="request">The incoming HTTP request</param>
    /// <param name="requestBody">The request body (already read)</param>
    /// <param name="matchedRouteTemplate">The mock's route template (e.g. /api/users/{id}) for route.* resolution</param>
    /// <param name="requestPath">The request path (after prefix) for route parameter extraction</param>
    /// <returns>The matching response, or null if none matches</returns>
    ResponseVariant? Evaluate(IEnumerable<ResponseVariant> conditionals, HttpRequest request, string? requestBody, string? matchedRouteTemplate = null, string? requestPath = null);
}
