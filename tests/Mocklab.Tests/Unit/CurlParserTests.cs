using Mocklab.Host.Services;

namespace Mocklab.Tests.Unit;

public class CurlParserTests
{
    [Fact]
    public void Parses_method_url_headers_and_body()
    {
        var result = CurlParser.Parse(
            "curl -X PUT https://api.example.com/v1/items/3 -H \"Accept: application/json\" -H 'X-Key: a:b' -d '{\"n\": 1}'");

        Assert.Equal("PUT", result.Method);
        Assert.Equal("https://api.example.com/v1/items/3", result.Url);
        Assert.Equal("application/json", result.Headers["Accept"]);
        Assert.Equal("a:b", result.Headers["X-Key"]);
        Assert.Equal("{\"n\": 1}", result.Body);
    }

    [Fact]
    public void A_body_turns_an_implicit_GET_into_POST_but_an_explicit_method_wins()
    {
        var implicitPost = CurlParser.Parse("curl https://x.io/a --data-raw 'k=v'");
        var explicitPatch = CurlParser.Parse("curl --request patch https://x.io/a --data 'k=v'");

        Assert.Equal("POST", implicitPost.Method);
        Assert.Equal("PATCH", explicitPatch.Method);
    }

    [Fact]
    public void Line_continuations_and_quoted_whitespace_are_handled()
    {
        var result = CurlParser.Parse("curl 'https://x.io/q' \\\n  -H 'User-Agent: my agent' \\\r\n  --data-binary \"a b\"");

        Assert.Equal("https://x.io/q", result.Url);
        Assert.Equal("my agent", result.Headers["User-Agent"]);
        Assert.Equal("a b", result.Body);
    }

    [Fact]
    public void Cookie_user_agent_and_referer_shorthands_become_headers()
    {
        var result = CurlParser.Parse("curl -b 'sid=1' -A agent -e https://ref.io https://x.io/");

        Assert.Equal("sid=1", result.Headers["Cookie"]);
        Assert.Equal("agent", result.Headers["User-Agent"]);
        Assert.Equal("https://ref.io", result.Headers["Referer"]);
        Assert.Equal("https://x.io/", result.Url);
    }

    [Fact]
    public void Boolean_flags_and_flags_with_values_are_skipped_without_eating_the_url()
    {
        var result = CurlParser.Parse("curl -s -k --compressed -u user:pass --max-time 5 -o out.txt https://x.io/z");

        Assert.Equal("https://x.io/z", result.Url);
        Assert.Equal("GET", result.Method);
        Assert.Empty(result.Headers);
        Assert.Null(result.Body);
    }

    [Fact]
    public void Url_without_scheme_is_accepted_and_the_curl_prefix_is_optional()
    {
        var result = CurlParser.Parse("-X DELETE example.com/r");

        Assert.Equal("example.com/r", result.Url);
        Assert.Equal("DELETE", result.Method);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("curl -X GET")]
    public void Missing_command_or_url_throws(string command)
    {
        Assert.Throws<ArgumentException>(() => CurlParser.Parse(command));
    }
}
