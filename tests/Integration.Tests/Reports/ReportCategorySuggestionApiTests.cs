using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using IncidentService.Application.Catalog;
using IncidentService.Application.Reports;
using Xunit;

namespace Integration.Tests.Reports;

/// <summary>Проверяет API подсказки категории с подменённой языковой моделью.</summary>
public sealed class ReportCategorySuggestionApiTests
{
    private const string Endpoint = "/api/v1/reports/category-suggestions";

    [Fact]
    public async Task Suggest_Resident_GetsCanonicalCategoryAndNoPersistedChanges()
    {
        var advisor = new StubCategoryAdvisor(new ReportCategoryAdvice("water", "  Следы  воды\nна лестнице.  "));
        await using var factory = CreateFactory(advisor);
        using var client = factory.CreateClient();
        var residentId = Guid.CreateVersion7();

        var response = await PostAsync(
            client,
            residentId,
            new { description = "  В подъезде течёт вода, на полу лужа.  ", assetKindCode = "HOUSE" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var suggestion = json.RootElement.GetProperty("suggestion");

        Assert.Equal("WATER", suggestion.GetProperty("categoryCode").GetString());
        Assert.Equal("Вода", suggestion.GetProperty("categoryName").GetString());
        Assert.Equal("Следы воды на лестнице.", suggestion.GetProperty("reason").GetString());
        Assert.Equal("В подъезде течёт вода, на полу лужа.", advisor.LastDescription);
        Assert.Equal("HOUSE", advisor.LastAssetKindCode);
        Assert.Equal(["HEATING", "WATER"], advisor.LastCategories!.Select(category => category.Code));
    }

    [Fact]
    public async Task Suggest_ReasonLongerThanLimit_ReturnsTruncatedSingleLine()
    {
        var longReason = $"  {new string('я', 200)}\nвторая  строка  ";
        var advisor = new StubCategoryAdvisor(new ReportCategoryAdvice("WATER", longReason));
        await using var factory = CreateFactory(advisor);
        using var client = factory.CreateClient();

        var response = await PostAsync(
            client,
            Guid.CreateVersion7(),
            new { description = "В подъезде течёт вода, на полу лужа." });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var reason = json.RootElement.GetProperty("suggestion").GetProperty("reason").GetString();

        Assert.NotNull(reason);
        Assert.Equal(ReportCategorySuggestionRules.MaxReasonLength, reason.Length);
        Assert.EndsWith("…", reason, StringComparison.Ordinal);
        Assert.DoesNotContain('\n', reason);
    }

    [Fact]
    public async Task Suggest_ReasonWithEmoji_DoesNotSplitSurrogateAndStaysWithinLimit()
    {
        var advisor = new StubCategoryAdvisor(
            new ReportCategoryAdvice("WATER", string.Concat(Enumerable.Repeat("😀", 100))));
        await using var factory = CreateFactory(advisor);
        using var client = factory.CreateClient();

        var response = await PostAsync(
            client,
            Guid.CreateVersion7(),
            new { description = "В подъезде течёт вода, на полу лужа." });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var reason = json.RootElement.GetProperty("suggestion").GetProperty("reason").GetString();

        Assert.NotNull(reason);
        Assert.InRange(reason.Length, 1, ReportCategorySuggestionRules.MaxReasonLength);
        Assert.EndsWith("…", reason, StringComparison.Ordinal);
        Assert.True(
            reason[..^1].EnumerateRunes().All(rune => rune.Value != 0xFFFD),
            "В обрезанном пояснении остался разорванный Unicode-символ.");
    }

    [Fact]
    public async Task Suggest_UnknownCategory_ReturnsNullSuggestion()
    {
        var advisor = new StubCategoryAdvisor(new ReportCategoryAdvice("INVENTED", "Подходящая категория."));
        await using var factory = CreateFactory(advisor);
        using var client = factory.CreateClient();

        var response = await PostAsync(
            client,
            Guid.CreateVersion7(),
            new { description = "В подъезде течёт вода, на полу лужа." });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("suggestion").ValueKind);
        Assert.Equal(1, advisor.Calls);
    }

    [Fact]
    public async Task Suggest_EmptyReason_ReturnsNullSuggestion()
    {
        var advisor = new StubCategoryAdvisor(new ReportCategoryAdvice("WATER", "   \n "));
        await using var factory = CreateFactory(advisor);
        using var client = factory.CreateClient();

        var response = await PostAsync(
            client,
            Guid.CreateVersion7(),
            new { description = "В подъезде течёт вода, на полу лужа." });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("suggestion").ValueKind);
    }

    [Fact]
    public async Task Suggest_Disabled_Returns503WithoutCallingModel()
    {
        var advisor = new StubCategoryAdvisor(new ReportCategoryAdvice("WATER", "Вода."));
        await using var factory = CreateFactory(advisor, enabled: false);
        using var client = factory.CreateClient();

        var response = await PostAsync(
            client,
            Guid.CreateVersion7(),
            new { description = "В подъезде течёт вода, на полу лужа." });

        await ReportsApi.AssertProblemAsync(response, (int)HttpStatusCode.ServiceUnavailable);
        Assert.Equal(0, advisor.Calls);
    }

    [Fact]
    public async Task Suggest_ModelUnavailable_Returns503Problem()
    {
        var advisor = new StubCategoryAdvisor(failure: new ReportCategorySuggestionUnavailableException("Модель недоступна."));
        await using var factory = CreateFactory(advisor);
        using var client = factory.CreateClient();

        var response = await PostAsync(
            client,
            Guid.CreateVersion7(),
            new { description = "В подъезде течёт вода, на полу лужа." });

        await ReportsApi.AssertProblemAsync(response, (int)HttpStatusCode.ServiceUnavailable);
    }

    [Fact]
    public async Task Suggest_EmptyCategoryCatalog_Returns503WithoutCallingModel()
    {
        var advisor = new StubCategoryAdvisor(new ReportCategoryAdvice("WATER", "Вода."));
        await using var factory = CreateFactory(advisor, categories: []);
        using var client = factory.CreateClient();

        var response = await PostAsync(
            client,
            Guid.CreateVersion7(),
            new { description = "В подъезде течёт вода, на полу лужа." });

        await ReportsApi.AssertProblemAsync(response, (int)HttpStatusCode.ServiceUnavailable);
        Assert.Equal(0, advisor.Calls);
    }

    [Theory]
    [InlineData("мало")]
    [InlineData("          ")]
    public async Task Suggest_InvalidDescription_Returns400(string description)
    {
        var advisor = new StubCategoryAdvisor(new ReportCategoryAdvice("WATER", "Вода."));
        await using var factory = CreateFactory(advisor);
        using var client = factory.CreateClient();

        var response = await PostAsync(client, Guid.CreateVersion7(), new { description });

        await ReportsApi.AssertProblemAsync(response, (int)HttpStatusCode.BadRequest);
        Assert.Equal(0, advisor.Calls);
    }

    [Fact]
    public async Task Suggest_NonResident_Returns403()
    {
        var advisor = new StubCategoryAdvisor(new ReportCategoryAdvice("WATER", "Вода."));
        await using var factory = CreateFactory(advisor);
        using var client = factory.CreateClient();

        var response = await PostAsync(
            client,
            Guid.CreateVersion7(),
            new { description = "В подъезде течёт вода, на полу лужа." },
            roles: "Dispatcher");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(0, advisor.Calls);
    }

    [Fact]
    public async Task Suggest_SecondRequestOverLimit_Returns429Problem()
    {
        var advisor = new StubCategoryAdvisor(new ReportCategoryAdvice("WATER", "Вода."));
        await using var factory = CreateFactory(advisor, maxRequestsPerMinute: 1);
        using var client = factory.CreateClient();
        var residentId = Guid.CreateVersion7();
        var body = new { description = "В подъезде течёт вода, на полу лужа." };

        var first = await PostAsync(client, residentId, body);
        var second = await PostAsync(client, residentId, body);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        await ReportsApi.AssertProblemAsync(second, (int)HttpStatusCode.TooManyRequests);
        Assert.Equal(1, advisor.Calls);
    }

    private static IncidentApiFactory CreateFactory(
        IReportCategoryAdvisor advisor,
        bool enabled = true,
        int maxRequestsPerMinute = 5,
        IReadOnlyList<CategoryOption>? categories = null)
        => new(
            connectionString: "Host=localhost;Port=1;Database=unused;Username=unused;Password=unused",
            kafkaBootstrapServers: "localhost:1",
            startBackgroundServices: false,
            categoryAdvisor: advisor,
            categorySuggestionEnabled: enabled,
            categorySuggestionMaxRequestsPerMinute: maxRequestsPerMinute,
            categoryCatalog: new StubCategoryCatalog(categories ??
            [
                new("HEATING", "Отопление"),
                new("WATER", "Вода"),
            ]),
            migrateDatabase: false);

    private static Task<HttpResponseMessage> PostAsync(
        HttpClient client,
        Guid residentId,
        object body,
        string? roles = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, Endpoint)
        {
            Content = JsonContent.Create(body),
        };
        request.Headers.Add(TestAuthHandler.UserHeader, residentId.ToString());

        if (roles is not null)
        {
            request.Headers.Add(TestAuthHandler.RolesHeader, roles);
        }

        return client.SendAsync(request);
    }

    private sealed class StubCategoryAdvisor(
        ReportCategoryAdvice? advice = null,
        ReportCategorySuggestionUnavailableException? failure = null) : IReportCategoryAdvisor
    {
        public int Calls { get; private set; }

        public string? LastDescription { get; private set; }

        public string? LastAssetKindCode { get; private set; }

        public IReadOnlyList<CategoryOption>? LastCategories { get; private set; }

        public Task<ReportCategoryAdvice?> AdviseAsync(
            string description,
            string? assetKindCode,
            IReadOnlyList<CategoryOption> categories,
            CancellationToken cancellationToken)
        {
            Calls++;
            LastDescription = description;
            LastAssetKindCode = assetKindCode;
            LastCategories = categories;

            return failure is null
                ? Task.FromResult(advice)
                : Task.FromException<ReportCategoryAdvice?>(failure);
        }
    }

    private sealed class StubCategoryCatalog(IReadOnlyList<CategoryOption> categories) : ICategoryCatalog
    {
        public Task<bool> IsActiveAsync(string code, CancellationToken cancellationToken)
            => Task.FromResult(categories.Any(category =>
                string.Equals(category.Code, code, StringComparison.Ordinal)));

        public Task<IReadOnlyList<CategoryOption>> GetActiveAsync(CancellationToken cancellationToken)
            => Task.FromResult(categories);
    }
}
