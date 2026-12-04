using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Options;
using Mocklab.Host.Models;

namespace Mocklab.Host.Data;

public class MocklabDbContext : DbContext
{
    private static readonly JsonSerializerOptions HeadersJsonOptions = new(JsonSerializerDefaults.Web);
    private readonly string _schemaName;

    public MocklabDbContext(DbContextOptions<MocklabDbContext> options) : base(options)
    {
        _schemaName = "mocklab";
    }

    public MocklabDbContext(
        DbContextOptions<MocklabDbContext> options, 
        IOptions<MocklabDbOptions> dbOptions) : base(options)
    {
        _schemaName = dbOptions.Value.SchemaName ?? "mocklab";
    }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        base.OnConfiguring(optionsBuilder);
        optionsBuilder.ConfigureWarnings(w =>
            w.Ignore(RelationalEventId.PendingModelChangesWarning));
    }

    public DbSet<MockResponse> MockResponses { get; set; }
    public DbSet<RequestLog> RequestLogs { get; set; }
    public DbSet<MockCollection> MockCollections { get; set; }
    public DbSet<MockFolder> MockFolders { get; set; }
    public DbSet<ResponseVariant> ResponseVariants { get; set; }
    public DbSet<DataBucket> DataBuckets { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<MockResponse>(entity =>
        {
            entity.ToTable("MockResponses", _schemaName);

            entity.HasIndex(m => new { m.HttpMethod, m.Route, m.IsActive })
                .HasDatabaseName("IX_MockResponses_HttpMethod_Route_IsActive");
        });

        modelBuilder.Entity<MockCollection>(entity =>
        {
            entity.ToTable("MockCollections", _schemaName);

            entity.HasIndex(c => c.Name)
                .HasDatabaseName("IX_MockCollections_Name");

            entity.HasMany(c => c.MockResponses)
                .WithOne()
                .HasForeignKey(m => m.CollectionId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasMany(c => c.DataBuckets)
                .WithOne(d => d.Collection)
                .HasForeignKey(d => d.CollectionId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<DataBucket>(entity =>
        {
            entity.ToTable("DataBuckets", _schemaName);

            entity.HasIndex(d => new { d.CollectionId, d.Name })
                .HasDatabaseName("IX_DataBuckets_CollectionId_Name");
        });

        modelBuilder.Entity<MockFolder>(entity =>
        {
            entity.ToTable("MockFolders", _schemaName);

            entity.HasIndex(f => f.CollectionId)
                .HasDatabaseName("IX_MockFolders_CollectionId");

            entity.HasOne(f => f.Collection)
                .WithMany(c => c.Folders)
                .HasForeignKey(f => f.CollectionId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(f => f.ParentFolder)
                .WithMany(f => f.Children)
                .HasForeignKey(f => f.ParentFolderId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<MockResponse>()
            .HasOne<MockFolder>()
            .WithMany(f => f.MockResponses)
            .HasForeignKey(m => m.FolderId)
            .OnDelete(DeleteBehavior.SetNull);

        modelBuilder.Entity<RequestLog>(entity =>
        {
            entity.ToTable("RequestLogs", _schemaName);

            entity.HasIndex(r => r.Timestamp)
                .HasDatabaseName("IX_RequestLogs_Timestamp");

            entity.HasIndex(r => new { r.HttpMethod, r.IsMatched })
                .HasDatabaseName("IX_RequestLogs_HttpMethod_IsMatched");
        });

        modelBuilder.Entity<ResponseVariant>(entity =>
        {
            entity.ToTable("ResponseVariants", _schemaName);

            entity.HasOne(v => v.MockResponse)
                .WithMany(m => m.Responses)
                .HasForeignKey(v => v.MockResponseId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.Property(v => v.Headers)
                .HasConversion(
                    headers => JsonSerializer.Serialize(headers, HeadersJsonOptions),
                    json => JsonSerializer.Deserialize<List<ResponseHeaderItem>>(json, HeadersJsonOptions) ?? new List<ResponseHeaderItem>(),
                    new ValueComparer<List<ResponseHeaderItem>>(
                        (a, b) => JsonSerializer.Serialize(a, HeadersJsonOptions) == JsonSerializer.Serialize(b, HeadersJsonOptions),
                        v => JsonSerializer.Serialize(v, HeadersJsonOptions).GetHashCode(),
                        v => JsonSerializer.Deserialize<List<ResponseHeaderItem>>(JsonSerializer.Serialize(v, HeadersJsonOptions), HeadersJsonOptions) ?? new List<ResponseHeaderItem>()))
                .HasColumnName("Headers");

            entity.HasIndex(v => new { v.MockResponseId, v.Kind, v.Order })
                .HasDatabaseName("IX_ResponseVariants_MockResponseId_Kind_Order");
        });
    }
}
