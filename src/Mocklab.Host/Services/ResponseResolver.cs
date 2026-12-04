using Mocklab.Host.Models;

namespace Mocklab.Host.Services;

/// <inheritdoc />
public class ResponseResolver(
    IRuleEvaluator ruleEvaluator,
    ISequenceStateManager sequenceStateManager,
    ILogger<ResponseResolver> logger) : IResponseResolver
{
    private readonly IRuleEvaluator _ruleEvaluator = ruleEvaluator;
    private readonly ISequenceStateManager _sequenceStateManager = sequenceStateManager;
    private readonly ILogger<ResponseResolver> _logger = logger;

    public ResponseVariant? Resolve(MockResponse mock, HttpRequest request, string? requestBody, string requestPath)
    {
        var defaultResponse = mock.Responses.FirstOrDefault(r => r.Kind == ResponseKind.Default);

        if (mock.IsSequential)
        {
            var steps = mock.Responses
                .Where(r => r.Kind == ResponseKind.Step)
                .OrderBy(r => r.Order)
                .ToList();

            if (steps.Count > 0)
            {
                var index = _sequenceStateManager.GetNextIndex(mock.Id, steps.Count);
                _logger.LogInformation("Sequential response: Mock Id={MockId}, Step {Index}/{Total}",
                    mock.Id, index + 1, steps.Count);
                return steps[index];
            }

            _logger.LogInformation("Sequential mock Id={MockId} has no steps; using default response", mock.Id);
            return defaultResponse;
        }

        var matched = _ruleEvaluator.Evaluate(mock.Responses, request, requestBody, mock.Route, requestPath);
        if (matched != null)
        {
            _logger.LogInformation("Rule matched: Id={RuleId} for Mock Id={MockId}", matched.Id, mock.Id);
            return matched;
        }

        if (defaultResponse == null)
            _logger.LogError("Mock Id={MockId} has no default response", mock.Id);

        return defaultResponse;
    }
}
