using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Mocklab.Host.Data;
using Mocklab.Host.Models;
using Mocklab.Host.Models.Requests;
using Mocklab.Host.Services;

namespace Mocklab.Host.Controllers;

/// <summary>
/// Admin API for mock endpoints and their responses (default / conditional / sequence steps).
/// </summary>
[ApiController]
[ApiExplorerSettings(IgnoreApi = true)]
[Route("_admin/mocks")]
public class MockAdminController(
    MocklabDbContext dbContext,
    ILogger<MockAdminController> logger,
    IMockImportService importService,
    ISequenceStateManager sequenceStateManager) : ControllerBase
{
    private readonly MocklabDbContext _dbContext = dbContext;
    private readonly ILogger<MockAdminController> _logger = logger;
    private readonly IMockImportService _importService = importService;
    private readonly ISequenceStateManager _sequenceStateManager = sequenceStateManager;

    /// <summary>
    /// List mocks with their responses.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetAllMocks([FromQuery] bool? isActive = null, [FromQuery] int? collectionId = null, [FromQuery] int? folderId = null)
    {
        var query = _dbContext.MockResponses
            .Include(m => m.Responses.OrderBy(r => r.Kind).ThenBy(r => r.Order))
            .AsQueryable();

        if (isActive.HasValue)
            query = query.Where(m => m.IsActive == isActive.Value);

        if (collectionId.HasValue)
            query = query.Where(m => m.CollectionId == collectionId.Value);

        if (folderId.HasValue)
            query = query.Where(m => m.FolderId == folderId.Value);

        var mocks = await query.OrderByDescending(m => m.CreatedAt).ToListAsync();
        return Ok(mocks);
    }

    private static string NormalizeMethod(string? method) => (method ?? "").Trim().ToUpperInvariant();
    private static string NormalizeRoute(string? route) => (route ?? "").Trim();

    private async Task<bool> ExistsMockWithSameMethodAndRouteAsync(int? collectionId, string method, string route, int? excludeId = null)
    {
        var m = NormalizeMethod(method);
        var r = NormalizeRoute(route);
        var query = _dbContext.MockResponses.Where(x => x.CollectionId == collectionId);
        if (excludeId.HasValue)
            query = query.Where(x => x.Id != excludeId.Value);
        var candidates = await query.Select(x => new { x.HttpMethod, x.Route }).ToListAsync();
        return candidates.Any(x => NormalizeMethod(x.HttpMethod) == m && NormalizeRoute(x.Route) == r);
    }

    /// <summary>Returns a BadRequest result when the folder/collection pair is inconsistent, otherwise null.</summary>
    private async Task<IActionResult?> ValidateFolderAsync(int? collectionId, int? folderId)
    {
        if (!folderId.HasValue)
            return null;
        if (!collectionId.HasValue)
            return BadRequest(new { Error = "Folder can only be set when a collection is selected" });

        var folder = await _dbContext.MockFolders
            .FirstOrDefaultAsync(f => f.Id == folderId.Value && f.CollectionId == collectionId.Value);
        return folder == null
            ? BadRequest(new { Error = "Folder not found or does not belong to the selected collection" })
            : null;
    }

    /// <summary>
    /// Get a mock with its responses ordered by kind (default, conditional, step) and order.
    /// </summary>
    [HttpGet("{id}")]
    public async Task<IActionResult> GetMock(int id)
    {
        var mock = await _dbContext.MockResponses
            .Include(m => m.Responses.OrderBy(r => r.Kind).ThenBy(r => r.Order))
            .FirstOrDefaultAsync(m => m.Id == id);

        return mock == null ? NotFound(new { Error = "Mock response not found" }) : Ok(mock);
    }

    /// <summary>
    /// Create a mock. The payload must contain exactly one response of kind 'Default'.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> CreateMock([FromBody] MockResponse mockResponse)
    {
        var validationError = MockResponseValidator.ValidateAndNormalize(mockResponse);
        if (validationError != null)
            return BadRequest(new { Error = validationError });

        if (await ValidateFolderAsync(mockResponse.CollectionId, mockResponse.FolderId) is { } folderError)
            return folderError;

        if (await ExistsMockWithSameMethodAndRouteAsync(mockResponse.CollectionId, mockResponse.HttpMethod, mockResponse.Route))
            return BadRequest(new { Error = "A mock with the same HTTP method and route already exists in this collection." });

        mockResponse.Id = 0;
        mockResponse.CreatedAt = DateTime.UtcNow;
        mockResponse.UpdatedAt = null;
        foreach (var response in mockResponse.Responses)
            response.Id = 0;

        _dbContext.MockResponses.Add(mockResponse);
        await _dbContext.SaveChangesAsync();

        _logger.LogInformation("New mock response added: Id={Id}, Route={Route}", mockResponse.Id, mockResponse.Route);

        return CreatedAtAction(nameof(GetMock), new { id = mockResponse.Id }, mockResponse);
    }

    /// <summary>
    /// Update a mock. Responses are replaced wholesale (delete + recreate).
    /// </summary>
    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateMock(int id, [FromBody] MockResponse mockResponse)
    {
        var existingMock = await _dbContext.MockResponses
            .Include(m => m.Responses)
            .FirstOrDefaultAsync(m => m.Id == id);

        if (existingMock == null)
            return NotFound(new { Error = "Mock response not found" });

        var validationError = MockResponseValidator.ValidateAndNormalize(mockResponse);
        if (validationError != null)
            return BadRequest(new { Error = validationError });

        if (await ValidateFolderAsync(mockResponse.CollectionId, mockResponse.FolderId) is { } folderError)
            return folderError;

        if (await ExistsMockWithSameMethodAndRouteAsync(mockResponse.CollectionId, mockResponse.HttpMethod, mockResponse.Route, excludeId: id))
            return BadRequest(new { Error = "A mock with the same HTTP method and route already exists in this collection." });

        existingMock.HttpMethod = mockResponse.HttpMethod;
        existingMock.Route = mockResponse.Route;
        existingMock.QueryString = mockResponse.QueryString;
        existingMock.RequestBody = mockResponse.RequestBody;
        existingMock.Description = mockResponse.Description;
        existingMock.CollectionId = mockResponse.CollectionId;
        existingMock.FolderId = mockResponse.FolderId;
        existingMock.IsSequential = mockResponse.IsSequential;
        existingMock.IsActive = mockResponse.IsActive;
        existingMock.UpdatedAt = DateTime.UtcNow;

        _dbContext.ResponseVariants.RemoveRange(existingMock.Responses);
        existingMock.Responses = mockResponse.Responses.Select(r =>
        {
            r.Id = 0;
            r.MockResponseId = id;
            return r;
        }).ToList();

        await _dbContext.SaveChangesAsync();

        // The step count may have changed; start the sequence over.
        _sequenceStateManager.Reset(id);

        _logger.LogInformation("Mock response updated: Id={Id}, Responses={Count}", id, existingMock.Responses.Count);

        return Ok(existingMock);
    }

    /// <summary>
    /// Duplicate a mock (with all responses) into the same or a different collection/folder.
    /// </summary>
    [HttpPost("{id}/duplicate")]
    public async Task<IActionResult> DuplicateMock(int id, [FromBody] DuplicateMockRequest? request = null)
    {
        var source = await _dbContext.MockResponses
            .Include(m => m.Responses)
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.Id == id);

        if (source == null)
            return NotFound(new { Error = "Mock response not found" });

        var targetCollectionId = request?.CollectionId ?? source.CollectionId;
        var targetFolderId = request?.FolderId;
        if (request?.CollectionId == null && request?.FolderId == null)
            targetFolderId = source.FolderId;

        if (targetFolderId.HasValue && targetCollectionId.HasValue)
        {
            var folder = await _dbContext.MockFolders
                .FirstOrDefaultAsync(f => f.Id == targetFolderId.Value && f.CollectionId == targetCollectionId.Value);
            if (folder == null)
                return BadRequest(new { Error = "Target folder not found or does not belong to the selected collection" });
        }

        const string suffix = " (Copy)";
        var newRoute = source.Route + suffix;
        var counter = 2;
        while (await ExistsMockWithSameMethodAndRouteAsync(targetCollectionId, source.HttpMethod, newRoute))
        {
            newRoute = $"{source.Route} (Copy {counter})";
            counter++;
        }

        var clone = new MockResponse
        {
            HttpMethod = source.HttpMethod,
            Route = newRoute,
            QueryString = source.QueryString,
            RequestBody = source.RequestBody,
            Description = string.IsNullOrEmpty(source.Description) ? null : source.Description + suffix,
            CollectionId = targetCollectionId,
            FolderId = targetFolderId,
            IsSequential = source.IsSequential,
            IsActive = source.IsActive,
            CreatedAt = DateTime.UtcNow,
            Responses = source.Responses.Select(r => new ResponseVariant
            {
                Kind = r.Kind,
                Order = r.Order,
                ConditionField = r.ConditionField,
                ConditionOperator = r.ConditionOperator,
                ConditionValue = r.ConditionValue,
                StatusCode = r.StatusCode,
                ResponseBody = r.ResponseBody,
                ContentType = r.ContentType,
                DelayMs = r.DelayMs,
                Headers = r.Headers.Select(h => new ResponseHeaderItem { Key = h.Key, Value = h.Value }).ToList()
            }).ToList()
        };

        _dbContext.MockResponses.Add(clone);
        await _dbContext.SaveChangesAsync();

        _logger.LogInformation("Mock duplicated: SourceId={SourceId}, NewId={NewId}", id, clone.Id);

        return CreatedAtAction(nameof(GetMock), new { id = clone.Id }, clone);
    }

    /// <summary>
    /// Delete a mock (responses cascade).
    /// </summary>
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteMock(int id)
    {
        var mock = await _dbContext.MockResponses.FindAsync(id);

        if (mock == null)
            return NotFound(new { Error = "Mock response not found" });

        _dbContext.MockResponses.Remove(mock);
        await _dbContext.SaveChangesAsync();

        _sequenceStateManager.Reset(id);

        _logger.LogInformation("Mock response deleted: Id={Id}", id);

        return NoContent();
    }

    /// <summary>
    /// Toggle active/inactive.
    /// </summary>
    [HttpPatch("{id}/toggle")]
    public async Task<IActionResult> ToggleMock(int id)
    {
        var mock = await _dbContext.MockResponses.FindAsync(id);

        if (mock == null)
            return NotFound(new { Error = "Mock response not found" });

        mock.IsActive = !mock.IsActive;
        mock.UpdatedAt = DateTime.UtcNow;

        await _dbContext.SaveChangesAsync();

        _logger.LogInformation("Mock response status changed: Id={Id}, IsActive={IsActive}", id, mock.IsActive);

        return Ok(new
        {
            Id = mock.Id,
            IsActive = mock.IsActive,
            Message = mock.IsActive ? "Mock activated" : "Mock deactivated"
        });
    }

    /// <summary>
    /// Reset the sequence counter of a mock.
    /// </summary>
    [HttpPost("{id}/sequence/reset")]
    public IActionResult ResetSequence(int id)
    {
        _sequenceStateManager.Reset(id);
        _logger.LogInformation("Sequence reset for Mock Id={Id}", id);
        return Ok(new { Message = $"Sequence reset for mock {id}" });
    }

    /// <summary>
    /// Reset all sequence counters.
    /// </summary>
    [HttpPost("sequence/reset-all")]
    public IActionResult ResetAllSequences()
    {
        _sequenceStateManager.ResetAll();
        _logger.LogInformation("All sequences reset");
        return Ok(new { Message = "All sequences have been reset" });
    }

    /// <summary>
    /// Bulk move mocks to a collection and/or folder.
    /// </summary>
    [HttpPost("bulk-update")]
    public async Task<IActionResult> BulkUpdateMocks([FromBody] BulkUpdateMocksRequest request)
    {
        if (request.MockIds == null || request.MockIds.Count == 0)
            return BadRequest(new { Error = "MockIds is required and cannot be empty" });

        if (request.FolderId.HasValue && !request.CollectionId.HasValue)
            return BadRequest(new { Error = "CollectionId is required when FolderId is set" });

        if (await ValidateFolderAsync(request.CollectionId, request.FolderId) is { } folderError)
            return folderError;

        var mocks = await _dbContext.MockResponses
            .Where(m => request.MockIds.Contains(m.Id))
            .ToListAsync();

        foreach (var mock in mocks)
        {
            mock.CollectionId = request.CollectionId;
            mock.FolderId = request.CollectionId.HasValue ? request.FolderId : null;
            mock.UpdatedAt = DateTime.UtcNow;
        }

        var mocksInTargetAfterUpdate = await _dbContext.MockResponses
            .Where(m => m.CollectionId == request.CollectionId && !request.MockIds.Contains(m.Id))
            .Select(m => new { m.HttpMethod, m.Route })
            .ToListAsync();
        var keysInTarget = mocksInTargetAfterUpdate
            .Select(m => (NormalizeMethod(m.HttpMethod), NormalizeRoute(m.Route)))
            .ToHashSet();
        foreach (var mock in mocks)
        {
            if (!keysInTarget.Add((NormalizeMethod(mock.HttpMethod), NormalizeRoute(mock.Route))))
                return BadRequest(new { Error = "Bulk update would create a duplicate: same HTTP method and route already exist in the target collection." });
        }

        await _dbContext.SaveChangesAsync();

        _logger.LogInformation("Bulk updated {Count} mock(s)", mocks.Count);

        return Ok(new { UpdatedCount = mocks.Count });
    }

    /// <summary>
    /// Delete all mocks.
    /// </summary>
    [HttpDelete("clear")]
    public async Task<IActionResult> ClearAllMocks()
    {
        var count = await _dbContext.MockResponses.CountAsync();
        _dbContext.MockResponses.RemoveRange(_dbContext.MockResponses);
        await _dbContext.SaveChangesAsync();

        _sequenceStateManager.ResetAll();

        _logger.LogWarning("All mock responses deleted. Deleted count: {Count}", count);

        return Ok(new { Message = "All mock responses deleted", DeletedCount = count });
    }

    /// <summary>
    /// Import a mock from a cURL command.
    /// </summary>
    [HttpPost("import/curl")]
    public async Task<IActionResult> ImportFromCurl([FromBody] ImportCurlRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Curl))
            return BadRequest(new { Error = "cURL command cannot be empty." });

        var result = await _importService.ImportFromCurlAsync(request.Curl);

        if (!result.Success)
            return BadRequest(new { Error = result.ErrorMessage });

        return CreatedAtAction(nameof(GetMock), new { id = result.Mock!.Id }, result.Mock);
    }

    /// <summary>
    /// Import mocks from an OpenAPI (Swagger) JSON specification.
    /// </summary>
    [HttpPost("import/openapi")]
    public async Task<IActionResult> ImportFromOpenApi([FromBody] ImportOpenApiRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.OpenApiJson))
            return BadRequest(new { Error = "OpenAPI JSON cannot be empty." });

        var result = await _importService.ImportFromOpenApiAsync(request.OpenApiJson);

        if (!result.Success)
            return BadRequest(new { Error = result.ErrorMessage });

        return Ok(new
        {
            Message = $"Successfully imported {result.ImportedCount} mock response(s) from OpenAPI specification.",
            result.ImportedCount,
            result.Mocks
        });
    }
}
