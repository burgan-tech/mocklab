using Mocklab.Host.Models;
using Mocklab.Host.Services;

namespace Mocklab.Tests.Integration;

/// <summary>
/// Candidate selection of <see cref="MockMatcher"/> against a real DbContext: method and activity filters,
/// query-string rules, the three match tiers and the body-fragment preference.
/// </summary>
public class MockMatcherTests(MocklabWebAppFactory factory) : IClassFixture<MocklabWebAppFactory>
{
    private Task<int> AddAsync(string method, string route, string? query = null, string? requestBody = null, bool active = true) =>
        factory.WithDbAsync(async db =>
        {
            var mock = new MockResponse
            {
                HttpMethod = method, Route = route, QueryString = query, RequestBody = requestBody, IsActive = active,
                Responses = { ResponseVariant.CreateDefault() }
            };
            db.MockResponses.Add(mock);
            await db.SaveChangesAsync();
            return mock.Id;
        });

    private Task<int?> FindAsync(string method, string path, string query = "", string? body = null) =>
        factory.WithDbAsync(async db => (await new MockMatcher(db).FindAsync(method, path, query, body))?.Id);

    [Fact]
    public async Task Method_and_inactive_filters_apply_before_any_route_logic()
    {
        var post = await AddAsync("POST", "/mm1/x");
        await AddAsync("GET", "/mm1/x", active: false);

        Assert.Equal(post, await FindAsync("POST", "/mm1/x"));
        Assert.Null(await FindAsync("GET", "/mm1/x"));
    }

    [Fact]
    public async Task Mocks_with_a_query_string_match_only_that_query_but_still_match_requests_without_one()
    {
        var withQuery = await AddAsync("GET", "/mm2/q", query: "?a=1");

        Assert.Equal(withQuery, await FindAsync("GET", "/mm2/q", "?a=1"));
        Assert.Equal(withQuery, await FindAsync("GET", "/mm2/q"));
        Assert.Null(await FindAsync("GET", "/mm2/q", "?a=2"));
    }

    [Fact]
    public async Task Parametric_routes_match_multi_segment_templates_and_lose_to_exact_routes()
    {
        var template = await AddAsync("GET", "/mm3/users/{userId}/posts/{postId}");
        var exact = await AddAsync("GET", "/mm3/users/1/posts/2");

        Assert.Equal(exact, await FindAsync("GET", "/mm3/users/1/posts/2"));
        Assert.Equal(template, await FindAsync("GET", "/mm3/users/9/posts/8"));
        Assert.Null(await FindAsync("GET", "/mm3/users/9/posts"));
    }

    [Fact]
    public async Task Contains_fallback_prefers_the_body_fragment_match_then_a_bodiless_mock()
    {
        var bodiless = await AddAsync("POST", "/mm4/base");
        var fragment = await AddAsync("POST", "/mm4/base", requestBody: "\"type\":\"refund\"");

        Assert.Equal(fragment, await FindAsync("POST", "/mm4/base/deeper", body: "{\"TYPE\":\"REFUND\"}"));
        Assert.Equal(bodiless, await FindAsync("POST", "/mm4/base/deeper", body: "{\"type\":\"sale\"}"));
        Assert.Equal(bodiless, await FindAsync("POST", "/mm4/base/deeper"));
    }

    [Fact]
    public async Task A_single_candidate_is_returned_even_when_its_body_fragment_does_not_match()
    {
        var only = await AddAsync("POST", "/mm5/only", requestBody: "needle");

        Assert.Equal(only, await FindAsync("POST", "/mm5/only", body: "haystack"));
    }

    [Fact]
    public async Task Several_fragment_mocks_and_no_bodiless_one_yield_no_match_when_nothing_fits()
    {
        await AddAsync("POST", "/mm6/multi", requestBody: "alpha");
        await AddAsync("POST", "/mm6/multi", requestBody: "beta");

        Assert.Null(await FindAsync("POST", "/mm6/multi", body: "gamma"));
    }

    [Fact]
    public async Task Among_equal_candidates_the_oldest_mock_wins_in_every_tier()
    {
        var exactOld = await AddAsync("GET", "/mm7/same");
        await AddAsync("GET", "/mm7/same");
        var paramOld = await AddAsync("GET", "/mm7/p/{a}");
        await AddAsync("GET", "/mm7/p/{b}");
        var containsOld = await AddAsync("GET", "/mm7/c");
        await AddAsync("GET", "/mm7/c/d");

        Assert.Equal(exactOld, await FindAsync("GET", "/mm7/same"));
        Assert.Equal(paramOld, await FindAsync("GET", "/mm7/p/1"));
        Assert.Equal(containsOld, await FindAsync("GET", "/mm7/c/d/e"));
    }

    [Theory]
    [InlineData("/mm8/exact", "/mm8/exact")]
    [InlineData("/mm8/users/{id}", "/mm8/users/5")]
    [InlineData("/mm8/base", "/mm8/base/deeper")]
    public async Task The_matched_mock_carries_its_responses_in_every_tier(string route, string path)
    {
        await AddAsync("GET", route);

        var responses = await factory.WithDbAsync(async db =>
            (await new MockMatcher(db).FindAsync("GET", path, "", null))?.Responses.Count);

        Assert.Equal(1, responses);
    }
}
