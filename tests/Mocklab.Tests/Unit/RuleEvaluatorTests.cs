using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Mocklab.Host.Models;
using Mocklab.Host.Services;

namespace Mocklab.Tests.Unit;

public class RuleEvaluatorTests
{
    private readonly RuleEvaluator _sut = new(NullLogger<RuleEvaluator>.Instance);

    private static HttpRequest Request(
        string method = "GET",
        string path = "/api/test",
        IDictionary<string, string>? headers = null,
        IDictionary<string, string>? query = null,
        string? cookieHeader = null)
    {
        var ctx = new DefaultHttpContext();
        ctx.Request.Method = method;
        ctx.Request.Path = path;
        if (headers != null)
            foreach (var h in headers) ctx.Request.Headers[h.Key] = h.Value;
        if (query != null)
            ctx.Request.QueryString = new QueryString("?" + string.Join("&", query.Select(q => $"{q.Key}={q.Value}")));
        if (cookieHeader != null)
            ctx.Request.Headers["Cookie"] = cookieHeader;
        return ctx.Request;
    }

    private static ResponseVariant Rule(string field, string op, string? value, int priority = 0, int status = 200) => new()
    {
        Id = priority + 1,
        Kind = ResponseKind.Conditional,
        ConditionField = field,
        ConditionOperator = op,
        ConditionValue = value,
        Order = priority,
        StatusCode = status
    };

    [Theory]
    [InlineData("equals", "Bearer abc", "bearer ABC", true)]
    [InlineData("equals", "Bearer abc", "Bearer xyz", false)]
    [InlineData("notEquals", "Bearer abc", "Bearer xyz", true)]
    [InlineData("contains", "Bearer abc", "abc", true)]
    [InlineData("startsWith", "Bearer abc", "bearer", true)]
    [InlineData("endsWith", "Bearer abc", "ABC", true)]
    [InlineData("regex", "Bearer abc", "^Bearer\\s\\w+$", true)]
    [InlineData("regex", "Bearer abc", "^Basic", false)]
    [InlineData("exists", "Bearer abc", null, true)]
    [InlineData("notExists", "Bearer abc", null, false)]
    [InlineData("unknownOperator", "Bearer abc", "x", false)]
    public void Header_operators_behave_as_documented(string op, string headerValue, string? conditionValue, bool expectMatch)
    {
        var request = Request(headers: new Dictionary<string, string> { ["Authorization"] = headerValue });
        var rule = Rule("header.Authorization", op, conditionValue);

        var matched = _sut.Evaluate([rule], request, null);

        Assert.Equal(expectMatch, matched != null);
    }

    [Fact]
    public void Missing_header_matches_notExists_but_not_exists()
    {
        var request = Request();

        Assert.NotNull(_sut.Evaluate([Rule("header.Authorization", "notExists", null)], request, null));
        Assert.Null(_sut.Evaluate([Rule("header.Authorization", "exists", null)], request, null));
    }

    [Theory]
    [InlineData("greaterThan", "150", "100", true)]
    [InlineData("greaterThan", "50", "100", false)]
    [InlineData("lessThan", "50", "100", true)]
    [InlineData("greaterThan", "abc", "100", false)]
    public void Numeric_operators_compare_body_values(string op, string bodyAmount, string conditionValue, bool expectMatch)
    {
        var body = $"{{\"amount\": {(double.TryParse(bodyAmount, out _) ? bodyAmount : $"\"{bodyAmount}\"")}}}";
        var rule = Rule("body.amount", op, conditionValue);

        var matched = _sut.Evaluate([rule], Request("POST"), body);

        Assert.Equal(expectMatch, matched != null);
    }

    [Fact]
    public void Body_field_supports_nested_dot_paths_and_non_string_values()
    {
        const string body = "{\"user\": {\"address\": {\"city\": \"Istanbul\"}, \"active\": true, \"age\": 30}}";

        Assert.NotNull(_sut.Evaluate([Rule("body.user.address.city", "equals", "istanbul")], Request("POST"), body));
        Assert.NotNull(_sut.Evaluate([Rule("body.user.active", "equals", "true")], Request("POST"), body));
        Assert.NotNull(_sut.Evaluate([Rule("body.user.age", "equals", "30")], Request("POST"), body));
        Assert.Null(_sut.Evaluate([Rule("body.user.missing", "exists", null)], Request("POST"), body));
    }

    [Fact]
    public void Query_method_path_and_cookie_fields_are_resolved()
    {
        var request = Request(
            method: "POST",
            path: "/api/orders",
            query: new Dictionary<string, string> { ["page"] = "2" },
            cookieHeader: "sessionId=abc123");

        Assert.NotNull(_sut.Evaluate([Rule("query.page", "equals", "2")], request, null));
        Assert.NotNull(_sut.Evaluate([Rule("method", "equals", "post")], request, null));
        Assert.NotNull(_sut.Evaluate([Rule("path", "endsWith", "/orders")], request, null));
        Assert.NotNull(_sut.Evaluate([Rule("cookie.sessionId", "equals", "abc123")], request, null));
    }

    [Fact]
    public void Route_parameters_come_from_the_matched_route_template()
    {
        var rule = Rule("route.id", "equals", "42");

        var matched = _sut.Evaluate([rule], Request(path: "/api/users/42"), null,
            matchedRouteTemplate: "/api/users/{id}", requestPath: "/api/users/42");
        var notMatched = _sut.Evaluate([rule], Request(path: "/api/users/7"), null,
            matchedRouteTemplate: "/api/users/{id}", requestPath: "/api/users/7");

        Assert.NotNull(matched);
        Assert.Null(notMatched);
    }

    [Fact]
    public void Lowest_priority_number_wins_when_several_rules_match()
    {
        var request = Request(headers: new Dictionary<string, string> { ["X-Tenant"] = "acme" });
        var later = Rule("header.X-Tenant", "exists", null, priority: 5, status: 500);
        var earlier = Rule("header.X-Tenant", "equals", "acme", priority: 1, status: 201);

        var matched = _sut.Evaluate([later, earlier], request, null);

        Assert.Equal(201, matched!.StatusCode);
    }

    [Fact]
    public void Conditional_without_condition_field_never_matches()
    {
        var request = Request();
        var noField = Rule("", "equals", null, priority: 0, status: 202);

        Assert.Null(_sut.Evaluate([noField], request, null));
    }

    [Fact]
    public void Non_conditional_variants_are_ignored()
    {
        var request = Request(headers: new Dictionary<string, string> { ["X"] = "1" });
        var theDefault = new ResponseVariant { Kind = ResponseKind.Default, StatusCode = 200 };
        var step = new ResponseVariant { Kind = ResponseKind.Step, ConditionField = "header.X", ConditionOperator = "exists", StatusCode = 201 };
        var rule = Rule("header.X", "exists", null, status: 418);

        var matched = _sut.Evaluate([theDefault, step, rule], request, null);

        Assert.Equal(418, matched!.StatusCode);
    }

    [Fact]
    public void Invalid_regex_is_swallowed_and_rule_skipped()
    {
        var request = Request(headers: new Dictionary<string, string> { ["X"] = "value" });
        var broken = Rule("header.X", "regex", "([", priority: 0, status: 500);
        var fallback = Rule("header.X", "exists", null, priority: 1, status: 200);

        var matched = _sut.Evaluate([broken, fallback], request, null);

        Assert.Equal(200, matched!.StatusCode);
    }

    [Fact]
    public void No_rules_match_returns_null()
    {
        Assert.Null(_sut.Evaluate([Rule("header.X", "equals", "nope")], Request(), null));
        Assert.Null(_sut.Evaluate([], Request(), null));
    }

    [Theory]
    [InlineData("/api/users/{id}", "/api/users/42", "id", "42")]
    [InlineData("/api/users/{userId}/posts/{postId}", "/api/users/1/posts/99", "postId", "99")]
    public void GetRouteParameters_extracts_named_segments(string template, string path, string name, string expected)
    {
        var parameters = RuleEvaluator.GetRouteParameters(template, path);

        Assert.NotNull(parameters);
        Assert.Equal(expected, parameters![name]);
    }

    [Theory]
    [InlineData("/api/users/{id}", "/api/users/42/extra")]
    [InlineData("/api/users/{id}", "/api/other/42")]
    [InlineData("/api/users", "/api/users")]
    [InlineData(null, "/api/users")]
    public void GetRouteParameters_returns_null_when_template_has_no_params_or_does_not_match(string? template, string path)
    {
        Assert.Null(RuleEvaluator.GetRouteParameters(template, path));
    }


    [Fact]
    public void Numeric_operators_ignore_the_server_culture()
    {
        var previous = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            // In tr-TR '.' is the group separator: a culture-sensitive parse would read 1.5 as 15.
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("tr-TR");

            var matched = _sut.Evaluate([Rule("body.amount", "lessThan", "2")], Request("POST"), "{\"amount\": 1.5}");

            Assert.NotNull(matched);
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = previous;
        }
    }
}
