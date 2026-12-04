using System.Net;
using System.Text;
using System.Text.Json.Nodes;

namespace Mocklab.Tests.Integration;

/// <summary>
/// Pins request → mock → response resolution of the catch-all endpoint.
/// Each test uses its own route prefix so the shared database never produces cross-talk.
/// </summary>
public class CatchAllMatchingTests(MocklabWebAppFactory factory) : IClassFixture<MocklabWebAppFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    private static StringContent JsonBody(string json) => new(json, Encoding.UTF8, "application/json");

    [Fact]
    public async Task Exact_route_beats_parametric_route()
    {
        await _client.CreateMockAsync("GET", "/m1/users/{id}", "{\"kind\":\"param\"}");
        await _client.CreateMockAsync("GET", "/m1/users/me", "{\"kind\":\"exact\"}");

        Assert.Equal("{\"kind\":\"exact\"}", await _client.GetStringAsync("/m1/users/me"));
        Assert.Equal("{\"kind\":\"param\"}", await _client.GetStringAsync("/m1/users/42"));
    }

    [Fact]
    public async Task Path_containing_the_route_falls_back_to_that_mock()
    {
        await _client.CreateMockAsync("GET", "/m2/health", "{\"ok\":true}");

        var response = await _client.GetAsync("/gateway/m2/health/deep");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("{\"ok\":true}", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Request_body_match_is_preferred_over_bodiless_mock()
    {
        var withBodyCollection = await _client.CreateCollectionAsync("m3-with-body");
        await _client.CreateMockAsync("POST", "/m3/orders", "{\"matched\":\"typeA\"}", collectionId: withBodyCollection,
            extra: new { requestBody = "\"type\":\"A\"" });
        await _client.CreateMockAsync("POST", "/m3/orders", "{\"matched\":\"any\"}");

        var typeA = await _client.PostAsync("/m3/orders", JsonBody("{\"type\":\"A\"}"));
        var other = await _client.PostAsync("/m3/orders", JsonBody("{\"type\":\"B\"}"));

        Assert.Equal("{\"matched\":\"typeA\"}", await typeA.Content.ReadAsStringAsync());
        Assert.Equal("{\"matched\":\"any\"}", await other.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Query_string_on_the_mock_must_match_when_the_request_has_one()
    {
        await _client.CreateMockAsync("GET", "/m4/products", "{\"page\":2}", extra: new { queryString = "?page=2" });

        var matching = await _client.GetAsync("/m4/products?page=2");
        var mismatch = await _client.GetAsync("/m4/products?page=3");
        var noQuery = await _client.GetAsync("/m4/products");

        Assert.Equal(HttpStatusCode.OK, matching.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, mismatch.StatusCode);
        Assert.Equal(HttpStatusCode.OK, noQuery.StatusCode); // no query on the request => query filter is not applied
    }

    [Fact]
    public async Task Inactive_mocks_are_ignored_and_the_404_payload_describes_the_request()
    {
        await _client.CreateMockAsync("GET", "/m5/hidden", "{}", extra: new { isActive = false });

        var response = await _client.GetAsync("/m5/hidden?x=1");
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Mock response not found", body["error"]!.GetValue<string>());
        Assert.Equal("/m5/hidden", body["request"]!["path"]!.GetValue<string>());
        Assert.Equal("?x=1", body["request"]!["queryString"]!.GetValue<string>());
    }

    [Fact]
    public async Task Conditional_responses_override_the_default_and_apply_their_headers()
    {
        await _client.CreateMockAsync("GET", "/m6/secure", "{\"data\":\"secret\"}", extra: new
        {
            responses = new[]
            {
                AdminApi.Rule("header.Authorization", "notExists", null, 401, "{\"error\":\"Token required\"}", priority: 0,
                    headers: [AdminApi.Header("WWW-Authenticate", "Bearer"), AdminApi.Header("X-Rule", "{{ upper 'r1' }}")])
            }
        });

        var anonymous = await _client.GetAsync("/m6/secure");
        var authed = new HttpRequestMessage(HttpMethod.Get, "/m6/secure");
        authed.Headers.Add("Authorization", "Bearer ok");
        var authedResponse = await _client.SendAsync(authed);

        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal("Bearer", anonymous.Headers.WwwAuthenticate.ToString());
        Assert.Equal("R1", anonymous.Headers.GetValues("X-Rule").Single());
        Assert.Equal(HttpStatusCode.OK, authedResponse.StatusCode);
        Assert.Equal("{\"data\":\"secret\"}", await authedResponse.Content.ReadAsStringAsync());
        Assert.False(authedResponse.Headers.Contains("X-Rule"));
    }

    [Fact]
    public async Task Default_response_carries_headers_and_templates_too()
    {
        await _client.CreateMockAsync("POST", "/m7/transfer", "{\"from\":\"default\",\"echo\":\"{{ request.body.accountType }}\"}",
            statusCode: 202,
            defaultHeaders: [AdminApi.Header("X-Default", "d-{{ request.body.accountType }}")],
            extra: new
            {
                responses = new[]
                {
                    AdminApi.Rule("body.accountType", "equals", "SAVINGS", 200, "{\"from\":\"savings\"}")
                }
            });

        var savings = await _client.PostAsync("/m7/transfer", JsonBody("{\"accountType\":\"SAVINGS\"}"));
        var other = await _client.PostAsync("/m7/transfer", JsonBody("{\"accountType\":\"CHECKING\"}"));

        Assert.Equal("{\"from\":\"savings\"}", await savings.Content.ReadAsStringAsync());
        Assert.False(savings.Headers.Contains("X-Default"));
        Assert.Equal(HttpStatusCode.Accepted, other.StatusCode);
        Assert.Equal("{\"from\":\"default\",\"echo\":\"CHECKING\"}", await other.Content.ReadAsStringAsync());
        Assert.Equal("d-CHECKING", other.Headers.GetValues("X-Default").Single());
    }

    [Fact]
    public async Task Sequential_mocks_cycle_through_steps_ignore_rules_and_can_be_reset()
    {
        var id = await _client.CreateMockAsync("GET", "/m8/job", "{\"ignored\":true}", extra: new
        {
            isSequential = true,
            responses = new[]
            {
                AdminApi.Rule("method", "equals", "GET", 500, "{\"rule\":\"must not fire\"}"),
                AdminApi.Step(0, 201, "{\"step\":1}"),
                AdminApi.Step(1, 202, "{\"step\":2}"),
                AdminApi.Step(2, 203, "{\"step\":3}")
            }
        });

        var codes = new List<int>();
        for (var i = 0; i < 4; i++)
            codes.Add((int)(await _client.GetAsync("/m8/job")).StatusCode);

        await _client.PostAsync($"/_admin/mocks/{id}/sequence/reset", null);
        var afterReset = await _client.GetAsync("/m8/job");

        Assert.Equal([201, 202, 203, 201], codes);
        Assert.Equal(HttpStatusCode.Created, afterReset.StatusCode);
        Assert.Equal("{\"step\":1}", await afterReset.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Sequential_mock_without_steps_serves_the_default()
    {
        await _client.CreateMockAsync("GET", "/m8b/empty", "{\"default\":true}", extra: new { isSequential = true });

        Assert.Equal("{\"default\":true}", await _client.GetStringAsync("/m8b/empty"));
    }

    [Fact]
    public async Task Templates_see_route_parameters_query_and_body()
    {
        await _client.CreateMockAsync("POST", "/m9/items/{id}",
            "{\"id\":\"{{ request.route.id }}\",\"q\":\"{{ request.query.v }}\",\"name\":\"{{ request.body.name }}\",\"path\":\"{{$request.path}}\"}");

        var response = await _client.PostAsync("/m9/items/77?v=q1", JsonBody("{\"name\":\"widget\"}"));

        Assert.Equal("{\"id\":\"77\",\"q\":\"q1\",\"name\":\"widget\",\"path\":\"/m9/items/77\"}",
            await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Data_buckets_of_the_collection_are_available_to_templates()
    {
        var collectionId = await _client.CreateCollectionAsync("m10-buckets");
        await _client.PostJsonAsync($"/_admin/collections/{collectionId}/data-buckets",
            new { name = "persons", data = "[{\"name\":\"Ada\"}]" });
        await _client.CreateMockAsync("GET", "/m10/person", "{\"name\":\"{{ persons[0].name }}\"}", collectionId: collectionId);

        Assert.Equal("{\"name\":\"Ada\"}", await _client.GetStringAsync("/m10/person"));
    }

    [Fact]
    public async Task Every_request_is_logged_with_match_status()
    {
        await _client.CreateMockAsync("GET", "/m11/logged", "{}");

        await _client.GetAsync("/m11/logged");
        await _client.GetAsync("/m11/not-there");

        var logs = (await _client.GetJsonAsync("/_admin/logs?route=/m11/"))["data"]!.AsArray();
        var byRoute = logs.ToDictionary(l => l!["route"]!.GetValue<string>(), l => l!["isMatched"]!.GetValue<bool>());

        Assert.True(byRoute["/m11/logged"]);
        Assert.False(byRoute["/m11/not-there"]);
    }

    [Fact]
    public async Task Admin_and_framework_paths_are_not_treated_as_mocks()
    {
        var response = await _client.GetAsync("/_admin/does-not-exist");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
