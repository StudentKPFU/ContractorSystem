using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using IncidentService.Application.Catalog;
using IncidentService.Application.Reports;
using IncidentService.Infrastructure.Ai;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace Integration.Tests.Reports;

/// <summary>Проверяет HTTP-контракт адаптера DeepSeek без обращения к внешнему сервису.</summary>
public sealed class DeepSeekReportCategoryAdvisorTests
{
    private static readonly CategoryOption[] Categories =
    [
        new("HEATING", "Отопление"),
        new("WATER", "Вода"),
    ];

    [Fact]
    public async Task Advise_ValidResponse_ReturnsAdviceAndSendsSafeRequest()
    {
        var handler = new RecordingHandler(_ => ChatResponse(
            """{"categoryCode":"WATER","reason":"В описании указана вода."}"""));
        var advisor = CreateAdvisor(handler);

        var advice = await advisor.AdviseAsync(
            "В подъезде течёт вода.",
            "HOUSE",
            Categories,
            CancellationToken.None);

        Assert.NotNull(advice);
        Assert.Equal("WATER", advice.CategoryCode);
        Assert.Equal("В описании указана вода.", advice.Reason);
        Assert.Equal("Bearer test-secret", handler.Authorization);
        Assert.Equal("https://api.deepseek.test/chat/completions", handler.RequestUri?.ToString());

        using var request = JsonDocument.Parse(handler.RequestBody!);
        var root = request.RootElement;

        Assert.Equal("deepseek-flash", root.GetProperty("model").GetString());
        Assert.Equal(0, root.GetProperty("temperature").GetDouble());
        Assert.Equal("json_object", root.GetProperty("response_format").GetProperty("type").GetString());
        Assert.Equal("disabled", root.GetProperty("thinking").GetProperty("type").GetString());

        var messages = root.GetProperty("messages");
        Assert.Equal(2, messages.GetArrayLength());
        Assert.Equal("system", messages[0].GetProperty("role").GetString());
        Assert.Equal("user", messages[1].GetProperty("role").GetString());
        Assert.DoesNotContain("test-secret", handler.RequestBody, StringComparison.Ordinal);

        using var userPayload = JsonDocument.Parse(messages[1].GetProperty("content").GetString()!);
        Assert.Equal("В подъезде течёт вода.", userPayload.RootElement.GetProperty("description").GetString());
        Assert.Equal("HOUSE", userPayload.RootElement.GetProperty("assetKindCode").GetString());
        Assert.Equal(
            ["HEATING", "WATER"],
            userPayload.RootElement.GetProperty("categories")
                .EnumerateArray()
                .Select(category => category.GetProperty("code").GetString()));
        Assert.False(userPayload.RootElement.TryGetProperty("address", out _));
    }

    [Fact]
    public async Task Advise_NoSuitableCategory_ReturnsNull()
    {
        var handler = new RecordingHandler(_ => ChatResponse(
            """{"categoryCode":null,"reason":null}"""));
        var advisor = CreateAdvisor(handler);

        var advice = await advisor.AdviseAsync(
            "Не относится ни к одной категории.",
            null,
            Categories,
            CancellationToken.None);

        Assert.Null(advice);
    }

    [Fact]
    public async Task Advise_ProviderError_ThrowsUnavailable()
    {
        var handler = new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.BadGateway)
        {
            Content = new StringContent("upstream failure"),
        });
        var advisor = CreateAdvisor(handler);

        await Assert.ThrowsAsync<ReportCategorySuggestionUnavailableException>(
            () => advisor.AdviseAsync("В подъезде течёт вода.", null, Categories, CancellationToken.None));
    }

    [Fact]
    public async Task Advise_InvalidJsonContent_ThrowsUnavailable()
    {
        var handler = new RecordingHandler(_ => ChatResponse("not a JSON object"));
        var advisor = CreateAdvisor(handler);

        await Assert.ThrowsAsync<ReportCategorySuggestionUnavailableException>(
            () => advisor.AdviseAsync("В подъезде течёт вода.", null, Categories, CancellationToken.None));
    }

    [Fact]
    public async Task Advise_MultipleSuggestions_ThrowsUnavailable()
    {
        var handler = new RecordingHandler(_ => ChatResponse(
            """[{"categoryCode":"WATER","reason":"Вода."},{"categoryCode":"HEATING","reason":"Отопление."}]"""));
        var advisor = CreateAdvisor(handler);

        await Assert.ThrowsAsync<ReportCategorySuggestionUnavailableException>(
            () => advisor.AdviseAsync("В подъезде течёт вода.", null, Categories, CancellationToken.None));
    }

    [Fact]
    public async Task Advise_Timeout_ThrowsUnavailable()
    {
        var handler = new ThrowingHandler(new TaskCanceledException("timeout"));
        var advisor = CreateAdvisor(handler);

        await Assert.ThrowsAsync<ReportCategorySuggestionUnavailableException>(
            () => advisor.AdviseAsync("В подъезде течёт вода.", null, Categories, CancellationToken.None));
    }

    [Fact]
    public async Task Advise_EmptyContent_ThrowsUnavailable()
    {
        var handler = new RecordingHandler(_ => ChatResponse(null));
        var advisor = CreateAdvisor(handler);

        await Assert.ThrowsAsync<ReportCategorySuggestionUnavailableException>(
            () => advisor.AdviseAsync("В подъезде течёт вода.", null, Categories, CancellationToken.None));
    }

    private static DeepSeekReportCategoryAdvisor CreateAdvisor(HttpMessageHandler handler)
    {
        var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://api.deepseek.test/"),
            Timeout = TimeSpan.FromSeconds(5),
        };

        return new DeepSeekReportCategoryAdvisor(
            httpClient,
            Options.Create(new CategorySuggestionOptions
            {
                Enabled = true,
                ApiKey = "test-secret",
                BaseUrl = "https://api.deepseek.test/",
                Model = "deepseek-flash",
                Timeout = TimeSpan.FromSeconds(5),
            }),
            NullLogger<DeepSeekReportCategoryAdvisor>.Instance);
    }

    private static HttpResponseMessage ChatResponse(string? content)
        => new(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new
            {
                choices = new[]
                {
                    new
                    {
                        message = new { content },
                    },
                },
            }),
        };

    private sealed class RecordingHandler(Func<HttpRequestMessage, HttpResponseMessage> response) : HttpMessageHandler
    {
        public string? Authorization { get; private set; }

        public string? RequestUri { get; private set; }

        public string? RequestBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Authorization = request.Headers.Authorization?.ToString();
            RequestUri = request.RequestUri?.ToString();
            RequestBody = await request.Content!.ReadAsStringAsync(cancellationToken);

            return response(request);
        }
    }

    private sealed class ThrowingHandler(Exception exception) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
            => Task.FromException<HttpResponseMessage>(exception);
    }
}
