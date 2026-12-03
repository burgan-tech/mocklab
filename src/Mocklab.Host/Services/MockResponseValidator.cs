using System.Text.RegularExpressions;
using Mocklab.Host.Models;

namespace Mocklab.Host.Services;

/// <summary>
/// Validates and normalizes the response set of a mock before it is persisted.
/// Rules: every response has a known kind and a status code between 100 and 999; exactly one default response;
/// conditional responses need a condition field, a compilable pattern when the operator is regex, and must not repeat
/// the same condition; steps are renumbered 0..n-1 in their given order; header keys are trimmed and blank ones
/// dropped; responses are ordered by kind and order.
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

        foreach (var response in responses)
        {
            if (!Enum.IsDefined(response.Kind))
                return $"Unknown response kind '{(int)response.Kind}'. Use 'Default', 'Conditional' or 'Step'.";
            if (response.StatusCode is < 100 or > 999)
                return $"StatusCode {response.StatusCode} is not a valid HTTP status code (100-999).";
        }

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

            if (rule.ConditionOperator.Equals("regex", StringComparison.OrdinalIgnoreCase) && !IsValidRegex(rule.ConditionValue))
                return $"Condition on '{rule.ConditionField}' has an invalid regular expression: '{rule.ConditionValue}'.";

            var key = (rule.ConditionField.ToLowerInvariant(), rule.ConditionOperator.ToLowerInvariant(), rule.ConditionValue ?? string.Empty);
            if (!seenConditions.Add(key))
                return "Duplicate condition: the same field, operator and value can only be used once per mock.";
        }

        var theDefault = defaults[0];
        theDefault.Order = 0;
        theDefault.ConditionField = null;
        theDefault.ConditionOperator = null;
        theDefault.ConditionValue = null;

        // Steps are served by position: renumber so equal or sparse orders cannot make the sequence ambiguous.
        // OrderBy is stable, so steps sharing an order keep the order they were sent in.
        var stepIndex = 0;
        foreach (var step in responses.Where(r => r.Kind == ResponseKind.Step).OrderBy(r => r.Order).ToList())
        {
            step.Order = stepIndex++;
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

    private static bool IsValidRegex(string? pattern)
    {
        if (pattern == null)
            return false;
        try
        {
            _ = new Regex(pattern);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
