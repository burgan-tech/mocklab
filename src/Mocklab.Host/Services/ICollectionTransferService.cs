using System.Text.Json;

namespace Mocklab.Host.Services;

/// <summary>
/// Single implementation of the collection JSON format: used by the admin export / import endpoints and by the
/// startup seed directory. Import understands the current format (<c>responses[]</c> per mock) and the legacy
/// format (<c>statusCode</c>/<c>responseBody</c> + <c>rules[]</c> + <c>sequenceItems[]</c> per mock).
/// </summary>
public interface ICollectionTransferService
{
    /// <summary>Builds the export document for a collection, or null when the collection does not exist.</summary>
    Task<object?> ExportAsync(int collectionId);

    /// <summary>
    /// Imports a collection document in one transaction: either the collection, its folders and its valid mocks are
    /// all stored, or nothing is. Malformed documents do not throw (see <see cref="CollectionImportResult.Skipped"/>);
    /// individual mocks that fail validation are left out and counted in <see cref="CollectionImportResult.SkippedInvalid"/>.
    /// </summary>
    Task<CollectionImportResult> ImportAsync(JsonElement root, CollectionImportOptions options);
}

/// <summary>Import behaviour switches.</summary>
public record CollectionImportOptions
{
    /// <summary>When true and a collection with the same name exists, the import is skipped (seed semantics).</summary>
    public bool SkipIfCollectionExists { get; init; }

    /// <summary>Source description used in log messages (file path, "admin api", ...).</summary>
    public string Source { get; init; } = "import";
}

/// <summary>Outcome of a collection import.</summary>
public record CollectionImportResult(
    bool Skipped,
    string? SkipReason,
    int? CollectionId,
    string? CollectionName,
    int ImportedCount,
    int SkippedDuplicates,
    int SkippedInvalid = 0);
