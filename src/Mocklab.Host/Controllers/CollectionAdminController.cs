using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Mocklab.Host.Constants;
using Mocklab.Host.Data;
using Mocklab.Host.Models;
using Mocklab.Host.Services;

namespace Mocklab.Host.Controllers;

/// <summary>
/// Admin controller for managing mock collections
/// </summary>
[ApiController]
[ApiExplorerSettings(IgnoreApi = true)]
[Route("_admin/collections")]
public class CollectionAdminController(
    MocklabDbContext dbContext,
    ILogger<CollectionAdminController> logger,
    ISequenceStateManager sequenceStateManager,
    ICollectionTransferService transferService) : ControllerBase
{
    private readonly MocklabDbContext _dbContext = dbContext;
    private readonly ILogger<CollectionAdminController> _logger = logger;
    private readonly ISequenceStateManager _sequenceStateManager = sequenceStateManager;
    private readonly ICollectionTransferService _transferService = transferService;

    /// <summary>
    /// List all collections with mock count. Optionally include folders for each collection (for tree UI).
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetAllCollections([FromQuery] bool includeFolders = false)
    {
        if (!includeFolders)
        {
            var collections = await _dbContext.MockCollections
                .Select(c => new
                {
                    c.Id,
                    c.Name,
                    c.Description,
                    c.Color,
                    c.CreatedAt,
                    c.UpdatedAt,
                    MockCount = c.MockResponses.Count
                })
                .OrderByDescending(c => c.CreatedAt)
                .ToListAsync();

            return Ok(collections);
        }

        var collectionsWithFolders = await _dbContext.MockCollections
            .OrderByDescending(c => c.CreatedAt)
            .Select(c => new
            {
                c.Id,
                c.Name,
                c.Description,
                c.Color,
                c.CreatedAt,
                c.UpdatedAt,
                MockCount = c.MockResponses.Count,
                Folders = c.Folders.Select(f => new
                {
                    f.Id,
                    f.CollectionId,
                    f.ParentFolderId,
                    f.Name,
                    f.Color,
                    f.CreatedAt,
                    f.UpdatedAt,
                    MockCount = f.MockResponses.Count
                }).OrderBy(f => f.Name).ToList()
            })
            .ToListAsync();

        return Ok(collectionsWithFolders);
    }

    /// <summary>
    /// List folders for a collection (flat list with ParentFolderId for building tree)
    /// </summary>
    [HttpGet("{id}/folders")]
    public async Task<IActionResult> GetFolders(int id)
    {
        var collectionExists = await _dbContext.MockCollections.AnyAsync(c => c.Id == id);
        if (!collectionExists)
            return NotFound(new { Error = "Collection not found" });

        var folders = await _dbContext.MockFolders
            .Where(f => f.CollectionId == id)
            .Select(f => new
            {
                f.Id,
                f.CollectionId,
                f.ParentFolderId,
                f.Name,
                f.Color,
                f.CreatedAt,
                f.UpdatedAt,
                MockCount = f.MockResponses.Count
            })
            .OrderBy(f => f.Name)
            .ToListAsync();

        return Ok(folders);
    }

    /// <summary>
    /// Create a folder in a collection
    /// </summary>
    [HttpPost("{id}/folders")]
    public async Task<IActionResult> CreateFolder(int id, [FromBody] MockFolder folder)
    {
        var collection = await _dbContext.MockCollections.FindAsync(id);
        if (collection == null)
            return NotFound(new { Error = "Collection not found" });

        folder.CollectionId = id;
        folder.Id = 0;
        folder.CreatedAt = DateTime.UtcNow;
        folder.UpdatedAt = null;

        if (folder.ParentFolderId.HasValue)
        {
            var parent = await _dbContext.MockFolders
                .FirstOrDefaultAsync(f => f.Id == folder.ParentFolderId.Value && f.CollectionId == id);
            if (parent == null)
                return BadRequest(new { Error = "Parent folder not found or does not belong to this collection" });
        }

        _dbContext.MockFolders.Add(folder);
        await _dbContext.SaveChangesAsync();

        _logger.LogInformation("Folder created: Id={Id}, Name={Name}, CollectionId={CollectionId}",
            folder.Id, folder.Name, id);

        var created = new
        {
            folder.Id,
            folder.CollectionId,
            folder.ParentFolderId,
            folder.Name,
            folder.Color,
            folder.CreatedAt,
            folder.UpdatedAt
        };
        return CreatedAtAction(nameof(GetFolders), new { id }, created);
    }

    /// <summary>
    /// Get a specific collection with its mocks
    /// </summary>
    [HttpGet("{id}")]
    public async Task<IActionResult> GetCollection(int id)
    {
        var collection = await _dbContext.MockCollections
            .Include(c => c.MockResponses)
            .FirstOrDefaultAsync(c => c.Id == id);

        if (collection == null)
            return NotFound(new { Error = "Collection not found" });

        return Ok(collection);
    }

    /// <summary>
    /// Create a new collection
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> CreateCollection([FromBody] MockCollection collection)
    {
        collection.CreatedAt = DateTime.UtcNow;
        collection.UpdatedAt = null;

        _dbContext.MockCollections.Add(collection);
        await _dbContext.SaveChangesAsync();

        _logger.LogInformation("New collection created: Id={Id}, Name={Name}", collection.Id, collection.Name);

        return CreatedAtAction(nameof(GetCollection), new { id = collection.Id }, collection);
    }

    /// <summary>
    /// Update a collection
    /// </summary>
    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateCollection(int id, [FromBody] MockCollection collection)
    {
        var existing = await _dbContext.MockCollections.FindAsync(id);

        if (existing == null)
            return NotFound(new { Error = "Collection not found" });

        existing.Name = collection.Name;
        existing.Description = collection.Description;
        existing.Color = collection.Color;
        existing.UpdatedAt = DateTime.UtcNow;

        await _dbContext.SaveChangesAsync();

        _logger.LogInformation("Collection updated: Id={Id}", id);

        return Ok(existing);
    }

    /// <summary>
    /// Delete a collection. When deleteMocks=true, all mocks in the collection are deleted; otherwise their CollectionId is set to null.
    /// </summary>
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteCollection(int id, [FromQuery] bool deleteMocks = false)
    {
        var collection = await _dbContext.MockCollections
            .Include(c => c.MockResponses)
            .FirstOrDefaultAsync(c => c.Id == id);

        if (collection == null)
            return NotFound(new { Error = "Collection not found" });

        if (deleteMocks)
        {
            var mockIds = collection.MockResponses.Select(m => m.Id).ToList();
            _dbContext.MockResponses.RemoveRange(collection.MockResponses);
            foreach (var mockId in mockIds)
                _sequenceStateManager.Reset(mockId);
        }
        else
        {
            foreach (var mock in collection.MockResponses)
            {
                mock.CollectionId = null;
                mock.FolderId = null;
            }
        }

        _dbContext.MockCollections.Remove(collection);
        await _dbContext.SaveChangesAsync();

        _logger.LogInformation("Collection deleted: Id={Id}, DeleteMocks={DeleteMocks}", id, deleteMocks);

        return NoContent();
    }

    /// <summary>
    /// Export a collection (folders, mocks and their responses) as JSON. See ICollectionTransferService for the format.
    /// </summary>
    [HttpPost("{id}/export")]
    public async Task<IActionResult> ExportCollection(int id)
    {
        var export = await _transferService.ExportAsync(id);
        return export == null ? NotFound(new { Error = "Collection not found" }) : Ok(export);
    }

    /// <summary>
    /// Import a collection from JSON. Accepts the current export format and the legacy rules/sequenceItems format.
    /// </summary>
    [HttpPost("import")]
    public async Task<IActionResult> ImportCollection([FromBody] JsonElement importData)
    {
        var result = await _transferService.ImportAsync(importData, new CollectionImportOptions { Source = "admin api" });

        if (result.Skipped)
            return BadRequest(new { Error = "Invalid import data format: " + result.SkipReason });

        var message = $"Successfully imported collection '{result.CollectionName}' with {result.ImportedCount} mock(s)";
        if (result.SkippedDuplicates > 0)
            message += $". {result.SkippedDuplicates} duplicate(s) (same method and route) skipped";
        if (result.SkippedInvalid > 0)
            message += $". {result.SkippedInvalid} invalid mock(s) skipped";

        return Ok(new
        {
            Message = message,
            CollectionId = result.CollectionId,
            ImportedCount = result.ImportedCount,
            SkippedDuplicates = result.SkippedDuplicates,
            SkippedInvalid = result.SkippedInvalid
        });
    }
}
