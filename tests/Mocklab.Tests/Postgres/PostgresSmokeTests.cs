using System.Net;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Mocklab.Tests.Integration;
using Xunit.Abstractions;

namespace Mocklab.Tests.Postgres;

/// <summary>
/// The SQLite suite proves behaviour; this proves the PostgreSQL migration assembly and provider-specific storage
/// (JSON headers column, integer Kind ordering, timestamptz) work on a real server.
/// </summary>
[Collection(PostgresCollection.Name)]
public class PostgresSmokeTests(PostgresFixture pg, ITestOutputHelper output)
{
    /// <summary>
    /// xUnit 2 has no runtime skip; without a server the tests pass vacuously and say so in the output.
    /// Set MOCKLAB_PG_REQUIRED=1 (CI) to turn that into a failure instead.
    /// </summary>
    private PostgresWebAppFactory? Boot()
    {
        if (pg.SkipReason == null)
            return new PostgresWebAppFactory(pg.ConnectionString!);

        Assert.False(Environment.GetEnvironmentVariable("MOCKLAB_PG_REQUIRED") == "1", pg.SkipReason);
        output.WriteLine("SKIPPED: " + pg.SkipReason);
        return null;
    }

    [Fact]
    public async Task Migrations_apply_on_a_fresh_database_and_history_lives_in_the_mocklab_schema()
    {
        using var factory = Boot();
        if (factory == null) return;
        factory.CreateClient(); // triggers AutoMigrate

        var applied = await factory.WithDbAsync(async db =>
            await db.Database.SqlQueryRaw<string>("SELECT \"MigrationId\" AS \"Value\" FROM mocklab.\"__EFMigrationsHistory\"").ToListAsync());
        var pending = await factory.WithDbAsync(async db => (await db.Database.GetPendingMigrationsAsync()).ToList());

        var only = Assert.Single(applied);
        Assert.EndsWith("_InitialCreate", only);
        Assert.Empty(pending);
    }

    [Fact]
    public async Task Responses_with_headers_conditionals_and_steps_round_trip_and_are_served()
    {
        using var factory = Boot();
        if (factory == null) return;
        var client = factory.CreateClient();
        var prefix = $"/pg{Guid.NewGuid():N}";

        var id = await client.CreateMockAsync("GET", $"{prefix}/items/{{id}}", "{\"id\": {{ request.route.id }}}",
            defaultHeaders: [AdminApi.Header("X-Default", "yes")],
            extra: new
            {
                responses = new object[]
                {
                    AdminApi.Step(1, 503, "{}"),
                    AdminApi.Rule("route.id", "equals", "0", 404, "{\"missing\": true}", headers: [AdminApi.Header("X-Rule", "hit")]),
                    AdminApi.Step(0, 500, "{}")
                }
            });

        var stored = await client.GetJsonAsync($"/_admin/mocks/{id}");
        Assert.Equal(["Default", "Conditional", "Step", "Step"],
            stored["responses"]!.AsArray().Select(r => r!["kind"]!.GetValue<string>()).ToArray());
        Assert.Equal([0, 0, 0, 1], stored["responses"]!.AsArray().Select(r => r!["order"]!.GetValue<int>()).ToArray());
        Assert.Equal("yes", stored["responses"]![0]!["headers"]![0]!["value"]!.GetValue<string>());
        Assert.NotNull(stored["createdAt"]?.GetValue<DateTime?>());

        var missing = await client.GetAsync($"{prefix}/items/0");
        var found = await client.GetAsync($"{prefix}/items/7");

        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal("hit", missing.Headers.GetValues("X-Rule").Single());
        Assert.Equal("yes", found.Headers.GetValues("X-Default").Single());
        Assert.Equal("{\"id\": 7}", await found.Content.ReadAsStringAsync());

        var export = await client.PostJsonAsync($"/_admin/collections/import", new
        {
            formatVersion = 2,
            collection = new { name = $"pg-{prefix}" },
            mocks = new[] { JsonNode.Parse(stored.ToJsonString())!.AsObject().Also(o => { o.Remove("id"); o.Remove("collectionId"); o["route"] = $"{prefix}/imported"; }) }
        });
        Assert.Equal(1, export["importedCount"]!.GetValue<int>());
    }
}

internal static class JsonObjectExtensions
{
    public static JsonObject Also(this JsonObject o, Action<JsonObject> action)
    {
        action(o);
        return o;
    }
}
