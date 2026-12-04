namespace Mocklab.Host.Models;

/// <summary>
/// A mock endpoint: describes which requests it matches and owns the responses it can return.
/// </summary>
public class MockResponse
{
    public int Id { get; set; }

    /// <summary>HTTP method (GET, POST, PUT, DELETE, ...)</summary>
    public string HttpMethod { get; set; } = string.Empty;

    /// <summary>Route pattern, e.g. /api/users/{id}</summary>
    public string Route { get; set; } = string.Empty;

    /// <summary>Optional query string that must match, e.g. ?page=1&amp;size=10</summary>
    public string? QueryString { get; set; }

    /// <summary>Optional request body fragment that must be contained in the incoming body</summary>
    public string? RequestBody { get; set; }

    public string? Description { get; set; }

    /// <summary>Optional collection this mock belongs to</summary>
    public int? CollectionId { get; set; }

    /// <summary>Optional folder within the collection (null = root)</summary>
    public int? FolderId { get; set; }

    /// <summary>
    /// When true the mock serves its <see cref="ResponseKind.Step"/> responses in order instead of evaluating
    /// conditional responses. Falls back to the default response when there are no steps.
    /// </summary>
    public bool IsSequential { get; set; } = false;

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }

    /// <summary>
    /// All responses of this mock: exactly one <see cref="ResponseKind.Default"/>, any number of
    /// <see cref="ResponseKind.Conditional"/> and <see cref="ResponseKind.Step"/> entries.
    /// </summary>
    public ICollection<ResponseVariant> Responses { get; set; } = new List<ResponseVariant>();
}
