using System.Net;
using System.Net.Http.Json;
using CDTN.API.Infrastructure.AI;
using CDTN.BLL.AI;
using CDTN.BLL.Common;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CDTN.Tests;

public sealed class GeminiTopicSuggestionProviderTests
{
    private static readonly TopicSuggestionCriteria Criteria = new("AI", "ASP.NET", null, "?ng d?ng qu?n lý", null, null);

    [Fact]
    public async Task Valid_json_is_mapped()
    {
        var handler = new StubHandler((request, _) =>
        {
            Assert.Equal("/v1beta/models/gemini-3.5-flash-lite:generateContent", request.RequestUri!.PathAndQuery);
            Assert.Equal("key", request.Headers.GetValues("x-goog-api-key").Single());
            return Task.FromResult(JsonResponse("""{"candidates":[{"content":{"parts":[{"text":"{\"suggestions\":[{\"title\":\"T\",\"description\":\"D\",\"objective\":\"O\",\"expectedFunctions\":[\"F\"],\"technologies\":[\"C#\"],\"scope\":\"S\",\"difficulty\":\"MEDIUM\"}]}"}]}}]}"""));
        });

        var result = await Create(handler).GenerateAsync(Criteria);

        Assert.Equal("T", Assert.Single(result.Suggestions).Title);
    }

    [Fact]
    public async Task Missing_candidates_is_invalid_response()
    {
        var ex = await Assert.ThrowsAsync<AiProviderException>(() => Create(new StubHandler((_, _) => Task.FromResult(JsonResponse("{}")))).GenerateAsync(Criteria));
        Assert.Equal(ErrorCodes.AiInvalidResponse, ex.Code);
    }

    [Fact]
    public async Task Invalid_json_is_invalid_response()
    {
        var ex = await Assert.ThrowsAsync<AiProviderException>(() => Create(new StubHandler((_, _) => Task.FromResult(JsonResponse("""{"candidates":[{"content":{"parts":[{"text":"not-json"}]}}]}""")))).GenerateAsync(Criteria));
        Assert.Equal(ErrorCodes.AiInvalidResponse, ex.Code);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, 400)]
    [InlineData(HttpStatusCode.Unauthorized, 401)]
    [InlineData(HttpStatusCode.Forbidden, 403)]
    [InlineData(HttpStatusCode.NotFound, 404)]
    [InlineData(HttpStatusCode.TooManyRequests, 429)]
    [InlineData(HttpStatusCode.ServiceUnavailable, 503)]
    public async Task Provider_status_is_preserved(HttpStatusCode providerStatus, int expectedStatus)
    {
        var ex = await Assert.ThrowsAsync<AiProviderException>(() =>
            Create(new StubHandler((_, _) => Task.FromResult(new HttpResponseMessage(providerStatus)))).GenerateAsync(Criteria));
        Assert.Equal(expectedStatus, ex.StatusCode);
    }

    [Fact]
    public async Task Timeout_is_ai_timeout()
    {
        var ex = await Assert.ThrowsAsync<AiProviderException>(() =>
            Create(new StubHandler(async (_, ct) =>
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, ct);
                return new HttpResponseMessage(HttpStatusCode.OK);
            }), TimeSpan.FromMilliseconds(20)).GenerateAsync(Criteria));
        Assert.Equal(ErrorCodes.AiTimeout, ex.Code);
    }

    private static GeminiTopicSuggestionProvider Create(HttpMessageHandler handler, TimeSpan? timeout = null) =>
        new(new HttpClient(handler)
        {
            BaseAddress = new Uri("https://generativelanguage.googleapis.com/v1beta/"),
            Timeout = timeout ?? TimeSpan.FromSeconds(10)
        },
            Options.Create(new AiOptions { ApiKey = "key", Model = "gemini-3.5-flash-lite" }),
            NullLogger<GeminiTopicSuggestionProvider>.Instance);

    private static HttpResponseMessage JsonResponse(string json) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json")
    };

    private sealed class StubHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => handler(request, cancellationToken);
    }
}
