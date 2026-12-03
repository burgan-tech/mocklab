using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Mocklab.Host.Services;

namespace Mocklab.Tests.Unit;

public class ScribanTemplateProcessorTests
{
    private readonly ScribanTemplateProcessor _sut = new(NullLogger<ScribanTemplateProcessor>.Instance);

    private static HttpRequest Request(string method = "GET", string path = "/api/test",
        IDictionary<string, string>? headers = null, string? query = null)
    {
        var ctx = new DefaultHttpContext();
        ctx.Request.Method = method;
        ctx.Request.Path = path;
        if (query != null) ctx.Request.QueryString = new QueryString(query);
        if (headers != null)
            foreach (var h in headers) ctx.Request.Headers[h.Key] = h.Value;
        return ctx.Request;
    }

    [Fact]
    public void Templates_without_braces_are_returned_untouched()
    {
        const string body = "{\"plain\": true}";
        Assert.Equal(body, _sut.ProcessTemplate(body, Request()));
    }

    [Fact]
    public void Legacy_randomUUID_placeholder_still_renders_a_guid()
    {
        var output = _sut.ProcessTemplate("{\"id\": \"{{$randomUUID}}\"}", Request());

        var value = output.Split('"')[3];
        Assert.True(Guid.TryParse(value, out _), output);
    }

    [Fact]
    public void Legacy_randomInt_range_is_honoured()
    {
        var output = _sut.ProcessTemplate("{{$randomInt(5,5)}}", Request());

        Assert.Equal("5", output);
    }

    [Fact]
    public void Legacy_request_placeholders_map_to_scriban_request_object()
    {
        var request = Request("POST", "/api/orders",
            headers: new Dictionary<string, string> { ["X-Api-Key"] = "k-1" },
            query: "?page=3");

        var output = _sut.ProcessTemplate(
            "{{$request.method}}|{{$request.path}}|{{$request.header.X-Api-Key}}|{{$request.query.page}}",
            request);

        Assert.Equal("POST|/api/orders|k-1|3", output);
    }

    [Fact]
    public void Request_body_is_navigable_when_json_and_raw_otherwise()
    {
        var json = new TemplateRequestContext { RequestBody = "{\"account\": {\"name\": \"Main\"}, \"amount\": 12}" };
        var raw = new TemplateRequestContext { RequestBody = "not json" };

        Assert.Equal("Main/12", _sut.ProcessTemplate("{{ request.body.account.name }}/{{ request.body.amount }}", Request("POST"), json));
        Assert.Equal("12", _sut.ProcessTemplate("{{ body('amount') }}", Request("POST"), json)); // body() only returns top-level scalars
        Assert.Equal("not json", _sut.ProcessTemplate("{{ request.body }}", Request("POST"), raw));
        Assert.Equal("not json", _sut.ProcessTemplate("{{ request.body_raw }}", Request("POST"), raw));
    }

    [Fact]
    public void Route_parameters_and_top_level_headers_are_exposed()
    {
        var context = new TemplateRequestContext
        {
            RouteParams = new Dictionary<string, string> { ["id"] = "42" }
        };
        var request = Request(headers: new Dictionary<string, string> { ["X-Correlation-Id"] = "corr-1" });

        var output = _sut.ProcessTemplate("{{ request.route.id }}|{{ headers[\"x-correlation-id\"] }}", request, context);

        Assert.Equal("42|corr-1", output);
    }

    [Fact]
    public void Data_buckets_are_available_by_name_and_through_random_item()
    {
        var buckets = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase)
        {
            ["persons"] = JsonToScribanHelper.FromJson("[{\"name\": \"Ada\"}, {\"name\": \"Ada\"}]")!
        };
        var context = new TemplateRequestContext { Buckets = buckets };

        var output = _sut.ProcessTemplate("{{ persons[1].name }}|{{ random_item('persons').name }}|{{ persons | array.size }}",
            Request(), context);

        Assert.Equal("Ada|Ada|2", output);
    }

    [Fact]
    public void Control_flow_and_helpers_work()
    {
        var context = new TemplateRequestContext { RequestBody = "{\"type\": \"SAVINGS\"}" };

        var output = _sut.ProcessTemplate(
            "{{ if request.body.type == 'SAVINGS' }}S{{ else }}O{{ end }}-{{ helpers.rand_int(7, 7) }}-{{ upper 'ok' }}",
            Request("POST"), context);

        Assert.Equal("S-7-OK", output);
    }

    [Fact]
    public void Parse_errors_fall_back_to_the_original_template()
    {
        const string broken = "{{ if }}";

        Assert.Equal(broken, _sut.ProcessTemplate(broken, Request()));
    }
}
