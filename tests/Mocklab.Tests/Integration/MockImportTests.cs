using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Mocklab.Tests.Integration;

/// <summary>
/// cURL and OpenAPI import endpoints. The cURL path replays the request against a stubbed HttpClient,
/// so the test controls both what goes out and what comes back.
/// </summary>
public class MockImportTests : IClassFixture<MocklabWebAppFactory>
{
    private readonly StubHttpHandler _http = new();
    private readonly HttpClient _client;

    public MockImportTests(MocklabWebAppFactory factory)
    {
        _client = factory
            .WithWebHostBuilder(b => b.ConfigureTestServices(s =>
                s.AddSingleton<IHttpClientFactory>(new StubHttpClientFactory(_http))))
            .CreateClient();
    }

    private Task<HttpResponseMessage> ImportCurlAsync(string curl) =>
        _client.PostAsJsonAsync("/_admin/mocks/import/curl", new { curl }, AdminApi.Json);

    private Task<HttpResponseMessage> ImportOpenApiAsync(string openApiJson) =>
        _client.PostAsJsonAsync("/_admin/mocks/import/openapi", new { openApiJson }, AdminApi.Json);

    // ───────────────────────────── cURL ─────────────────────────────

    [Fact]
    public async Task Curl_import_replays_the_request_and_stores_the_real_response_as_default()
    {
        _http.Respond = _ => StubHttpHandler.Json(HttpStatusCode.Created, "{\"id\": 7}");

        var response = await ImportCurlAsync(
            "curl -X POST 'https://upstream.example/i1/orders?expand=items' " +
            "-H 'Authorization: Bearer t0k' -H 'Content-Type: application/json' " +
            "--data-raw '{\"sku\": \"A1\"}'");
        var text = await response.Content.ReadAsStringAsync();

        Assert.True(response.StatusCode == HttpStatusCode.Created, text);
        var mock = JsonNode.Parse(text)!;
        Assert.Equal("POST", mock["httpMethod"]!.GetValue<string>());
        Assert.Equal("/i1/orders", mock["route"]!.GetValue<string>());
        Assert.Equal("?expand=items", mock["queryString"]!.GetValue<string>());
        Assert.Equal("{\"sku\": \"A1\"}", mock["requestBody"]!.GetValue<string>());
        Assert.StartsWith("Imported from cURL: POST upstream.example/i1/orders", mock["description"]!.GetValue<string>());

        var variant = Assert.Single(mock["responses"]!.AsArray());
        Assert.Equal("Default", variant!["kind"]!.GetValue<string>());
        Assert.Equal(201, variant["statusCode"]!.GetValue<int>());
        Assert.Equal("{\"id\": 7}", variant["responseBody"]!.GetValue<string>());
        Assert.Equal("application/json", variant["contentType"]!.GetValue<string>());

        // the outbound request mirrored the cURL command
        Assert.Equal(HttpMethod.Post, _http.LastRequest!.Method);
        Assert.Equal("https://upstream.example/i1/orders?expand=items", _http.LastRequest.RequestUri!.ToString());
        Assert.Equal("Bearer t0k", _http.LastRequest.Headers.GetValues("Authorization").Single());
        Assert.Equal("{\"sku\": \"A1\"}", _http.LastBody);

        // and the catch-all now serves it
        var served = await _client.PostAsJsonAsync("/i1/orders?expand=items", new { sku = "A1" });
        Assert.Equal(HttpStatusCode.Created, served.StatusCode);
        Assert.Equal("{\"id\": 7}", await served.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Curl_import_keeps_the_upstream_content_type_and_status()
    {
        _http.Respond = _ => StubHttpHandler.Json(HttpStatusCode.NotFound, "<missing/>", "text/xml");

        var mock = await (await ImportCurlAsync("curl https://upstream.example/i2/thing")).Content.ReadFromJsonAsync<JsonNode>();
        var variant = mock!["responses"]![0]!;

        Assert.Equal("GET", mock["httpMethod"]!.GetValue<string>());
        Assert.Null(mock["queryString"]?.GetValue<string>());
        Assert.Equal(404, variant["statusCode"]!.GetValue<int>());
        Assert.Equal("text/xml", variant["contentType"]!.GetValue<string>());
        Assert.Equal("<missing/>", variant["responseBody"]!.GetValue<string>());
    }

    [Fact]
    public async Task Curl_import_rejects_blank_commands_and_commands_without_a_url()
    {
        var blank = await ImportCurlAsync("   ");
        var noUrl = await ImportCurlAsync("curl -X GET -H 'A: b'");

        Assert.Equal(HttpStatusCode.BadRequest, blank.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, noUrl.StatusCode);
        Assert.Contains("No URL found", await noUrl.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Curl_import_refuses_a_duplicate_uncollected_method_and_route()
    {
        await _client.CreateMockAsync("GET", "/i3/dup", "{}");

        var response = await ImportCurlAsync("curl https://upstream.example/i3/dup");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("already exists", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Curl_import_reports_upstream_failures_as_bad_request()
    {
        _http.Respond = _ => throw new HttpRequestException("connection refused");

        var response = await ImportCurlAsync("curl https://upstream.example/i4/down");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Failed to execute request: connection refused", await response.Content.ReadAsStringAsync());
    }

    // ───────────────────────────── OpenAPI ─────────────────────────────

    private const string Spec = """
        {
          "openapi": "3.0.0",
          "paths": {
            "/i5/pets": {
              "parameters": [ { "name": "x", "in": "query" } ],
              "get": {
                "summary": "List pets",
                "responses": {
                  "500": { "description": "boom" },
                  "200": { "description": "ok", "content": { "application/json": { "example": { "pets": [1, 2] } } } }
                }
              },
              "post": {
                "operationId": "createPet",
                "responses": {
                  "201": { "description": "created", "content": { "text/plain": { "examples": { "a": { "value": "made" } } } } }
                }
              }
            },
            "/i5/pets/{id}": {
              "delete": { "responses": { "204": { "description": "gone" } } },
              "trace": { "responses": { "200": { "description": "unsupported verb" } } }
            }
          }
        }
        """;

    [Fact]
    public async Task OpenApi_import_creates_one_mock_per_supported_operation_using_the_first_2xx_response()
    {
        var response = await ImportOpenApiAsync(Spec);
        var text = await response.Content.ReadAsStringAsync();

        Assert.True(response.IsSuccessStatusCode, text);
        var result = JsonNode.Parse(text)!;
        Assert.Equal(3, result["importedCount"]!.GetValue<int>());

        var mocks = result["mocks"]!.AsArray().ToDictionary(
            m => $"{m!["httpMethod"]!.GetValue<string>()} {m["route"]!.GetValue<string>()}", m => m!);

        var list = mocks["GET /i5/pets"];
        Assert.Equal("List pets", list["description"]!.GetValue<string>());
        Assert.Equal(200, list["responses"]![0]!["statusCode"]!.GetValue<int>());
        Assert.Equal("application/json", list["responses"]![0]!["contentType"]!.GetValue<string>());
        Assert.Contains("\"pets\"", list["responses"]![0]!["responseBody"]!.GetValue<string>());

        var create = mocks["POST /i5/pets"];
        Assert.Equal("createPet", create["description"]!.GetValue<string>());
        Assert.Equal(201, create["responses"]![0]!["statusCode"]!.GetValue<int>());
        Assert.Equal("text/plain", create["responses"]![0]!["contentType"]!.GetValue<string>());
        Assert.Equal("made", create["responses"]![0]!["responseBody"]!.GetValue<string>());

        var delete = mocks["DELETE /i5/pets/{id}"];
        Assert.Equal(204, delete["responses"]![0]!["statusCode"]!.GetValue<int>());
        Assert.Equal("{}", delete["responses"]![0]!["responseBody"]!.GetValue<string>());

        Assert.DoesNotContain(mocks.Keys, k => k.StartsWith("TRACE"));

        var served = await _client.DeleteAsync("/i5/pets/42");
        Assert.Equal(HttpStatusCode.NoContent, served.StatusCode);
    }

    [Fact]
    public async Task OpenApi_import_skips_operations_that_already_exist_and_duplicates_within_the_spec()
    {
        await _client.CreateMockAsync("GET", "/i6/a", "{}");
        const string spec = """
            { "paths": { "/i6/a": { "get": {}, "GET": {} }, "/i6/b": { "get": {} } } }
            """;

        var first = JsonNode.Parse(await (await ImportOpenApiAsync(spec)).Content.ReadAsStringAsync())!;
        var second = JsonNode.Parse(await (await ImportOpenApiAsync(spec)).Content.ReadAsStringAsync())!;

        Assert.Equal(1, first["importedCount"]!.GetValue<int>());
        Assert.Equal("/i6/b", first["mocks"]![0]!["route"]!.GetValue<string>());
        Assert.Equal(0, second["importedCount"]!.GetValue<int>());
    }

    [Theory]
    [InlineData("", "cannot be empty")]
    [InlineData("{not json", "Invalid JSON")]
    [InlineData("{\"openapi\": \"3.0.0\"}", "No 'paths'")]
    [InlineData("{\"paths\": {\"/x\": {\"trace\": {}}}}", "No API endpoints")]
    public async Task OpenApi_import_rejects_unusable_documents(string spec, string expectedError)
    {
        var response = await ImportOpenApiAsync(spec);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(expectedError, await response.Content.ReadAsStringAsync());
    }
}
