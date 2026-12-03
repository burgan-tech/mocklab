using Mocklab.Host.Models;

namespace Mocklab.Host.Services;

/// <summary>
/// Validates and normalizes the response set of a mock before it is persisted.
/// Rules: exactly one default response; conditional responses need a condition field and must not repeat the same
/// condition; header keys are trimmed and blank ones dropped; responses are ordered by kind and order.
/// </summary>
public static class MockResponseValidator
{
    /// <summary>
    /// Returns an error message when the mock's responses are invalid, otherwise null.
    /// On success the responses are normalized in place.
    /// </summary>
    public static string? ValidateAndNormalize(MockResponse mock)
    {
        mock.HttpMethod = (mock.HttpMethod ?? string.Empty).Trim().ToUpperInvariant();
        mock.Route = (mock.Route ?? string.Empty).Trim();

        if (string.IsNullOrEmpty(mock.HttpMethod))
            return "HttpMethod is required.";
        if (string.IsNullOrEmpty(mock.Route))
            return "Route is required.";

        var responses = (mock.Responses ?? new List<ResponseVariant>()).ToList();

        var defaults = responses.Where(r => r.Kind == ResponseKind.Default).ToList();
        if (defaults.Count != 1)
            return "Exactly one response with kind 'Default' is required.";

        var conditionals = responses.Where(r => r.Kind == ResponseKind.Conditional).ToList();
        var seenConditions = new HashSet<(string Field, string Op, string Value)>();
        foreach (var rule in conditionals)
        {
            rule.ConditionField = rule.ConditionField?.Trim();
            rule.ConditionOperator = string.IsNullOrWhiteSpace(rule.ConditionOperator) ? "equals" : rule.ConditionOperator.Trim();

            if (string.IsNullOrEmpty(rule.ConditionField))
                return "Conditional responses require a conditionField. Use the default response for the 'no rule matched' case.";

            var key = (rule.ConditionField.ToLowerInvariant(), rule.ConditionOperator.ToLowerInvariant(), rule.ConditionValue ?? string.Empty);
            if (!seenConditions.Add(key))
                return "Duplicate condition: the same field, operator and value can only be used once per mock.";
        }

        var theDefault = defaults[0];
        theDefault.Order = 0;
        theDefault.ConditionField = null;
        theDefault.ConditionOperator = null;
        theDefault.ConditionValue = null;

        foreach (var step in responses.Where(r => r.Kind == ResponseKind.Step))
        {
            step.ConditionField = null;
            step.ConditionOperator = null;
            step.ConditionValue = null;
        }

        foreach (var response in responses)
        {
            response.ContentType = string.IsNullOrWhiteSpace(response.ContentType) ? "application/json" : response.ContentType.Trim();
            response.ResponseBody ??= string.Empty;
            response.Headers = (response.Headers ?? new List<ResponseHeaderItem>())
                .Where(h => !string.IsNullOrWhiteSpace(h.Key))
                .Select(h => new ResponseHeaderItem { Key = h.Key.Trim(), Value = h.Value ?? string.Empty })
                .ToList();
        }

        mock.Responses = responses
            .OrderBy(r => r.Kind)
            .ThenBy(r => r.Order)
            .ToList();

        return null;
    }
}
