using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;

namespace Mocklab.Tests.Integration;

/// <summary>
/// Folder tree rules: creation under a collection, re-parenting, and what happens to mocks and children on delete.
/// </summary>
public class FolderAdminTests(MocklabWebAppFactory factory) : IClassFixture<MocklabWebAppFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Folders_are_listed_flat_with_parent_ids_and_mock_counts()
    {
        var collection = await _client.CreateCollectionAsync("f1");
        var root = await _client.CreateFolderAsync(collection, "root");
        var child = await _client.CreateFolderAsync(collection, "child", root);
        await _client.CreateMockAsync("GET", "/f1/a", "{}", collectionId: collection, extra: new { folderId = child });

        var folders = (await _client.GetJsonAsync($"/_admin/collections/{collection}/folders")).AsArray()
            .ToDictionary(f => f!["name"]!.GetValue<string>(), f => f!);

        Assert.Null(folders["root"]["parentFolderId"]?.GetValue<int?>());
        Assert.Equal(root, folders["child"]["parentFolderId"]!.GetValue<int>());
        Assert.Equal(0, folders["root"]["mockCount"]!.GetValue<int>());
        Assert.Equal(1, folders["child"]["mockCount"]!.GetValue<int>());

        var withFolders = (await _client.GetJsonAsync("/_admin/collections?includeFolders=true")).AsArray()
            .Single(c => c!["id"]!.GetValue<int>() == collection)!;
        Assert.Equal(2, withFolders["folders"]!.AsArray().Count);
        Assert.Equal(1, withFolders["mockCount"]!.GetValue<int>());
    }

    [Fact]
    public async Task Parent_must_exist_in_the_same_collection()
    {
        var a = await _client.CreateCollectionAsync("f2a");
        var b = await _client.CreateCollectionAsync("f2b");
        var folderInB = await _client.CreateFolderAsync(b, "in-b");

        var crossCollection = await _client.PostAsJsonAsync($"/_admin/collections/{a}/folders", new { name = "x", parentFolderId = folderInB });
        var missingParent = await _client.PostAsJsonAsync($"/_admin/collections/{a}/folders", new { name = "x", parentFolderId = 999999 });
        var missingCollection = await _client.PostAsJsonAsync("/_admin/collections/999999/folders", new { name = "x" });

        Assert.Equal(HttpStatusCode.BadRequest, crossCollection.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, missingParent.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missingCollection.StatusCode);
    }

    [Fact]
    public async Task Update_renames_recolors_and_reparents_within_the_collection()
    {
        var collection = await _client.CreateCollectionAsync("f3");
        var other = await _client.CreateCollectionAsync("f3-other");
        var root = await _client.CreateFolderAsync(collection, "root");
        var folder = await _client.CreateFolderAsync(collection, "leaf");
        var foreign = await _client.CreateFolderAsync(other, "foreign");

        var moved = await _client.PutJsonAsync($"/_admin/folders/{folder}", new { name = "renamed", color = "#fff", parentFolderId = root });
        Assert.Equal("renamed", moved["name"]!.GetValue<string>());
        Assert.Equal("#fff", moved["color"]!.GetValue<string>());
        Assert.Equal(root, moved["parentFolderId"]!.GetValue<int>());
        Assert.NotNull(moved["updatedAt"]?.GetValue<DateTime?>());

        var detached = await _client.PutJsonAsync($"/_admin/folders/{folder}", new { name = "renamed", parentFolderId = (int?)null });
        Assert.Null(detached["parentFolderId"]?.GetValue<int?>());

        var selfParent = await _client.PutAsJsonAsync($"/_admin/folders/{folder}", new { name = "x", parentFolderId = folder });
        var foreignParent = await _client.PutAsJsonAsync($"/_admin/folders/{folder}", new { name = "x", parentFolderId = foreign });
        var unknown = await _client.PutAsJsonAsync("/_admin/folders/999999", new { name = "x" });

        Assert.Equal(HttpStatusCode.BadRequest, selfParent.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, foreignParent.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    [Fact]
    public async Task Delete_keeps_mocks_and_children_by_default_but_detaches_them()
    {
        var collection = await _client.CreateCollectionAsync("f4");
        var root = await _client.CreateFolderAsync(collection, "root");
        var child = await _client.CreateFolderAsync(collection, "child", root);
        var mock = await _client.CreateMockAsync("GET", "/f4/kept", "{\"kept\": true}", collectionId: collection, extra: new { folderId = root });

        var response = await _client.DeleteAsync($"/_admin/folders/{root}");
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var mockAfter = await _client.GetJsonAsync($"/_admin/mocks/{mock}");
        Assert.Null(mockAfter["folderId"]?.GetValue<int?>());
        Assert.Equal(collection, mockAfter["collectionId"]!.GetValue<int>());

        var folders = (await _client.GetJsonAsync($"/_admin/collections/{collection}/folders")).AsArray();
        var remaining = Assert.Single(folders);
        Assert.Equal(child, remaining!["id"]!.GetValue<int>());
        Assert.Null(remaining["parentFolderId"]?.GetValue<int?>());

        Assert.Equal("{\"kept\": true}", await _client.GetStringAsync("/f4/kept"));
    }

    [Fact]
    public async Task Delete_with_deleteMocks_removes_the_mocks_and_their_responses()
    {
        var collection = await _client.CreateCollectionAsync("f5");
        var folder = await _client.CreateFolderAsync(collection, "doomed");
        var mock = await _client.CreateMockAsync("GET", "/f5/gone", "{}", collectionId: collection,
            extra: new { folderId = folder, responses = new[] { AdminApi.Step(0, 500, "{}") } });

        var response = await _client.DeleteAsync($"/_admin/folders/{folder}?deleteMocks=true");
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/_admin/mocks/{mock}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/f5/gone")).StatusCode);
        var orphans = await factory.WithDbAsync(db => db.ResponseVariants.CountAsync(v => v.MockResponseId == mock));
        Assert.Equal(0, orphans);

        Assert.Equal(HttpStatusCode.NotFound, (await _client.DeleteAsync($"/_admin/folders/{folder}")).StatusCode);
    }
}
