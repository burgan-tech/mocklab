using System.Text.Json.Serialization;

namespace Mocklab.Host.Models;

/// <summary>
/// Role of a <see cref="ResponseVariant"/> inside its mock.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<ResponseKind>))]
public enum ResponseKind
{
    /// <summary>The response returned when no conditional variant matches (exactly one per mock).</summary>
    Default = 0,

    /// <summary>Returned when its condition matches the request; evaluated in <see cref="ResponseVariant.Order"/> order.</summary>
    Conditional = 1,

    /// <summary>One step of a sequential mock; served in <see cref="ResponseVariant.Order"/> order, wrapping around.</summary>
    Step = 2
}

/// <summary>
/// A single response a mock can return. Every response — default, conditional or sequence step —
/// carries the same shape: status, body, content type, optional delay and headers.
/// </summary>
public class ResponseVariant
{
    public int Id { get; set; }

    /// <summary>Foreign key to the owning <see cref="MockResponse"/>.</summary>
    public int MockResponseId { get; set; }

    public ResponseKind Kind { get; set; } = ResponseKind.Default;

    /// <summary>
    /// Evaluation priority for <see cref="ResponseKind.Conditional"/> (lower first) and position for
    /// <see cref="ResponseKind.Step"/> (0-based). Ignored for the default response.
    /// </summary>
    public int Order { get; set; }

    /// <summary>
    /// Conditional only. Field to evaluate: "header.X", "query.page", "body.amount", "route.id", "cookie.name", "method", "path".
    /// </summary>
    public string? ConditionField { get; set; }

    /// <summary>
    /// Conditional only. equals, notEquals, contains, startsWith, endsWith, regex, exists, notExists, greaterThan, lessThan.
    /// </summary>
    public string? ConditionOperator { get; set; }

    /// <summary>Conditional only. Value to compare against (unused by exists / notExists).</summary>
    public string? ConditionValue { get; set; }

    public int StatusCode { get; set; } = 200;

    /// <summary>Response body; processed as a Scriban template.</summary>
    public string ResponseBody { get; set; } = string.Empty;

    public string ContentType { get; set; } = "application/json";

    /// <summary>Optional delay in milliseconds applied before this response is written.</summary>
    public int? DelayMs { get; set; }

    /// <summary>Response headers; values are processed as Scriban templates. Stored as a JSON column.</summary>
    public List<ResponseHeaderItem> Headers { get; set; } = new();

    [JsonIgnore]
    public MockResponse? MockResponse { get; set; }

    /// <summary>Convenience factory for the mandatory default response.</summary>
    public static ResponseVariant CreateDefault(int statusCode = 200, string responseBody = "{}", string contentType = "application/json", int? delayMs = null) => new()
    {
        Kind = ResponseKind.Default,
        Order = 0,
        StatusCode = statusCode,
        ResponseBody = responseBody,
        ContentType = contentType,
        DelayMs = delayMs
    };
}
