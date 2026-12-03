using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;

namespace Mocklab.Tests.Integration;

/// <summary>
/// Collection CRUD and the two delete strategies (detach vs. delete mocks).
/// </summary>
public class CollectionAdminTests(MocklabWebAppFactory factory) : IClassFixture<MocklabWebAppFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task List_includes_mock_counts_and_detail_includes_mocks()
    {
        var id = await _client.CreateCollectionAsync("c1");
        await _client.CreateMockAsync("GET", "/c1/a", "{}", collectionId: id);
        await _client.CreateMockAsync("GET", "/c1/b", "{}", collectionId: id);

        var row = (await _client.GetJsonAsync("/_admin/collections")).AsArray().Single(c => c!["id"]!.GetValue<int>() == id)!;
        var detail = await _client.GetJsonAsync($"/_admin/collections/{id}");

        Assert.Equal(2, row["mockCount"]!.GetValue<int>());
        Assert.Equal(2, detail["mockResponses"]!.AsArray().Count);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/_admin/collections/999999")).StatusCode);
    }

    [Fact]
    public async Task Update_changes_name_description_and_color()
    {
        var id = await _client.CreateCollectionAsync("c2");

        var updated = await _client.PutJsonAsync($"/_admin/collections/{id}", new { name = "c2-renamed", description = "desc", color = "#000" });

        Assert.Equal("c2-renamed", updated["name"]!.GetValue<string>());
        Assert.Equal("desc", updated["description"]!.GetValue<string>());
        Assert.Equal("#000", updated["color"]!.GetValue<string>());
        Assert.NotNull(updated["updatedAt"]?.GetValue<DateTime?>());
        Assert.Equal(HttpStatusCode.NotFound, (await _client.PutAsJsonAsync("/_admin/collections/999999", new { name = "x" })).StatusCode);
    }

    [Fact]
    public async Task Delete_detaches_mocks_by_default_and_drops_folders()
    {
        var id = await _client.CreateCollectionAsync("c3");
        var folder = await _client.CreateFolderAsync(id, "f");
        var mock = await _client.CreateMockAsync("GET", "/c3/survivor", "{\"alive\": 1}", collectionId: id, extra: new { folderId = folder });

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"/_admin/collections/{id}")).StatusCode);

        var after = await _client.GetJsonAsync($"/_admin/mocks/{mock}");
        Assert.Null(after["collectionId"]?.GetValue<int?>());
        Assert.Null(after["folderId"]?.GetValue<int?>());
        Assert.Equal("{\"alive\": 1}", await _client.GetStringAsync("/c3/survivor"));

        var folders = await factory.WithDbAsync(db => db.MockFolders.CountAsync(f => f.Id == folder));
        Assert.Equal(0, folders);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.DeleteAsync($"/_admin/collections/{id}")).StatusCode);
    }

    [Fact]
    public async Task Delete_with_deleteMocks_removes_the_mocks_too()
    {
        var id = await _client.CreateCollectionAsync("c4");
        var mock = await _client.CreateMockAsync("GET", "/c4/victim", "{}", collectionId: id);

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"/_admin/collections/{id}?deleteMocks=true")).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/_admin/mocks/{mock}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/c4/victim")).StatusCode);
    }
}
