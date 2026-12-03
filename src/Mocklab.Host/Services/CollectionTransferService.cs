using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Mocklab.Host.Constants;
using Mocklab.Host.Data;
using Mocklab.Host.Models;

namespace Mocklab.Host.Services;

/// <inheritdoc />
public class CollectionTransferService(
    MocklabDbContext dbContext,
    ILogger<CollectionTransferService> logger) : ICollectionTransferService
{
    /// <summary>Version written into exports. Version 1 documents (no field) are the legacy per-mock rules/sequence shape.</summary>
    public const int CurrentFormatVersion = 2;

    private readonly MocklabDbContext _dbContext = dbContext;
    private readonly ILogger<CollectionTransferService> _logger = logger;

    // ═══════════════════════════════════════════════════════════════════
    //  Export
    // ═══════════════════════════════════════════════════════════════════

    public async Task<object?> ExportAsync(int collectionId)
    {
        var collection = await _dbContext.MockCollections
            .AsNoTracking()
            .Include(c => c.Folders)
            .Include(c => c.MockResponses)
            .ThenInclude(m => m.Responses.OrderBy(r => r.Kind).ThenBy(r => r.Order))
            .FirstOrDefaultAsync(c => c.Id == collectionId);

        if (collection == null)
            return null;

        var orderedFolders = OrderParentsFirst(collection.Folders);
        var folderIdToIndex = orderedFolders.Select((f, i) => (f.Id, i)).ToDictionary(x => x.Id, x => x.i);

        var folders = orderedFolders.Select(f => new
        {
            f.Name,
            f.Color,
            ParentFolderIndex = f.ParentFolderId.HasValue && folderIdToIndex.TryGetValue(f.ParentFolderId.Value, out var pi) ? pi : -1
        }).ToList();

        var mocks = collection.MockResponses
            .OrderBy(m => m.Id)
            .Select(m => new
            {
                m.HttpMethod,
                m.Route,
                m.QueryString,
                m.RequestBody,
                m.Description,
                m.IsActive,
                m.IsSequential,
                FolderIndex = m.FolderId.HasValue && folderIdToIndex.TryGetValue(m.FolderId.Value, out var fi) ? fi : (int?)null,
                Responses = m.Responses.Select(r => new
                {
                    r.Kind,
                    r.Order,
                    r.ConditionField,
                    r.ConditionOperator,
                    r.ConditionValue,
                    r.StatusCode,
                    r.ResponseBody,
                    r.ContentType,
                    r.DelayMs,
                    r.Headers
                }).ToList()
            })
            .ToList();

        return new
        {
            FormatVersion = CurrentFormatVersion,
            Collection = new { collection.Name, collection.Description, collection.Color },
            Folders = folders,
            Mocks = mocks
        };
    }

    /// <summary>Topological order so that a parent folder always precedes its children (import resolves parents by index).</summary>
    private static List<MockFolder> OrderParentsFirst(IEnumerable<MockFolder> folders)
    {
        var all = folders.ToList();
        var ordered = new List<MockFolder>();
        var added = new HashSet<int>();
        while (added.Count < all.Count)
        {
            var next = all
                .Where(f => !added.Contains(f.Id) && (!f.ParentFolderId.HasValue || added.Contains(f.ParentFolderId.Value)))
                .OrderBy(f => f.Id)
                .ToList();
            if (next.Count == 0) break; // orphaned parents: stop rather than loop forever
            foreach (var f in next)
            {
                ordered.Add(f);
                added.Add(f.Id);
            }
        }
        return ordered;
    }

    // ═══════════════════════════════════════════════════════════════════
    //  Import
    // ═══════════════════════════════════════════════════════════════════

    public async Task<CollectionImportResult> ImportAsync(JsonElement root, CollectionImportOptions options)
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("collection", out var collectionData) || collectionData.ValueKind != JsonValueKind.Object)
            return Skip("Missing 'collection' property");

        if (!root.TryGetProperty("mocks", out var mocksData) || mocksData.ValueKind != JsonValueKind.Array)
            return Skip("Missing 'mocks' property");

        var collectionName = GetString(collectionData, "name") ?? "Imported Collection";

        if (options.SkipIfCollectionExists && await _dbContext.MockCollections.AnyAsync(c => c.Name == collectionName))
        {
            _logger.LogDebug("Import ({Source}): collection '{Name}' already exists — skipped.", options.Source, collectionName);
            return Skip($"Collection '{collectionName}' already exists");
        }

        // One transaction for the whole document: a failure while saving mocks must not leave an empty collection
        // behind, which seed imports would then skip forever because the name already exists.
        await using var transaction = await _dbContext.Database.BeginTransactionAsync();

        var collection = new MockCollection
        {
            Name = collectionName,
            Description = GetString(collectionData, "description"),
            Color = GetString(collectionData, "color"),
            CreatedAt = DateTime.UtcNow
        };
        _dbContext.MockCollections.Add(collection);
        await _dbContext.SaveChangesAsync();

        var folderIds = new List<int>();
        if (root.TryGetProperty("folders", out var foldersData) && foldersData.ValueKind == JsonValueKind.Array)
        {
            foreach (var folderEl in foldersData.EnumerateArray())
            {
                var parentIndex = GetInt(folderEl, "parentFolderIndex") ?? -1;
                var folder = new MockFolder
                {
                    CollectionId = collection.Id,
                    ParentFolderId = parentIndex >= 0 && parentIndex < folderIds.Count ? folderIds[parentIndex] : null,
                    Name = GetString(folderEl, "name") ?? "Folder",
                    Color = GetString(folderEl, "color"),
                    CreatedAt = DateTime.UtcNow
                };
                _dbContext.MockFolders.Add(folder);
                await _dbContext.SaveChangesAsync(); // need the id for children
                folderIds.Add(folder.Id);
            }
        }

        var seen = new HashSet<(string Method, string Route)>();
        var mocks = new List<MockResponse>();
        int skippedDuplicates = 0, skippedInvalid = 0;
        foreach (var mockEl in mocksData.EnumerateArray())
        {
            var mock = ParseMock(mockEl, collection.Id, folderIds, out var validationError);
            if (validationError != null)
            {
                _logger.LogWarning("Import ({Source}): mock {Method} '{Route}' skipped — {Error}",
                    options.Source, mock.HttpMethod, mock.Route, validationError);
                skippedInvalid++;
                continue;
            }
            if (!seen.Add((mock.HttpMethod, mock.Route)))
            {
                skippedDuplicates++;
                continue;
            }
            mocks.Add(mock);
        }

        _dbContext.MockResponses.AddRange(mocks);
        await _dbContext.SaveChangesAsync();
        await transaction.CommitAsync();

        _logger.LogInformation("Import ({Source}): collection '{Name}' (Id={Id}) — {Count} mock(s), {Skipped} duplicate(s) and {Invalid} invalid mock(s) skipped.",
            options.Source, collection.Name, collection.Id, mocks.Count, skippedDuplicates, skippedInvalid);

        return new CollectionImportResult(false, null, collection.Id, collection.Name, mocks.Count, skippedDuplicates, skippedInvalid);
    }

    private static CollectionImportResult Skip(string reason) => new(true, reason, null, null, 0, 0);

    /// <summary>Parses one mock; <paramref name="validationError"/> is set when it must not be stored.</summary>
    private static MockResponse ParseMock(JsonElement mockEl, int collectionId, IReadOnlyList<int> folderIds, out string? validationError)
    {
        var folderIndex = GetInt(mockEl, "folderIndex");
        var mock = new MockResponse
        {
            HttpMethod = (GetString(mockEl, "httpMethod") ?? HttpConstants.MethodGet).Trim().ToUpperInvariant(),
            Route = (GetString(mockEl, "route") ?? "/").Trim(),
            QueryString = GetString(mockEl, "queryString"),
            RequestBody = GetString(mockEl, "requestBody"),
            Description = GetString(mockEl, "description"),
            IsActive = GetBool(mockEl, "isActive") ?? true,
            IsSequential = GetBool(mockEl, "isSequential") ?? false,
            CollectionId = collectionId,
            FolderId = folderIndex is >= 0 && folderIndex < folderIds.Count ? folderIds[folderIndex.Value] : null,
            CreatedAt = DateTime.UtcNow
        };

        mock.Responses = mockEl.TryGetProperty("responses", out var responsesEl) && responsesEl.ValueKind == JsonValueKind.Array
            ? ParseCurrentResponses(responsesEl)
            : ParseLegacyResponses(mockEl);

        // Imported documents may be hand-written: a missing default is added rather than rejected. Anything else the
        // validator refuses is reported to the caller, because it returns before normalizing.
        if (mock.Responses.All(r => r.Kind != ResponseKind.Default))
            mock.Responses.Add(ResponseVariant.CreateDefault());
        validationError = MockResponseValidator.ValidateAndNormalize(mock);

        return mock;
    }

    /// <summary>Current format: every response carries its own kind.</summary>
    private static List<ResponseVariant> ParseCurrentResponses(JsonElement responsesEl)
    {
        var list = new List<ResponseVariant>();
        foreach (var el in responsesEl.EnumerateArray())
        {
            var kindText = GetString(el, "kind");
            var kind = Enum.TryParse<ResponseKind>(kindText, ignoreCase: true, out var parsed) ? parsed : ResponseKind.Default;
            var variant = ParseVariant(el, kind, GetInt(el, "order") ?? 0, inheritedDelayMs: null);
            variant.ConditionField = GetString(el, "conditionField");
            variant.ConditionOperator = GetString(el, "conditionOperator");
            variant.ConditionValue = GetString(el, "conditionValue");
            list.Add(variant);
        }
        return list;
    }

    /// <summary>
    /// Legacy format: default on the mock itself, <c>rules[]</c> with priority, <c>sequenceItems[]</c> with order.
    /// A rule without conditionField was a catch-all that shadowed the mock-level default and every rule with a
    /// higher priority number; it becomes the default and those unreachable rules are dropped.
    /// </summary>
    private static List<ResponseVariant> ParseLegacyResponses(JsonElement mockEl)
    {
        var list = new List<ResponseVariant>();
        var mockDelay = GetInt(mockEl, "delayMs");

        var rules = new List<(JsonElement El, int Priority, bool CatchAll)>();
        if (mockEl.TryGetProperty("rules", out var rulesEl) && rulesEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var ruleEl in rulesEl.EnumerateArray())
            {
                var field = GetString(ruleEl, "conditionField")?.Trim();
                rules.Add((ruleEl, GetInt(ruleEl, "priority") ?? 0, string.IsNullOrEmpty(field)));
            }
        }

        var catchAll = rules.Where(r => r.CatchAll).OrderBy(r => r.Priority).Cast<(JsonElement El, int Priority, bool CatchAll)?>().FirstOrDefault();
        if (catchAll.HasValue)
        {
            list.Add(ParseVariant(catchAll.Value.El, ResponseKind.Default, 0, mockDelay));
        }
        else
        {
            list.Add(ParseVariant(mockEl, ResponseKind.Default, 0, inheritedDelayMs: null));
        }

        foreach (var rule in rules.Where(r => !r.CatchAll && (!catchAll.HasValue || r.Priority < catchAll.Value.Priority)))
        {
            var variant = ParseVariant(rule.El, ResponseKind.Conditional, rule.Priority, mockDelay);
            variant.ConditionField = GetString(rule.El, "conditionField");
            variant.ConditionOperator = GetString(rule.El, "conditionOperator") ?? "equals";
            variant.ConditionValue = GetString(rule.El, "conditionValue");
            list.Add(variant);
        }

        if (mockEl.TryGetProperty("sequenceItems", out var seqEl) && seqEl.ValueKind == JsonValueKind.Array)
        {
            var index = 0;
            foreach (var stepEl in seqEl.EnumerateArray())
                list.Add(ParseVariant(stepEl, ResponseKind.Step, GetInt(stepEl, "order") ?? index++, mockDelay));
        }

        return list;
    }

    /// <summary>Reads the common response fields; <paramref name="inheritedDelayMs"/> is the legacy mock-level delay fallback.</summary>
    private static ResponseVariant ParseVariant(JsonElement el, ResponseKind kind, int order, int? inheritedDelayMs)
    {
        var variant = new ResponseVariant
        {
            Kind = kind,
            Order = order,
            StatusCode = GetInt(el, "statusCode") ?? HttpConstants.DefaultStatusCode,
            ResponseBody = GetString(el, "responseBody") ?? HttpConstants.DefaultResponseBody,
            ContentType = GetString(el, "contentType") ?? HttpConstants.DefaultContentType,
            DelayMs = GetInt(el, "delayMs") ?? inheritedDelayMs
        };

        var headersEl = el.TryGetProperty("headers", out var h1) ? h1
            : el.TryGetProperty("responseHeaders", out var h2) ? h2
            : default;
        if (headersEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var headerEl in headersEl.EnumerateArray())
            {
                var key = GetString(headerEl, "key")?.Trim();
                if (string.IsNullOrEmpty(key)) continue;
                variant.Headers.Add(new ResponseHeaderItem { Key = key, Value = GetString(headerEl, "value") ?? string.Empty });
            }
        }

        return variant;
    }

    private static string? GetString(JsonElement el, string name)
        => el.ValueKind == JsonValueKind.Object && el.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static int? GetInt(JsonElement el, string name)
        => el.ValueKind == JsonValueKind.Object && el.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var i) ? i : null;

    private static bool? GetBool(JsonElement el, string name)
        => el.ValueKind == JsonValueKind.Object && el.TryGetProperty(name, out var v)
            ? v.ValueKind switch { JsonValueKind.True => true, JsonValueKind.False => false, _ => null }
            : null;
}
