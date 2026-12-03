using System.Diagnostics;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Mocklab.Host.Constants;
using Mocklab.Host.Data;
using Mocklab.Host.Extensions;
using Mocklab.Host.Models;
using Mocklab.Host.Services;

namespace Mocklab.Host.Controllers;

[ApiController]
[ApiExplorerSettings(IgnoreApi = true)]
public class CatchAllController(
    ILogger<CatchAllController> logger,
    MocklabDbContext dbContext,
    IOptions<MocklabOptions> options,
    ITemplateProcessor templateProcessor,
    IMockMatcher mockMatcher,
    IResponseResolver responseResolver) : ControllerBase
{
    private readonly ILogger<CatchAllController> _logger = logger;
    private readonly MocklabDbContext _dbContext = dbContext;
    private readonly MocklabOptions _options = options.Value;
    private readonly ITemplateProcessor _templateProcessor = templateProcessor;
    private readonly IMockMatcher _mockMatcher = mockMatcher;
    private readonly IResponseResolver _responseResolver = responseResolver;

    // Catches all routes except _admin - regardless of HTTP method
    [Route("{**catchAll}")]
    [HttpGet]
    [HttpPost]
    [HttpPut]
    [HttpDelete]
    [HttpPatch]
    [HttpHead]
    [HttpOptions]
    public async Task<IActionResult> HandleAllRequests(string? catchAll)
    {
        var fullPath = Request.Path.Value ?? string.Empty;
        var requestMethod = Request.Method;

        // Strip route prefix to get the actual path for matching
        var prefix = string.IsNullOrEmpty(_options.RoutePrefix)
            ? ""
            : "/" + _options.RoutePrefix.Trim('/');
        var requestPath = !string.IsNullOrEmpty(prefix) && fullPath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            ? fullPath[prefix.Length..]
            : fullPath;

        // Skip admin and framework routes - let them be handled by their own handlers
        if (requestPath.StartsWith("/_admin", StringComparison.OrdinalIgnoreCase) ||
            requestPath.StartsWith("/openapi", StringComparison.OrdinalIgnoreCase) ||
            requestPath.StartsWith("/swagger", StringComparison.OrdinalIgnoreCase))
        {
            return NotFound();
        }

        var queryString = Request.QueryString.Value ?? string.Empty;

        // Read request body (if exists)
        string? requestBody = null;
        if (Request.ContentLength > 0 && (requestMethod == HttpConstants.MethodPost || requestMethod == HttpConstants.MethodPut || requestMethod == HttpConstants.MethodPatch))
        {
            using var reader = new StreamReader(Request.Body);
            requestBody = await reader.ReadToEndAsync();
        }

        _logger.LogInformation(
            "Request: {Method} {Path}{QueryString}",
            requestMethod,
            requestPath,
            queryString
        );

        // Start timing the request
        var stopwatch = Stopwatch.StartNew();

        // Find matching mock response from database (with its responses)
        var mockResponse = await _mockMatcher.FindAsync(requestMethod, requestPath, queryString, requestBody);

        IActionResult result;
        int responseStatusCode;
        string? templateError = null;

        var selected = mockResponse == null
            ? null
            : _responseResolver.Resolve(mockResponse, Request, requestBody, requestPath);

        if (mockResponse != null && selected != null)
        {
            _logger.LogInformation(
                "Mock response found: Id={Id}, Description={Description}, Response={Kind}/{ResponseId}",
                mockResponse.Id, mockResponse.Description, selected.Kind, selected.Id);

            // Build template context once (route params, request body, data buckets) for body and header value processing
            var templateContext = new TemplateRequestContext
            {
                RouteParams = RuleEvaluator.GetRouteParameters(mockResponse.Route, requestPath),
                RequestBody = requestBody
            };
            if (mockResponse.CollectionId.HasValue)
            {
                var bucketEntities = await _dbContext.DataBuckets
                    .Where(b => b.CollectionId == mockResponse.CollectionId.Value)
                    .ToListAsync();
                var buckets = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                foreach (var b in bucketEntities)
                {
                    var obj = JsonToScribanHelper.FromJson(b.Data);
                    if (obj != null)
                        buckets[b.Name] = obj;
                }
                templateContext.Buckets = buckets;
            }

            // Step 1: Response headers (values are templates too)
            foreach (var header in selected.Headers)
            {
                if (string.IsNullOrWhiteSpace(header.Key)) continue;
                var processedValue = _templateProcessor.ProcessTemplate(header.Value ?? string.Empty, Request, templateContext);
                Response.Headers.Append(header.Key, processedValue);
            }

            // Step 2: Delay
            if (selected.DelayMs is > 0)
            {
                _logger.LogInformation("Applying delay: {DelayMs}ms for Mock Id={Id}", selected.DelayMs.Value, mockResponse.Id);
                await Task.Delay(selected.DelayMs.Value);
            }

            // Step 3: Body template.
            // On template errors the raw body is returned; surface the error via header + request log
            // so a single bad token doesn't silently disable the whole template.
            var renderResult = _templateProcessor.ProcessTemplateDetailed(selected.ResponseBody, Request, templateContext);
            var processedBody = renderResult.Output;
            if (renderResult.Error != null)
            {
                templateError = renderResult.Error.ReplaceLineEndings(" ");
                if (templateError.Length > 500)
                    templateError = templateError[..500];
                Response.Headers["X-Mocklab-Template-Error"] = templateError;
            }

            // Step 4: Return as ContentResult to avoid deserialize/re-serialize issues (JsonSerializer caused a 204 bug before)
            responseStatusCode = selected.StatusCode;
            result = new ContentResult
            {
                StatusCode = selected.StatusCode,
                Content = processedBody,
                ContentType = selected.ContentType
            };
        }
        else
        {
            // No match found
            _logger.LogWarning("Mock response not found: {Method} {Path}", requestMethod, requestPath);
            responseStatusCode = 404;
            result = NotFound(new
            {
                Error = "Mock response not found",
                Request = new
                {
                    Method = requestMethod,
                    Path = requestPath,
                    QueryString = queryString,
                    Body = requestBody
                },
                Message = "No mock response found for this request. Please add a mock response to the database.",
                Timestamp = DateTime.UtcNow
            });
        }

        stopwatch.Stop();

        // Log the request
        // A mock without a usable response answered 404: keep its id for diagnosis but do not count it as matched.
        await LogRequestAsync(requestMethod, requestPath, queryString, requestBody, mockResponse, selected != null, responseStatusCode, stopwatch.ElapsedMilliseconds, templateError);

        return result;
    }

    private async Task LogRequestAsync(
        string method, string path, string? queryString, string? requestBody,
        Models.MockResponse? matchedMock, bool isMatched, int responseStatusCode, long responseTimeMs, string? templateError = null)
    {
        try
        {
            var requestLog = new RequestLog
            {
                HttpMethod = method,
                Route = path,
                QueryString = string.IsNullOrEmpty(queryString) ? null : queryString,
                RequestBody = requestBody,
                RequestHeaders = SerializeHeaders(Request.Headers),
                MatchedMockId = matchedMock?.Id,
                MatchedMockDescription = matchedMock?.Description,
                ResponseStatusCode = responseStatusCode,
                IsMatched = isMatched,
                Timestamp = DateTime.UtcNow,
                ResponseTimeMs = responseTimeMs,
                TemplateError = templateError
            };

            _dbContext.RequestLogs.Add(requestLog);
            await _dbContext.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to log request: {Method} {Path}", method, path);
        }
    }

    private static string SerializeHeaders(IHeaderDictionary headers)
    {
        var dict = headers.ToDictionary(h => h.Key, h => h.Value.ToString());
        return JsonSerializer.Serialize(dict);
    }
}
