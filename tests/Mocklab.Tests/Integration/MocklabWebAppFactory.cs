using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Mocklab.Host.Data;

namespace Mocklab.Tests.Integration;

/// <summary>
/// Boots the standalone Mocklab host against a throw-away SQLite file.
/// Settings are pushed through <see cref="IWebHostBuilder.UseSetting"/> so they are visible
/// to <c>AddMocklab(builder.Configuration)</c> at service-registration time.
/// </summary>
public class MocklabWebAppFactory : WebApplicationFactory<Program>
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"mocklab-tests-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        var connectionString = $"Data Source={_dbPath}";
        builder.UseSetting("ConnectionStrings:DefaultConnection", connectionString);
        builder.UseSetting("Mocklab:UseHostDatabase", "false");
        builder.UseSetting("Mocklab:DatabaseProvider", "sqlite");
        builder.UseSetting("Mocklab:ConnectionString", connectionString);
        builder.UseSetting("Mocklab:AutoMigrate", "true");
        builder.UseSetting("Mocklab:SeedSampleData", "false");
        builder.UseSetting("Mocklab:SeedDirectory", "");
        builder.UseSetting("Mocklab:EnableUI", "false");
        builder.UseSetting("Mocklab:RoutePrefix", "");
        builder.UseSetting("Mocklab:SchemaName", "mocklab");
    }

    /// <summary>Runs <paramref name="action"/> against a fresh scoped DbContext.</summary>
    public async Task<T> WithDbAsync<T>(Func<MocklabDbContext, Task<T>> action)
    {
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MocklabDbContext>();
        return await action(db);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing) return;
        foreach (var suffix in new[] { "", "-shm", "-wal" })
        {
            try { File.Delete(_dbPath + suffix); } catch { /* best effort */ }
        }
    }
}
