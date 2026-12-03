using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Mocklab.Tests.Integration;

/// <summary>
/// Export → import → export must be lossless for folders (including nesting), mocks and all response kinds.
/// Import must also understand the legacy (format version 1) document shape that existing seed files use.
/// </summary>
public class CollectionRoundTripTests(MocklabWebAppFactory factory) : IClassFixture<MocklabWebAppFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Export_import_export_is_lossless()
    {
        var collectionId = await _client.CreateCollectionAsync("rt-source");
        var reports = await _client.CreateFolderAsync(collectionId, "Reports");
        var summary = await _client.CreateFolderAsync(collectionId, "Summary", parentFolderId: reports);

        await _client.CreateMockAsync("GET", "/rt/plain", "{\"plain\":true}", collectionId: collectionId,
            extra: new { description = "plain", queryString = "?a=1", requestBody = (string?)null });
        await _client.CreateMockAsync("POST", "/rt/ruled", "{\"default\":true}", statusCode: 201, collectionId: collectionId,
            defaultHeaders: [AdminApi.Header("X-Def", "d")], extra: new
            {
                folderId = summary,
                responses = new[]
                {
                    AdminApi.Rule("header.X", "exists", null, 418, "{\"r\":1}", priority: 0, delayMs: 3,
                        headers: [AdminApi.Header("X-A", "1"), AdminApi.Header("X-B", "2")])
                }
            });
        await _client.CreateMockAsync("GET", "/rt/seq", "{}", collectionId: collectionId, extra: new
        {
            folderId = reports,
            isSequential = true,
            responses = new[] { AdminApi.Step(0, 200, "{\"s\":1}", delayMs: 10), AdminApi.Step(1, 503, "{\"s\":2}") }
        });

        var firstExport = (await _client.PostJsonAsync($"/_admin/collections/{collectionId}/export", new { })).AsObject();

        var importPayload = JsonNode.Parse(firstExport.ToJsonString())!.AsObject();
        importPayload["collection"]!["name"] = "rt-imported";
        var imported = await _client.PostJsonAsync("/_admin/collections/import", importPayload);
        var importedId = imported["collectionId"]!.GetValue<int>();

        var secondExport = (await _client.PostJsonAsync($"/_admin/collections/{importedId}/export", new { })).AsObject();

        Assert.Equal(2, firstExport["formatVersion"]!.GetValue<int>());
        Assert.Equal(3, imported["importedCount"]!.GetValue<int>());
        Assert.Equal(Canonical(firstExport["folders"]!), Canonical(secondExport["folders"]!));
        Assert.Equal(Canonical(firstExport["mocks"]!), Canonical(secondExport["mocks"]!));

        // The imported copy must also behave like the source at runtime.
        var request = new HttpRequestMessage(HttpMethod.Post, "/rt/ruled");
        request.Headers.Add("X", "1");
        var response = await _client.SendAsync(request);
        Assert.Equal(418, (int)response.StatusCode);
        Assert.Equal("1", response.Headers.GetValues("X-A").Single());
    }

    [Fact]
    public async Task Legacy_format_is_converted_catch_all_rule_becomes_the_default()
    {
        var payload = new
        {
            collection = new { name = "rt-legacy" },
            mocks = new object[]
            {
                new
                {
                    httpMethod = "POST",
                    route = "/rt-legacy/transfer",
                    statusCode = 200,
                    responseBody = "{\"unreachable\":true}",
                    delayMs = 7,
                    rules = new object[]
                    {
                        new { conditionField = "body.type", conditionOperator = "equals", conditionValue = "A", statusCode = 201, responseBody = "{\"a\":1}", priority = 0,
                              responseHeaders = new[] { new { key = "X-A", value = "1" } } },
                        new { conditionField = "", conditionOperator = "equals", statusCode = 202, responseBody = "{\"catch\":\"all\"}", priority = 1,
                              responseHeaders = new[] { new { key = "X-Catch", value = "yes" } } },
                        new { conditionField = "body.type", conditionOperator = "equals", conditionValue = "B", statusCode = 203, responseBody = "{\"b\":1}", priority = 2 }
                    }
                },
                new
                {
                    httpMethod = "GET",
                    route = "/rt-legacy/plain",
                    statusCode = 204,
                    responseBody = "",
                    contentType = "text/plain",
                    isSequential = true,
                    delayMs = 5,
                    sequenceItems = new object[]
                    {
                        new { order = 0, statusCode = 200, responseBody = "{\"s\":1}", delayMs = 1 },
                        new { order = 1, statusCode = 500, responseBody = "{\"s\":2}" }
                    }
                }
            }
        };

        var imported = await _client.PostJsonAsync("/_admin/collections/import", payload);
        var export = (await _client.PostJsonAsync($"/_admin/collections/{imported["collectionId"]!.GetValue<int>()}/export", new { })).AsObject();
        var mocks = export["mocks"]!.AsArray().ToDictionary(m => m!["route"]!.GetValue<string>(), m => m!["responses"]!.AsArray());

        var transfer = mocks["/rt-legacy/transfer"];
        var theDefault = transfer.Single(r => r!["kind"]!.GetValue<string>() == "Default")!;
        var conditionals = transfer.Where(r => r!["kind"]!.GetValue<string>() == "Conditional").ToList();
        Assert.Equal(202, theDefault["statusCode"]!.GetValue<int>());
        Assert.Equal("{\"catch\":\"all\"}", theDefault["responseBody"]!.GetValue<string>());
        Assert.Equal(7, theDefault["delayMs"]!.GetValue<int>());
        Assert.Equal("X-Catch", theDefault["headers"]!.AsArray().Single()!["key"]!.GetValue<string>());
        Assert.Single(conditionals); // the rule behind the catch-all was unreachable and is dropped
        Assert.Equal("A", conditionals[0]!["conditionValue"]!.GetValue<string>());
        Assert.Equal(7, conditionals[0]!["delayMs"]!.GetValue<int>()); // rules inherited the mock-level delay
        Assert.Equal("X-A", conditionals[0]!["headers"]!.AsArray().Single()!["key"]!.GetValue<string>());

        var plain = mocks["/rt-legacy/plain"];
        var plainDefault = plain.Single(r => r!["kind"]!.GetValue<string>() == "Default")!;
        var steps = plain.Where(r => r!["kind"]!.GetValue<string>() == "Step").OrderBy(r => r!["order"]!.GetValue<int>()).ToList();
        Assert.Equal(204, plainDefault["statusCode"]!.GetValue<int>());
        Assert.Equal("text/plain", plainDefault["contentType"]!.GetValue<string>());
        Assert.Equal([1, 5], steps.Select(s => s!["delayMs"]!.GetValue<int>())); // step delay wins, else mock-level delay
    }

    [Fact]
    public async Task Import_skips_duplicate_method_and_route_pairs_within_the_file()
    {
        var payload = new
        {
            collection = new { name = "rt-dups" },
            mocks = new[]
            {
                new { httpMethod = "get", route = " /rt/dup ", responseBody = "{\"first\":true}" },
                new { httpMethod = "GET", route = "/rt/dup", responseBody = "{\"second\":true}" }
            }
        };

        var result = await _client.PostJsonAsync("/_admin/collections/import", payload);

        Assert.Equal(1, result["importedCount"]!.GetValue<int>());
        Assert.Equal(1, result["skippedDuplicates"]!.GetValue<int>());
    }

    [Fact]
    public async Task Import_without_collection_or_mocks_is_a_bad_request()
    {
        var response = await _client.PostAsJsonAsync("/_admin/collections/import", new { mocks = Array.Empty<object>() }, AdminApi.Json);

        Assert.Equal(System.Net.HttpStatusCode.BadRequest, response.StatusCode);
    }

    /// <summary>Sorts by method+route (or folder name) so ordering differences between exports do not matter, then serializes.</summary>
    private static string Canonical(JsonNode node)
    {
        var ordered = node.AsArray()
            .Select(n => n!)
            .OrderBy(n => n["httpMethod"]?.GetValue<string>() ?? "")
            .ThenBy(n => n["route"]?.GetValue<string>() ?? n["name"]?.GetValue<string>() ?? "")
            .Select(n => JsonNode.Parse(n.ToJsonString())!)
            .ToArray();
        return JsonSerializer.Serialize(new JsonArray(ordered));
    }
}
