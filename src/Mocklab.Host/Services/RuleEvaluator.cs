using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Mocklab.Host.Models;

namespace Mocklab.Host.Services;

/// <summary>
/// Evaluates conditional responses against incoming HTTP requests.
/// Candidates are evaluated in Order (ascending). The first matching response wins.
/// </summary>
public class RuleEvaluator : IRuleEvaluator
{
    private readonly ILogger<RuleEvaluator> _logger;

    public RuleEvaluator(ILogger<RuleEvaluator> logger)
    {
        _logger = logger;
    }

    public ResponseVariant? Evaluate(IEnumerable<ResponseVariant> conditionals, HttpRequest request, string? requestBody, string? matchedRouteTemplate = null, string? requestPath = null)
    {
        var ordered = conditionals
            .Where(r => r.Kind == ResponseKind.Conditional)
            .OrderBy(r => r.Order);
        var routeParams = ExtractRouteParameters(matchedRouteTemplate, requestPath);

        foreach (var rule in ordered)
        {
            if (string.IsNullOrEmpty(rule.ConditionField))
            {
                // Validation prevents this; a condition-less conditional can never match.
                _logger.LogWarning("Conditional response Id={RuleId} has no conditionField and is skipped", rule.Id);
                continue;
            }

            try
            {
                var fieldValue = ExtractFieldValue(rule.ConditionField, request, requestBody, routeParams);
                var matches = EvaluateCondition(fieldValue, rule.ConditionOperator ?? "equals", rule.ConditionValue);

                if (matches)
                {
                    _logger.LogInformation(
                        "Rule matched: Id={RuleId}, Field={Field}, Operator={Operator}, Value={Value}",
                        rule.Id, rule.ConditionField, rule.ConditionOperator, rule.ConditionValue);
                    return rule;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex,
                    "Error evaluating rule Id={RuleId}, Field={Field}: {Message}",
                    rule.Id, rule.ConditionField, ex.Message);
            }
        }

        return null;
    }

    /// <summary>
    /// Extracts the value of the specified field from the HTTP request.
    /// Supported field formats:
    /// - "header.HeaderName" → Request header value
    /// - "query.paramName" → Query string parameter
    /// - "body.propertyPath" → JSON body property (supports nested: body.user.name)
    /// - "method" → HTTP method
    /// - "path" → Request path
    /// - "route.paramName" → Route template parameter (requires routeParams from matched mock)
    /// - "cookie.name" → Request cookie value
    /// </summary>
    private static string? ExtractFieldValue(string conditionField, HttpRequest request, string? requestBody, IReadOnlyDictionary<string, string>? routeParams)
    {
        if (string.IsNullOrEmpty(conditionField))
            return null;

        // header.X-Api-Key
        if (conditionField.StartsWith("header.", StringComparison.OrdinalIgnoreCase))
        {
            var headerName = conditionField[7..];
            return request.Headers.TryGetValue(headerName, out var headerValue)
                ? headerValue.ToString()
                : null;
        }

        // query.page
        if (conditionField.StartsWith("query.", StringComparison.OrdinalIgnoreCase))
        {
            var paramName = conditionField[6..];
            return request.Query.TryGetValue(paramName, out var queryValue)
                ? queryValue.ToString()
                : null;
        }

        // body.amount or body.user.name (JSON path)
        if (conditionField.StartsWith("body.", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrEmpty(requestBody))
                return null;

            var jsonPath = conditionField[5..];
            return ExtractJsonValue(requestBody, jsonPath);
        }

        // method
        if (conditionField.Equals("method", StringComparison.OrdinalIgnoreCase))
        {
            return request.Method;
        }

        // path
        if (conditionField.Equals("path", StringComparison.OrdinalIgnoreCase))
        {
            return request.Path.Value;
        }

        // route.id (from matched route template parameters)
        if (conditionField.StartsWith("route.", StringComparison.OrdinalIgnoreCase))
        {
            var paramName = conditionField[6..];
            return routeParams != null && routeParams.TryGetValue(paramName, out var value) ? value : null;
        }

        // cookie.sessionId
        if (conditionField.StartsWith("cookie.", StringComparison.OrdinalIgnoreCase))
        {
            var cookieName = conditionField[7..];
            return request.Cookies.TryGetValue(cookieName, out var value) ? value : null;
        }

        return null;
    }

    /// <summary>
    /// Extracts route parameters by matching requestPath against the route template (e.g. /api/users/{id}).
    /// Returns a dictionary of parameter name to value, or null if template/path is missing or no match.
    /// Public for use by template processor and other callers.
    /// </summary>
    public static IReadOnlyDictionary<string, string>? GetRouteParameters(string? routeTemplate, string? requestPath)
        => ExtractRouteParameters(routeTemplate, requestPath);

    /// <summary>
    /// Extracts route parameters by matching requestPath against the route template (e.g. /api/users/{id}).
    /// Returns a dictionary of parameter name to value, or null if template/path is missing or no match.
    /// </summary>
    private static IReadOnlyDictionary<string, string>? ExtractRouteParameters(string? routeTemplate, string? requestPath)
    {
        if (string.IsNullOrEmpty(routeTemplate) || string.IsNullOrEmpty(requestPath))
            return null;

        var route = RoutePatterns.GetOrAdd(routeTemplate, BuildRoutePattern);
        if (route == null)
            return null;

        var pathMatch = route.Regex.Match(requestPath);
        if (!pathMatch.Success)
            return null;

        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in route.ParamNames)
        {
            if (pathMatch.Groups.TryGetValue(name, out var group) && group.Success)
                result[name] = group.Value;
        }
        return result;
    }

    private sealed record RoutePattern(Regex Regex, string[] ParamNames);

    /// <summary>
    /// Compiled pattern per route template (null for templates without parameters). Compiling is the expensive part
    /// and this runs for every parametric candidate on every request; the set of templates is small and stable.
    /// </summary>
    private static readonly ConcurrentDictionary<string, RoutePattern?> RoutePatterns = new(StringComparer.Ordinal);

    private static RoutePattern? BuildRoutePattern(string routeTemplate)
    {
        // Find parameter names: {id}, {postId}, etc.
        var paramNames = Regex.Matches(routeTemplate, @"\{(\w+)\}")
            .Select(m => m.Groups[1].Value)
            .Distinct()
            .ToArray();

        if (paramNames.Length == 0)
            return null;

        // Build regex: escape literal parts and replace the escaped placeholder with (?<param>[^/]+).
        // Regex.Escape escapes '{' but NOT '}', so the escaped template reads "\{id}" — match the
        // closing brace with an optional backslash to stay correct if that ever changes.
        var pattern = Regex.Escape(routeTemplate);
        pattern = Regex.Replace(pattern, @"\\\{(\w+)\\?\}", "(?<$1>[^/]+)");

        return new RoutePattern(new Regex("^" + pattern + "$", RegexOptions.Compiled), paramNames);
    }

    /// <summary>
    /// Extracts a value from a JSON string using a dot-notation path.
    /// Supports nested properties: "user.address.city"
    /// </summary>
    private static string? ExtractJsonValue(string json, string dotPath)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var current = doc.RootElement;
            var segments = dotPath.Split('.');

            foreach (var segment in segments)
            {
                if (current.ValueKind == JsonValueKind.Object && current.TryGetProperty(segment, out var next))
                {
                    current = next;
                }
                else
                {
                    return null;
                }
            }

            return current.ValueKind switch
            {
                JsonValueKind.String => current.GetString(),
                JsonValueKind.Number => current.GetRawText(),
                JsonValueKind.True => "true",
                JsonValueKind.False => "false",
                JsonValueKind.Null => null,
                _ => current.GetRawText()
            };
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Evaluates a condition against a field value using the specified operator.
    /// </summary>
    private static bool EvaluateCondition(string? fieldValue, string conditionOperator, string? conditionValue)
    {
        return conditionOperator.ToLowerInvariant() switch
        {
            "equals" => string.Equals(fieldValue, conditionValue, StringComparison.OrdinalIgnoreCase),
            "notequals" => !string.Equals(fieldValue, conditionValue, StringComparison.OrdinalIgnoreCase),
            "contains" => fieldValue != null && conditionValue != null &&
                          fieldValue.Contains(conditionValue, StringComparison.OrdinalIgnoreCase),
            "startswith" => fieldValue != null && conditionValue != null &&
                            fieldValue.StartsWith(conditionValue, StringComparison.OrdinalIgnoreCase),
            "endswith" => fieldValue != null && conditionValue != null &&
                          fieldValue.EndsWith(conditionValue, StringComparison.OrdinalIgnoreCase),
            "regex" => fieldValue != null && conditionValue != null &&
                       Regex.IsMatch(fieldValue, conditionValue, RegexOptions.IgnoreCase),
            "exists" => fieldValue != null,
            "notexists" => fieldValue == null,
            "greaterthan" => TryCompareNumeric(fieldValue, conditionValue, (a, b) => a > b),
            "lessthan" => TryCompareNumeric(fieldValue, conditionValue, (a, b) => a < b),
            _ => false
        };
    }

    /// <summary>
    /// Tries to compare two values numerically using the provided comparison function.
    /// </summary>
    private static bool TryCompareNumeric(string? fieldValue, string? conditionValue, Func<double, double, bool> comparison)
    {
        if (fieldValue == null || conditionValue == null)
            return false;

        if (double.TryParse(fieldValue, NumberStyles.Float, CultureInfo.InvariantCulture, out var fieldNum) &&
            double.TryParse(conditionValue, NumberStyles.Float, CultureInfo.InvariantCulture, out var conditionNum))
        {
            return comparison(fieldNum, conditionNum);
        }

        return false;
    }
}
