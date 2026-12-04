using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Mocklab.Tests.Integration;

/// <summary>
/// Thin helpers over the admin API so tests read as scenarios rather than HTTP plumbing.
/// </summary>
public static class AdminApi
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static async Task<JsonNode> PostJsonAsync(this HttpClient client, string url, object payload)
    {
        var response = await client.PostAsJsonAsync(url, payload, Json);
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"{url} -> {(int)response.StatusCode}: {text}");
        return JsonNode.Parse(text)!;
    }

    public static async Task<JsonNode> PutJsonAsync(this HttpClient client, string url, object payload)
    {
        var response = await client.PutAsJsonAsync(url, payload, Json);
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"{url} -> {(int)response.StatusCode}: {text}");
        return JsonNode.Parse(text)!;
    }

    public static async Task<JsonNode> GetJsonAsync(this HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"{url} -> {(int)response.StatusCode}: {text}");
        return JsonNode.Parse(text)!;
    }

    public static async Task<int> CreateCollectionAsync(this HttpClient client, string name)
    {
        var node = await client.PostJsonAsync("/_admin/collections", new { name });
        return node["id"]!.GetValue<int>();
    }

    public static async Task<int> CreateFolderAsync(this HttpClient client, int collectionId, string name, int? parentFolderId = null)
    {
        var node = await client.PostJsonAsync($"/_admin/collections/{collectionId}/folders",
            new { name, parentFolderId });
        return node["id"]!.GetValue<int>();
    }

    /// <summary>
    /// Builds a mock payload with a default response. Extra fields in <paramref name="extra"/> are merged in;
    /// an extra <c>responses</c> array is appended after the default response.
    /// </summary>
    public static JsonObject MockPayload(string method, string route, string body, int statusCode = 200,
        int? collectionId = null, object? extra = null, object[]? defaultHeaders = null)
    {
        var payload = new JsonObject
        {
            ["httpMethod"] = method,
            ["route"] = route,
            ["collectionId"] = collectionId,
            ["isActive"] = true,
            ["responses"] = new JsonArray(ToNode(Default(statusCode, body, defaultHeaders)))
        };
        if (extra != null)
        {
            var extraNode = JsonSerializer.SerializeToNode(extra, Json)!.AsObject();
            foreach (var kv in extraNode.ToList())
            {
                extraNode.Remove(kv.Key);
                if (kv.Key == "responses" && kv.Value is JsonArray more)
                {
                    foreach (var item in more.ToList())
                    {
                        more.Remove(item);
                        payload["responses"]!.AsArray().Add(item);
                    }
                }
                else
                {
                    payload[kv.Key] = kv.Value;
                }
            }
        }
        return payload;
    }

    public static async Task<int> CreateMockAsync(this HttpClient client, string method, string route, string body,
        int statusCode = 200, int? collectionId = null, object? extra = null, object[]? defaultHeaders = null)
    {
        var node = await client.PostJsonAsync("/_admin/mocks", MockPayload(method, route, body, statusCode, collectionId, extra, defaultHeaders));
        return node["id"]!.GetValue<int>();
    }

    private static JsonNode ToNode(object value) => JsonSerializer.SerializeToNode(value, Json)!;

    public static object Default(int statusCode, string body, object[]? headers = null, int? delayMs = null) => new
    {
        kind = "Default",
        statusCode,
        responseBody = body,
        contentType = "application/json",
        delayMs,
        headers = headers ?? []
    };

    public static object Rule(string field, string op, string? value, int statusCode, string body, int priority = 0,
        object[]? headers = null, int? delayMs = null) => new
    {
        kind = "Conditional",
        order = priority,
        conditionField = field,
        conditionOperator = op,
        conditionValue = value,
        statusCode,
        responseBody = body,
        contentType = "application/json",
        delayMs,
        headers = headers ?? []
    };

    public static object Header(string key, string value) => new { key, value };

    public static object Step(int order, int statusCode, string body, int? delayMs = null, object[]? headers = null) => new
    {
        kind = "Step",
        order,
        statusCode,
        responseBody = body,
        contentType = "application/json",
        delayMs,
        headers = headers ?? []
    };
}
