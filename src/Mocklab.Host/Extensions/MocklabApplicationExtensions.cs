using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Mocklab.Host.Data;
using Mocklab.Host.Services;

namespace Mocklab.Host.Extensions;

/// <summary>
/// Extension methods for configuring Mocklab middleware
/// </summary>
public static class MocklabApplicationExtensions
{
    /// <summary>
    /// Adds Mocklab middleware to the application pipeline.
    /// Handles database migration and optional frontend UI serving.
    /// </summary>
    /// <param name="app">The application builder</param>
    /// <returns>The application builder for chaining</returns>
    public static IApplicationBuilder UseMocklab(this IApplicationBuilder app)
    {
        using var scope = app.ApplicationServices.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<MocklabDbContext>();
        var options = scope.ServiceProvider.GetRequiredService<IOptions<MocklabOptions>>().Value;

        // Handle database migration
        if (options.AutoMigrate)
        {
            try
            {
                // For SQL Server and PostgreSQL, ensure the target schema exists BEFORE migrating.
                // The migrations history table lives in this schema, so it must exist first —
                // otherwise an unqualified CREATE falls back to search_path and can fail with
                // "3F000: no schema has been selected to create in".
                if (options.UseHostDatabase &&
                    (options.DatabaseProvider.ToLowerInvariant() == "sqlserver" ||
                     options.DatabaseProvider.ToLowerInvariant() == "postgresql"))
                {
                    EnsureSchemaExists(dbContext, options.SchemaName);
                }

                // Ensure database and schema objects are created
                dbContext.Database.Migrate();
            }
            catch (Exception ex)
            {
                // Log warning but don't crash the application
                Console.WriteLine($"Warning: Mocklab database migration failed: {ex.Message}");
                Console.WriteLine("You may need to run 'dotnet ef database update' manually.");
            }
        }

        // Seed sample data if requested and database is empty
        if (options.SeedSampleData && !dbContext.MockResponses.Any())
        {
            SeedSampleDataAsync(app.ApplicationServices).GetAwaiter().GetResult();
        }

        // Seed from directory if configured
        if (!string.IsNullOrWhiteSpace(options.SeedDirectory))
        {
            SeedFromDirectoryAsync(app.ApplicationServices, options.SeedDirectory)
                .GetAwaiter().GetResult();
        }

        // Enable frontend UI if configured
        if (options.EnableUI)
        {
            app.UseMocklabUI();
        }

        return app;
    }

    private static async Task SeedFromDirectoryAsync(IServiceProvider services, string seedDirectory)
    {
        var loggerFactory = services.GetRequiredService<ILoggerFactory>();
        var logger = loggerFactory.CreateLogger(nameof(MocklabApplicationExtensions));

        var resolvedPath = Path.IsPathRooted(seedDirectory)
            ? seedDirectory
            : Path.Combine(Directory.GetCurrentDirectory(), seedDirectory);

        if (!Directory.Exists(resolvedPath))
        {
            logger.LogWarning("Mocklab seed directory '{Path}' does not exist — skipping file seed.", resolvedPath);
            return;
        }

        var files = Directory.EnumerateFiles(resolvedPath, "*.json", SearchOption.AllDirectories)
            .OrderBy(f => f)
            .ToList();

        if (files.Count == 0)
        {
            logger.LogInformation("Mocklab seed directory '{Path}' contains no *.json files.", resolvedPath);
            return;
        }

        logger.LogInformation("Mocklab: found {Count} JSON seed file(s) in '{Path}'.", files.Count, resolvedPath);

        int imported = 0, skipped = 0, failed = 0;

        foreach (var file in files)
        {
            try
            {
                var json = await File.ReadAllTextAsync(file);
                using var doc = JsonDocument.Parse(json);

                await using var scope = services.CreateAsyncScope();
                var importer = scope.ServiceProvider.GetRequiredService<ICollectionTransferService>();
                var result = await importer.ImportAsync(doc.RootElement,
                    new CollectionImportOptions { SkipIfCollectionExists = true, Source = file });

                if (result.Skipped)
                {
                    logger.LogDebug("Mocklab seed: skipped '{File}' — {Reason}.", file, result.SkipReason);
                    skipped++;
                }
                else
                {
                    imported++;
                }
            }
            catch (JsonException ex)
            {
                logger.LogWarning("Mocklab seed: failed to parse '{File}' — {Message}. Skipping.", file, ex.Message);
                failed++;
            }
            catch (Exception ex)
            {
                logger.LogWarning("Mocklab seed: failed to import '{File}' — {Message}. Skipping.", file, ex.Message);
                failed++;
            }
        }

        logger.LogInformation(
            "Mocklab seed complete — imported: {Imported}, skipped: {Skipped}, failed: {Failed}.",
            imported, skipped, failed);
    }

    /// <summary>
    /// Ensures the database schema exists for SQL Server and PostgreSQL
    /// </summary>
    private static void EnsureSchemaExists(MocklabDbContext dbContext, string schemaName)
    {
        var connection = dbContext.Database.GetDbConnection();
        var wasOpen = connection.State == System.Data.ConnectionState.Open;
        
        if (!wasOpen)
            connection.Open();

        try
        {
            using var command = connection.CreateCommand();
            
            // Check database provider and create schema accordingly
            var provider = dbContext.Database.ProviderName;
            
            if (provider?.Contains("SqlServer") == true)
            {
                // SQL Server
                command.CommandText = $@"
                    IF NOT EXISTS (SELECT * FROM sys.schemas WHERE name = '{schemaName}')
                    BEGIN
                        EXEC('CREATE SCHEMA [{schemaName}]')
                    END";
            }
            else if (provider?.Contains("Npgsql") == true || provider?.Contains("PostgreSQL") == true)
            {
                // PostgreSQL
                command.CommandText = $"CREATE SCHEMA IF NOT EXISTS \"{schemaName}\"";
            }
            
            if (!string.IsNullOrEmpty(command.CommandText))
            {
                command.ExecuteNonQuery();
            }
        }
        finally
        {
            if (!wasOpen)
                connection.Close();
        }
    }

    /// <summary>
    /// Seeds the embedded Seed/sample-collection.json through the regular collection importer, so sample data
    /// follows the same format and rules as any other import.
    /// </summary>
    private static async Task SeedSampleDataAsync(IServiceProvider services)
    {
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(MocklabApplicationExtensions));
        var assembly = typeof(MocklabApplicationExtensions).Assembly;
        var resourceName = assembly.GetManifestResourceNames()
            .FirstOrDefault(n => n.EndsWith("sample-collection.json", StringComparison.OrdinalIgnoreCase));
        if (resourceName == null)
        {
            logger.LogWarning("Mocklab: embedded sample collection not found — SeedSampleData skipped.");
            return;
        }

        await using var stream = assembly.GetManifestResourceStream(resourceName)!;
        using var doc = await JsonDocument.ParseAsync(stream);

        await using var scope = services.CreateAsyncScope();
        var importer = scope.ServiceProvider.GetRequiredService<ICollectionTransferService>();
        var result = await importer.ImportAsync(doc.RootElement,
            new CollectionImportOptions { SkipIfCollectionExists = true, Source = "embedded sample" });

        if (result.Skipped)
            logger.LogInformation("Mocklab: sample collection not seeded — {Reason}.", result.SkipReason);
        else
            logger.LogInformation("Mocklab: seeded sample collection '{Name}' with {Count} mock(s).", result.CollectionName, result.ImportedCount);
    }

    /// <summary>
    /// Enables the Mocklab frontend UI (embedded React application)
    /// </summary>
    private static IApplicationBuilder UseMocklabUI(this IApplicationBuilder app)
    {
        // Use custom middleware to serve embedded frontend
        app.UseMiddleware<MocklabStaticFilesMiddleware>();
        
        return app;
    }
}
