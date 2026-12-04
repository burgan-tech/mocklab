using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;

namespace Mocklab.Tests.Integration;

/// <summary>
/// Data buckets: CRUD under a collection, JSON validation, uniqueness, export shapes and cascade on collection delete.
/// </summary>
public class DataBucketAdminTests(MocklabWebAppFactory factory) : IClassFixture<MocklabWebAppFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    private static string Buckets(int collectionId) => $"/_admin/collections/{collectionId}/data-buckets";

    [Fact]
    public async Task Create_list_and_get_expose_data_only_on_the_detail_and_export_views()
    {
        var collection = await _client.CreateCollectionAsync("b1");

        var created = await _client.PostAsJsonAsync(Buckets(collection), new { name = " users ", description = " people ", data = "[{\"id\": 1}]" });
        var createdText = await created.Content.ReadAsStringAsync();
        Assert.True(created.StatusCode == HttpStatusCode.Created, createdText);
        var bucketId = JsonNode.Parse(createdText)!["id"]!.GetValue<int>();
        Assert.EndsWith($"{Buckets(collection)}/{bucketId}", created.Headers.Location!.ToString());

        var list = (await _client.GetJsonAsync(Buckets(collection))).AsArray();
        var row = Assert.Single(list)!;
        Assert.Equal("users", row["name"]!.GetValue<string>());
        Assert.Equal("people", row["description"]!.GetValue<string>());
        Assert.Null(row["data"]);

        var detail = await _client.GetJsonAsync($"{Buckets(collection)}/{bucketId}");
        Assert.Equal("[{\"id\": 1}]", detail["data"]!.GetValue<string>());

        var exportOne = await _client.GetJsonAsync($"{Buckets(collection)}/{bucketId}/export");
        Assert.Equal("[{\"id\": 1}]", exportOne["data"]!.GetValue<string>());

        var exportAll = await _client.GetJsonAsync($"{Buckets(collection)}/export");
        Assert.Equal("users", exportAll["dataBuckets"]![0]!["name"]!.GetValue<string>());
        Assert.Equal("[{\"id\": 1}]", exportAll["dataBuckets"]![0]!["data"]!.GetValue<string>());
    }

    [Fact]
    public async Task Data_must_be_a_json_array_or_object_and_defaults_to_an_empty_array()
    {
        var collection = await _client.CreateCollectionAsync("b2");

        var noData = await _client.PostJsonAsync(Buckets(collection), new { name = "empty" });
        var detail = await _client.GetJsonAsync($"{Buckets(collection)}/{noData["id"]!.GetValue<int>()}");
        Assert.Equal("[]", detail["data"]!.GetValue<string>());

        var broken = await _client.PostAsJsonAsync(Buckets(collection), new { name = "broken", data = "{not json" });
        var scalar = await _client.PostAsJsonAsync(Buckets(collection), new { name = "scalar", data = "42" });
        var noName = await _client.PostAsJsonAsync(Buckets(collection), new { name = "  ", data = "[]" });

        Assert.Equal(HttpStatusCode.BadRequest, broken.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, scalar.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, noName.StatusCode);
        Assert.Contains("valid JSON", await scalar.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Names_are_unique_per_collection_on_create_and_update()
    {
        var collection = await _client.CreateCollectionAsync("b3");
        var other = await _client.CreateCollectionAsync("b3-other");
        await _client.PostJsonAsync(Buckets(collection), new { name = "taken" });
        var second = await _client.PostJsonAsync(Buckets(collection), new { name = "free" });
        await _client.PostJsonAsync(Buckets(other), new { name = "taken" }); // same name elsewhere is fine

        var duplicate = await _client.PostAsJsonAsync(Buckets(collection), new { name = "taken" });
        var renameOntoTaken = await _client.PutAsJsonAsync($"{Buckets(collection)}/{second["id"]!.GetValue<int>()}", new { name = "taken" });
        var renameToSelf = await _client.PutAsJsonAsync($"{Buckets(collection)}/{second["id"]!.GetValue<int>()}", new { name = "free", data = "{}" });

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, renameOntoTaken.StatusCode);
        Assert.Equal(HttpStatusCode.OK, renameToSelf.StatusCode);
    }

    [Fact]
    public async Task Update_and_delete_are_scoped_to_the_owning_collection()
    {
        var owner = await _client.CreateCollectionAsync("b4");
        var stranger = await _client.CreateCollectionAsync("b4-stranger");
        var bucket = (await _client.PostJsonAsync(Buckets(owner), new { name = "mine", data = "[]" }))["id"]!.GetValue<int>();

        var updated = await _client.PutJsonAsync($"{Buckets(owner)}/{bucket}", new { name = "mine2", description = "d", data = "{\"k\": 1}" });
        Assert.Equal("mine2", updated["name"]!.GetValue<string>());
        Assert.NotNull(updated["updatedAt"]?.GetValue<DateTime?>());
        Assert.Equal("{\"k\": 1}", (await _client.GetJsonAsync($"{Buckets(owner)}/{bucket}"))["data"]!.GetValue<string>());

        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"{Buckets(stranger)}/{bucket}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.PutAsJsonAsync($"{Buckets(stranger)}/{bucket}", new { name = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.DeleteAsync($"{Buckets(stranger)}/{bucket}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync(Buckets(999999))).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"{Buckets(owner)}/{bucket}")).StatusCode);
        Assert.Empty((await _client.GetJsonAsync(Buckets(owner))).AsArray());
    }

    [Fact]
    public async Task Deleting_the_collection_removes_its_buckets()
    {
        var collection = await _client.CreateCollectionAsync("b5");
        var bucket = (await _client.PostJsonAsync(Buckets(collection), new { name = "doomed" }))["id"]!.GetValue<int>();

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"/_admin/collections/{collection}")).StatusCode);

        var remaining = await factory.WithDbAsync(db => db.DataBuckets.CountAsync(b => b.Id == bucket));
        Assert.Equal(0, remaining);
    }
}
