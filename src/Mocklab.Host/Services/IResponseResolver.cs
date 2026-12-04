using Mocklab.Host.Models;

namespace Mocklab.Host.Services;

/// <summary>
/// Picks the <see cref="ResponseVariant"/> a matched mock should return for the current request.
/// </summary>
public interface IResponseResolver
{
    /// <summary>
    /// Resolution order: sequential mocks serve their steps in order (falling back to the default when there are
    /// none); otherwise conditional responses are evaluated by priority and the default is returned when none match.
    /// Returns null only when the mock has no default response at all (invalid data).
    /// </summary>
    ResponseVariant? Resolve(MockResponse mock, HttpRequest request, string? requestBody, string requestPath);
}
