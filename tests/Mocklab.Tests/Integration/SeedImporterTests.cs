using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Mocklab.Host.Models;
using Mocklab.Host.Services;

namespace Mocklab.Tests.Integration;

/// <summary>
/// The startup seed path (ICollectionTransferService with SkipIfCollectionExists) must accept the legacy export
/// format that existing seed files use and be idempotent by collection name.
/// </summary>
public class SeedImporterTests(MocklabWebAppFactory factory) : IClassFixture<MocklabWebAppFactory>
{
    private const string LegacySeedJson = """
        {
          "collection": { "name": "seed-users", "description": "d", "color": "#112233" },
          "folders": [
            { "name": "Root", "color": null, "parentFolderIndex": -1 },
            { "name": "Child", "color": "#abcdef", "parentFolderIndex": 0 }
          ],
          "mocks": [
            {
              "httpMethod": "get",
              "route": "/seed/users/{id}",
              "statusCode": 200,
              "responseBody": "{\"id\":\"{{ request.route.id }}\"}",
              "contentType": "application/json",
              "folderIndex": 1,
              "rules": [
                {
                  "conditionField": "route.id",
                  "conditionOperator": "equals",
                  "conditionValue": "0",
                  "statusCode": 404,
                  "responseBody": "{\"error\":\"none\"}",
                  "priority": 0,
                  "responseHeaders": [ { "key": "X-Seed", "value": "yes" }, { "key": "  ", "value": "ignored" } ]
                }
              ]
            },
            {
              "httpMethod": "GET",
              "route": "/seed/poll",
              "isSequential": true,
              "sequenceItems": [
                { "order": 0, "statusCode": 202, "responseBody": "{\"s\":1}" },
                { "order": 1, "statusCode": 200, "responseBody": "{\"s\":2}", "delayMs": 1 }
              ]
            }
          ]
        }
        """;

    private async Task<CollectionImportResult> ImportAsync(string json)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var importer = scope.ServiceProvider.GetRequiredService<ICollectionTransferService>();
        using var doc = JsonDocument.Parse(json);
        return await importer.ImportAsync(doc.RootElement, new CollectionImportOptions { SkipIfCollectionExists = true, Source = "test.json" });
    }

    [Fact]
    public async Task Imports_folders_mocks_and_responses_then_skips_on_rerun()
    {
        var first = await ImportAsync(LegacySeedJson);
        var second = await ImportAsync(LegacySeedJson);

        Assert.False(first.Skipped);
        Assert.Equal(2, first.ImportedCount);
        Assert.True(second.Skipped);
        Assert.Contains("already exists", second.SkipReason);

        var (folderCount, childHasParent, ruleHeaderKeys, stepCount) = await factory.WithDbAsync(async db =>
        {
            var collection = await db.MockCollections.Include(c => c.Folders).SingleAsync(c => c.Name == "seed-users");
            var child = collection.Folders.Single(f => f.Name == "Child");
            var root = collection.Folders.Single(f => f.Name == "Root");
            var mock = await db.MockResponses.Include(m => m.Responses).SingleAsync(m => m.Route == "/seed/users/{id}");
            var rule = mock.Responses.Single(r => r.Kind == ResponseKind.Conditional);
            var steps = await db.ResponseVariants.CountAsync(r => r.Kind == ResponseKind.Step && r.MockResponse!.Route == "/seed/poll");
            return (collection.Folders.Count, child.ParentFolderId == root.Id && mock.FolderId == child.Id, rule.Headers.Select(h => h.Key).ToList(), steps);
        });

        Assert.Equal(2, folderCount);
        Assert.True(childHasParent);
        Assert.Equal(["X-Seed"], ruleHeaderKeys);
        Assert.Equal(2, stepCount);

        var client = factory.CreateClient();
        var missing = await client.GetAsync("/seed/users/0");
        var found = await client.GetAsync("/seed/users/5");
        Assert.Equal(404, (int)missing.StatusCode);
        Assert.Equal("yes", missing.Headers.GetValues("X-Seed").Single());
        Assert.Equal("{\"id\":\"5\"}", await found.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Documents_without_collection_or_mocks_are_skipped_not_failed()
    {
        var noCollection = await ImportAsync("""{ "mocks": [] }""");
        var noMocks = await ImportAsync("""{ "collection": { "name": "seed-empty" } }""");
        var notAnObject = await ImportAsync("""[1, 2, 3]""");

        Assert.True(noCollection.Skipped);
        Assert.True(noMocks.Skipped);
        Assert.True(notAnObject.Skipped);
    }


    [Fact]
    public async Task Skips_and_counts_mocks_that_fail_validation()
    {
        const string json = """
            {
              "collection": { "name": "seed-invalid" },
              "mocks": [
                { "httpMethod": "GET", "route": "/seed-invalid/ok", "responses": [ { "kind": "Default", "statusCode": 200, "responseBody": "{}" } ] },
                { "httpMethod": "GET", "route": "/seed-invalid/two-defaults", "responses": [
                    { "kind": "Default", "statusCode": 200, "responseBody": "{}" },
                    { "kind": "Default", "statusCode": 500, "responseBody": "{}" } ] },
                { "httpMethod": "GET", "route": "/seed-invalid/no-field", "responses": [
                    { "kind": "Default", "statusCode": 200, "responseBody": "{}" },
                    { "kind": "Conditional", "statusCode": 500, "responseBody": "{}" } ] }
              ]
            }
            """;

        var result = await ImportAsync(json);

        Assert.False(result.Skipped);
        Assert.Equal(1, result.ImportedCount);
        Assert.Equal(2, result.SkippedInvalid);
        Assert.Equal(0, result.SkippedDuplicates);
        var routes = await factory.WithDbAsync(db => db.MockResponses
            .Where(m => m.Route.StartsWith("/seed-invalid/")).Select(m => m.Route).ToListAsync());
        Assert.Equal(["/seed-invalid/ok"], routes);
    }
}
