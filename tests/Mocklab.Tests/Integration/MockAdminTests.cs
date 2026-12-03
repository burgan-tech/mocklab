using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;

namespace Mocklab.Tests.Integration;

/// <summary>
/// Pins the admin API contract for mocks and their responses (create / read / update / duplicate / delete / validation).
/// </summary>
public class MockAdminTests(MocklabWebAppFactory factory) : IClassFixture<MocklabWebAppFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    private static object[] TwoHeaders => [AdminApi.Header("X-A", "1"), AdminApi.Header("X-B", "2")];

    private async Task<HttpResponseMessage> PostMockAsync(JsonObject payload)
        => await _client.PostAsJsonAsync("/_admin/mocks", payload, AdminApi.Json);

    [Fact]
    public async Task Create_then_get_returns_responses_ordered_by_kind_then_order()
    {
        var id = await _client.CreateMockAsync("GET", "/a1/thing", "{}", extra: new
        {
            responses = new object[]
            {
                AdminApi.Step(1, 200, "{\"s\":2}"),
                AdminApi.Rule("header.X", "exists", null, 201, "{\"r\":2}", priority: 2),
                AdminApi.Rule("header.Y", "exists", null, 202, "{\"r\":1}", priority: 1, headers: TwoHeaders),
                AdminApi.Step(0, 200, "{\"s\":1}")
            }
        });

        var responses = (await _client.GetJsonAsync($"/_admin/mocks/{id}"))["responses"]!.AsArray();

        Assert.Equal(["Default", "Conditional", "Conditional", "Step", "Step"], responses.Select(r => r!["kind"]!.GetValue<string>()));
        Assert.Equal([0, 1, 2, 0, 1], responses.Select(r => r!["order"]!.GetValue<int>()));
        Assert.Equal(["X-A", "X-B"], responses[1]!["headers"]!.AsArray().Select(h => h!["key"]!.GetValue<string>()));
        Assert.Empty(responses[2]!["headers"]!.AsArray());
    }

    [Fact]
    public async Task Update_replaces_all_responses()
    {
        var id = await _client.CreateMockAsync("GET", "/a2/thing", "{}", extra: new
        {
            responses = new object[]
            {
                AdminApi.Rule("header.X", "exists", null, 201, "{}", headers: [AdminApi.Header("X-Upd-Old", "1")]),
                AdminApi.Step(0, 200, "{}")
            }
        });
        var existing = (await _client.GetJsonAsync($"/_admin/mocks/{id}")).AsObject();

        existing["responses"] = JsonNode.Parse(System.Text.Json.JsonSerializer.Serialize(new object[]
        {
            AdminApi.Default(204, ""),
            AdminApi.Rule("query.q", "equals", "1", 418, "{\"teapot\":true}", headers: [AdminApi.Header("X-New", "n")])
        }, AdminApi.Json));
        var updated = await _client.PutJsonAsync($"/_admin/mocks/{id}", existing);

        var reread = (await _client.GetJsonAsync($"/_admin/mocks/{id}"))["responses"]!.AsArray();
        var rowsInDb = await factory.WithDbAsync(db => db.ResponseVariants.CountAsync(r => r.MockResponseId == id));
        var oldHeaderRows = await factory.WithDbAsync(async db =>
            (await db.ResponseVariants.Where(r => r.MockResponseId == id).ToListAsync())
                .Count(r => r.Headers.Any(h => h.Key == "X-Upd-Old")));

        Assert.Equal(2, updated["responses"]!.AsArray().Count);
        Assert.Equal(2, reread.Count);
        Assert.Equal(204, reread[0]!["statusCode"]!.GetValue<int>());
        Assert.Equal("query.q", reread[1]!["conditionField"]!.GetValue<string>());
        Assert.Equal("X-New", reread[1]!["headers"]!.AsArray().Single()!["key"]!.GetValue<string>());
        Assert.Equal(2, rowsInDb);
        Assert.Equal(0, oldHeaderRows);
    }

    [Fact]
    public async Task Duplicate_copies_all_responses_under_a_suffixed_route()
    {
        var id = await _client.CreateMockAsync("GET", "/a3/thing", "{}", extra: new
        {
            description = "orig",
            responses = new object[]
            {
                AdminApi.Rule("header.X", "exists", null, 201, "{}", headers: TwoHeaders),
                AdminApi.Step(0, 200, "{}"),
                AdminApi.Step(1, 201, "{}")
            }
        });

        var clone = await _client.PostJsonAsync($"/_admin/mocks/{id}/duplicate", new { });
        var cloneId = clone["id"]!.GetValue<int>();
        var reread = await _client.GetJsonAsync($"/_admin/mocks/{cloneId}");
        var responses = reread["responses"]!.AsArray();

        Assert.NotEqual(id, cloneId);
        Assert.Equal("/a3/thing (Copy)", reread["route"]!.GetValue<string>());
        Assert.Equal("orig (Copy)", reread["description"]!.GetValue<string>());
        Assert.Equal(4, responses.Count);
        Assert.Equal(2, responses.Single(r => r!["kind"]!.GetValue<string>() == "Conditional")!["headers"]!.AsArray().Count);
        Assert.All(responses, r => Assert.Equal(cloneId, r!["mockResponseId"]!.GetValue<int>()));
    }

    [Fact]
    public async Task Same_method_and_route_is_rejected_within_a_collection_but_allowed_across_collections()
    {
        var c1 = await _client.CreateCollectionAsync("a4-one");
        var c2 = await _client.CreateCollectionAsync("a4-two");
        await _client.CreateMockAsync("GET", "/a4/dup", "{}", collectionId: c1);

        var sameCollection = await PostMockAsync(AdminApi.MockPayload("GET", "/a4/dup", "{}", collectionId: c1));
        var otherCollection = await PostMockAsync(AdminApi.MockPayload("GET", "/a4/dup", "{}", collectionId: c2));

        Assert.Equal(HttpStatusCode.BadRequest, sameCollection.StatusCode);
        Assert.Equal(HttpStatusCode.Created, otherCollection.StatusCode);
    }

    [Fact]
    public async Task Exactly_one_default_response_is_required()
    {
        var none = AdminApi.MockPayload("GET", "/a5/none", "{}");
        none["responses"] = new JsonArray();
        var two = AdminApi.MockPayload("GET", "/a5/two", "{}", extra: new { responses = new[] { AdminApi.Default(201, "{}") } });

        var noneResponse = await PostMockAsync(none);
        var twoResponse = await PostMockAsync(two);

        Assert.Equal(HttpStatusCode.BadRequest, noneResponse.StatusCode);
        Assert.Contains("Default", await noneResponse.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.BadRequest, twoResponse.StatusCode);
    }

    [Fact]
    public async Task Conditional_without_condition_field_is_rejected()
    {
        var payload = AdminApi.MockPayload("GET", "/a5/nofield", "{}", extra: new
        {
            responses = new[] { AdminApi.Rule("", "equals", null, 202, "{}") }
        });

        var response = await PostMockAsync(payload);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("conditionField", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Duplicate_condition_is_rejected_regardless_of_status_code()
    {
        var payload = AdminApi.MockPayload("GET", "/a5/rules", "{}", extra: new
        {
            responses = new[]
            {
                AdminApi.Rule("header.X", "equals", "1", 200, "{}", priority: 0),
                AdminApi.Rule("Header.x", "EQUALS", "1", 500, "{}", priority: 1)
            }
        });

        var response = await PostMockAsync(payload);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Blank_header_keys_are_dropped_and_values_trimmed()
    {
        var id = await _client.CreateMockAsync("GET", "/a5/headers", "{}",
            defaultHeaders: [AdminApi.Header("  X-Keep ", "v"), AdminApi.Header("   ", "dropped")]);

        var headers = (await _client.GetJsonAsync($"/_admin/mocks/{id}"))["responses"]![0]!["headers"]!.AsArray();

        Assert.Equal("X-Keep", headers.Single()!["key"]!.GetValue<string>());
    }

    [Fact]
    public async Task Folder_must_belong_to_the_selected_collection()
    {
        var c1 = await _client.CreateCollectionAsync("a6-one");
        var c2 = await _client.CreateCollectionAsync("a6-two");
        var folderInC2 = await _client.CreateFolderAsync(c2, "f");

        var wrongCollection = await PostMockAsync(AdminApi.MockPayload("GET", "/a6/x", "{}", collectionId: c1, extra: new { folderId = folderInC2 }));
        var noCollection = await PostMockAsync(AdminApi.MockPayload("GET", "/a6/y", "{}", extra: new { folderId = folderInC2 }));

        Assert.Equal(HttpStatusCode.BadRequest, wrongCollection.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, noCollection.StatusCode);
    }

    [Fact]
    public async Task Toggle_flips_IsActive()
    {
        var id = await _client.CreateMockAsync("GET", "/a7/toggle", "{}");

        var toggledResponse = await _client.PatchAsync($"/_admin/mocks/{id}/toggle", null);
        var toggled = JsonNode.Parse(await toggledResponse.Content.ReadAsStringAsync())!;
        var reread = await _client.GetJsonAsync($"/_admin/mocks/{id}");

        Assert.False(toggled["isActive"]!.GetValue<bool>());
        Assert.False(reread["isActive"]!.GetValue<bool>());
    }

    [Fact]
    public async Task Delete_removes_the_mock_and_all_its_responses()
    {
        var id = await _client.CreateMockAsync("GET", "/a8/gone", "{}", extra: new
        {
            responses = new[] { AdminApi.Rule("header.X", "exists", null, 201, "{}", headers: TwoHeaders) }
        });

        var delete = await _client.DeleteAsync($"/_admin/mocks/{id}");
        var get = await _client.GetAsync($"/_admin/mocks/{id}");
        var rows = await factory.WithDbAsync(db => db.ResponseVariants.CountAsync(r => r.MockResponseId == id));

        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        Assert.Equal(0, rows);
    }


    [Theory]
    [InlineData(99)]
    [InlineData(1000)]
    public async Task Create_rejects_status_code_outside_http_range(int statusCode)
    {
        var response = await PostMockAsync(AdminApi.MockPayload("GET", $"/v7/status-{statusCode}", "{}", statusCode));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("StatusCode", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Create_rejects_regex_condition_that_does_not_compile()
    {
        var response = await PostMockAsync(AdminApi.MockPayload("GET", "/v7/regex", "{}", extra: new
        {
            responses = new object[] { AdminApi.Rule("header.X", "regex", "([a-z", 200, "{}") }
        }));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("regular expression", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Create_rejects_unknown_numeric_response_kind()
    {
        var payload = AdminApi.MockPayload("GET", "/v7/kind", "{}");
        payload["responses"]!.AsArray().Add(new JsonObject { ["kind"] = 7, ["statusCode"] = 200, ["responseBody"] = "{}" });

        var response = await PostMockAsync(payload);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_renumbers_steps_keeping_sent_order_for_equal_orders()
    {
        var id = await _client.CreateMockAsync("GET", "/v7/steps", "{}", extra: new
        {
            isSequential = true,
            responses = new object[]
            {
                AdminApi.Step(5, 201, "{}"),
                AdminApi.Step(5, 202, "{}"),
                AdminApi.Step(2, 203, "{}")
            }
        });

        var steps = (await _client.GetJsonAsync($"/_admin/mocks/{id}"))["responses"]!.AsArray()
            .Where(r => r!["kind"]!.GetValue<string>() == "Step").ToList();

        Assert.Equal([0, 1, 2], steps.Select(r => r!["order"]!.GetValue<int>()));
        Assert.Equal([203, 201, 202], steps.Select(r => r!["statusCode"]!.GetValue<int>()));
    }
}
