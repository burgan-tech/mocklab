using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Mocklab.Host.Data;

namespace Mocklab.Tests.Postgres;

/// <summary>
/// Boots the host in "host database" mode against PostgreSQL, which is the path the Mocklab.Migrations.PostgreSql
/// assembly is selected on.
/// </summary>
public sealed class PostgresWebAppFactory(string connectionString) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:DefaultConnection", connectionString);
        builder.UseSetting("Mocklab:UseHostDatabase", "true");
        builder.UseSetting("Mocklab:DatabaseProvider", "postgresql");
        builder.UseSetting("Mocklab:AutoMigrate", "true");
        builder.UseSetting("Mocklab:SeedSampleData", "false");
        builder.UseSetting("Mocklab:SeedDirectory", "");
        builder.UseSetting("Mocklab:EnableUI", "false");
        builder.UseSetting("Mocklab:RoutePrefix", "");
        builder.UseSetting("Mocklab:SchemaName", "mocklab");
    }

    public async Task<T> WithDbAsync<T>(Func<MocklabDbContext, Task<T>> action)
    {
        await using var scope = Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<MocklabDbContext>());
    }
}
