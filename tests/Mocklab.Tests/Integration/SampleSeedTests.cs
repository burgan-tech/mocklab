using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Mocklab.Tests.Integration;

/// <summary>
/// Mocklab:SeedSampleData imports the embedded sample collection through the regular importer on an empty database.
/// </summary>
public class SampleSeedTests
{
    [Fact]
    public async Task Sample_collection_is_imported_and_served()
    {
        using var factory = new MocklabWebAppFactory();
        using var seeded = factory.WithWebHostBuilder(b => b.UseSetting("Mocklab:SeedSampleData", "true"));
        var client = seeded.CreateClient();

        var collections = await client.GetJsonAsync("/_admin/collections");
        var user = await client.GetAsync("/api/users/5");
        var missing = await client.GetAsync("/api/users/0");
        var created = await client.PostAsync("/api/users", new StringContent("{}", System.Text.Encoding.UTF8, "application/json"));

        Assert.Contains(collections.AsArray(), c => c!["name"]!.GetValue<string>() == "Sample");
        Assert.Equal("{\"id\": 5, \"name\": \"John Doe\", \"email\": \"john@example.com\"}", await user.Content.ReadAsStringAsync());
        Assert.Equal(404, (int)missing.StatusCode);
        Assert.Equal(201, (int)created.StatusCode);
        Assert.Equal("/api/users/3", created.Headers.Location!.ToString());
    }
}
