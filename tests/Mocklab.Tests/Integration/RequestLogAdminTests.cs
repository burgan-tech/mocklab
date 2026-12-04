using System.Net;
using System.Text;
using System.Text.Json.Nodes;

namespace Mocklab.Tests.Integration;

/// <summary>
/// Request log listing: filters, search, pagination, ordering, detail, recent count and clear.
/// Uses its own factory instance because <c>clear</c> wipes the table.
/// </summary>
public class RequestLogAdminTests : IAsyncLifetime
{
    private readonly MocklabWebAppFactory _factory = new();
    private HttpClient _client = null!;
    private int _matchedMock;

    public async Task InitializeAsync()
    {
        _client = _factory.CreateClient();
        _matchedMock = await _client.CreateMockAsync("GET", "/lg/hit", "{\"ok\": true}", extra: new { description = "the hit mock" });

        await _client.GetAsync("/lg/hit");                                              // matched, 200, GET
        await _client.GetAsync("/lg/miss");                                             // unmatched, 404, GET
        await _client.PostAsync("/lg/post", new StringContent("{\"needle\": 1}", Encoding.UTF8, "application/json")); // unmatched, 404, POST, body
    }

    public Task DisposeAsync()
    {
        _factory.Dispose();
        return Task.CompletedTask;
    }

    private async Task<JsonNode> LogsAsync(string query) => await _client.GetJsonAsync("/_admin/logs" + query);

    private static List<string> Routes(JsonNode page) =>
        page["data"]!.AsArray().Select(l => l!["route"]!.GetValue<string>()).ToList();

    [Fact]
    public async Task Newest_first_with_total_count_and_page_metadata()
    {
        var page = await LogsAsync("");

        Assert.Equal(3, page["totalCount"]!.GetValue<int>());
        Assert.Equal(1, page["page"]!.GetValue<int>());
        Assert.Equal(50, page["pageSize"]!.GetValue<int>());
        Assert.Equal(["/lg/post", "/lg/miss", "/lg/hit"], Routes(page));
    }

    [Fact]
    public async Task Pagination_walks_the_list_without_changing_the_total()
    {
        var first = await LogsAsync("?pageSize=2&page=1");
        var second = await LogsAsync("?pageSize=2&page=2");

        Assert.Equal(3, first["totalCount"]!.GetValue<int>());
        Assert.Equal(["/lg/post", "/lg/miss"], Routes(first));
        Assert.Equal(["/lg/hit"], Routes(second));
        Assert.Equal(3, second["totalCount"]!.GetValue<int>());
    }

    [Theory]
    [InlineData("?method=POST", "/lg/post")]
    [InlineData("?isMatched=true", "/lg/hit")]
    [InlineData("?statusCode=200", "/lg/hit")]
    [InlineData("?route=miss", "/lg/miss")]
    [InlineData("?search=needle", "/lg/post")]
    [InlineData("?search=the%20hit", "/lg/hit")]
    [InlineData("?method=GET&isMatched=false", "/lg/miss")]
    public async Task Filters_narrow_the_list(string query, string expectedRoute)
    {
        var page = await LogsAsync(query);

        Assert.Equal([expectedRoute], Routes(page));
        Assert.Equal(1, page["totalCount"]!.GetValue<int>());
    }

    [Fact]
    public async Task Time_window_filters_use_the_log_timestamp()
    {
        var past = DateTime.UtcNow.AddHours(-1).ToString("o");
        var future = DateTime.UtcNow.AddHours(1).ToString("o");

        Assert.Equal(3, (await LogsAsync($"?from={Uri.EscapeDataString(past)}"))["totalCount"]!.GetValue<int>());
        Assert.Equal(0, (await LogsAsync($"?to={Uri.EscapeDataString(past)}"))["totalCount"]!.GetValue<int>());
        Assert.Equal(3, (await LogsAsync($"?from={Uri.EscapeDataString(past)}&to={Uri.EscapeDataString(future)}"))["totalCount"]!.GetValue<int>());
    }

    [Fact]
    public async Task Detail_carries_the_matched_mock_and_recent_count_counts_the_window()
    {
        var hit = (await LogsAsync("?isMatched=true"))["data"]![0]!;
        var detail = await _client.GetJsonAsync($"/_admin/logs/{hit["id"]!.GetValue<int>()}");

        Assert.Equal(_matchedMock, detail["matchedMockId"]!.GetValue<int>());
        Assert.Equal("the hit mock", detail["matchedMockDescription"]!.GetValue<string>());
        Assert.Equal(200, detail["responseStatusCode"]!.GetValue<int>());
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/_admin/logs/999999")).StatusCode);

        var recent = await _client.GetJsonAsync("/_admin/logs/count?minutes=10");
        Assert.Equal(3, recent["count"]!.GetValue<int>());
        Assert.Equal(10, recent["minutes"]!.GetValue<int>());
    }

    [Fact]
    public async Task Clear_deletes_everything_and_reports_the_count()
    {
        var cleared = JsonNode.Parse(await (await _client.DeleteAsync("/_admin/logs/clear")).Content.ReadAsStringAsync())!;

        Assert.Equal(3, cleared["deletedCount"]!.GetValue<int>());
        Assert.Equal(0, (await LogsAsync(""))["totalCount"]!.GetValue<int>());
    }
}
