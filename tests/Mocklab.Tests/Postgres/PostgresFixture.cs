using Testcontainers.PostgreSql;

namespace Mocklab.Tests.Postgres;

/// <summary>
/// One PostgreSQL per test run. Prefers <c>MOCKLAB_PG_CONNECTION</c> when set (CI service or a local server),
/// otherwise starts a Testcontainers instance. When neither is possible the tests skip with the reason recorded here.
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private PostgreSqlContainer? _container;

    public string? ConnectionString { get; private set; }
    public string? SkipReason { get; private set; }

    public async Task InitializeAsync()
    {
        var external = Environment.GetEnvironmentVariable("MOCKLAB_PG_CONNECTION");
        if (!string.IsNullOrWhiteSpace(external))
        {
            ConnectionString = external;
            return;
        }

        try
        {
            _container = new PostgreSqlBuilder().WithImage("postgres:16-alpine").Build();
            await _container.StartAsync();
            ConnectionString = _container.GetConnectionString();
        }
        catch (Exception ex)
        {
            SkipReason = $"PostgreSQL unavailable (no Docker and MOCKLAB_PG_CONNECTION not set): {ex.GetType().Name}: {ex.Message}";
        }
    }

    public async Task DisposeAsync()
    {
        if (_container != null)
            await _container.DisposeAsync();
    }
}

[CollectionDefinition(Name)]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture>
{
    public const string Name = "postgres";
}
