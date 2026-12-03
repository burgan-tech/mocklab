using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace Mocklab.Tests.Integration;

/// <summary>
/// bulk-update, clear, reset-all and the list filters of the mock admin API.
/// Uses its own factory instance because <c>clear</c> wipes the table.
/// </summary>
public class MockBulkOperationsTests : IAsyncLifetime
{
    private readonly MocklabWebAppFactory _factory = new();
    private HttpClient _client = null!;

    public Task InitializeAsync()
    {
        _client = _factory.CreateClient();
        return Task.CompletedTask;
    }

    public Task DisposeAsync()
    {
        _factory.Dispose();
        return Task.CompletedTask;
    }

    private async Task<HttpResponseMessage> BulkAsync(int[] mockIds, int? collectionId, int? folderId = null) =>
        await _client.PostAsJsonAsync("/_admin/mocks/bulk-update", new { mockIds, collectionId, folderId }, AdminApi.Json);

    [Fact]
    public async Task Bulk_update_moves_mocks_into_a_collection_and_folder_and_list_filters_see_them()
    {
        var collection = await _client.CreateCollectionAsync("bu1");
        var folder = await _client.CreateFolderAsync(collection, "f");
        var a = await _client.CreateMockAsync("GET", "/bu1/a", "{}");
        var b = await _client.CreateMockAsync("GET", "/bu1/b", "{}");

        var response = await BulkAsync([a, b], collection, folder);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, JsonNode.Parse(await response.Content.ReadAsStringAsync())!["updatedCount"]!.GetValue<int>());

        var inFolder = (await _client.GetJsonAsync($"/_admin/mocks?collectionId={collection}&folderId={folder}")).AsArray();
        Assert.Equal(2, inFolder.Count);

        // detach again: collectionId null also clears the folder
        Assert.Equal(HttpStatusCode.OK, (await BulkAsync([a], null)).StatusCode);
        var detached = await _client.GetJsonAsync($"/_admin/mocks/{a}");
        Assert.Null(detached["collectionId"]?.GetValue<int?>());
        Assert.Null(detached["folderId"]?.GetValue<int?>());
    }

    [Fact]
    public async Task Bulk_update_validates_ids_folder_and_duplicates_atomically()
    {
        var target = await _client.CreateCollectionAsync("bu2");
        var other = await _client.CreateCollectionAsync("bu2-other");
        var foreignFolder = await _client.CreateFolderAsync(other, "foreign");
        await _client.CreateMockAsync("GET", "/bu2/same", "{}", collectionId: target);
        var clash = await _client.CreateMockAsync("GET", "/bu2/same", "{}");
        var fine = await _client.CreateMockAsync("GET", "/bu2/fine", "{}");

        Assert.Equal(HttpStatusCode.BadRequest, (await BulkAsync([], target)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await BulkAsync([fine], null, foreignFolder)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await BulkAsync([fine], target, foreignFolder)).StatusCode);

        var duplicate = await BulkAsync([fine, clash], target);
        Assert.Equal(HttpStatusCode.BadRequest, duplicate.StatusCode);
        Assert.Contains("duplicate", await duplicate.Content.ReadAsStringAsync());

        // nothing moved, not even the mock that would have been fine
        Assert.Null((await _client.GetJsonAsync($"/_admin/mocks/{fine}"))["collectionId"]?.GetValue<int?>());
        Assert.Null((await _client.GetJsonAsync($"/_admin/mocks/{clash}"))["collectionId"]?.GetValue<int?>());
    }

    [Fact]
    public async Task Reset_all_restarts_every_sequence()
    {
        object[] steps = [AdminApi.Step(0, 201, "{\"step\": 0}"), AdminApi.Step(1, 202, "{\"step\": 1}")];
        await _client.CreateMockAsync("GET", "/bu3/one", "{}", extra: new { isSequential = true, responses = steps });
        await _client.CreateMockAsync("GET", "/bu3/two", "{}", extra: new { isSequential = true, responses = steps });
        await _client.GetAsync("/bu3/one");
        await _client.GetAsync("/bu3/two");

        Assert.Equal(HttpStatusCode.OK, (await _client.PostAsync("/_admin/mocks/sequence/reset-all", null)).StatusCode);

        Assert.Equal(HttpStatusCode.Created, (await _client.GetAsync("/bu3/one")).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await _client.GetAsync("/bu3/two")).StatusCode);
    }

    [Fact]
    public async Task Clear_deletes_every_mock_and_reports_the_count()
    {
        await _client.CreateMockAsync("GET", "/bu4/x", "{}");
        await _client.CreateMockAsync("GET", "/bu4/y", "{}");
        var before = (await _client.GetJsonAsync("/_admin/mocks")).AsArray().Count;

        var cleared = JsonNode.Parse(await (await _client.DeleteAsync("/_admin/mocks/clear")).Content.ReadAsStringAsync())!;

        Assert.Equal(before, cleared["deletedCount"]!.GetValue<int>());
        Assert.Empty((await _client.GetJsonAsync("/_admin/mocks")).AsArray());
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/bu4/x")).StatusCode);
    }
}
