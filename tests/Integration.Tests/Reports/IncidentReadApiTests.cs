using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using IncidentService.Application.Incidents;
using Integration.Tests.Fixtures;
using Xunit;

namespace Integration.Tests.Reports;

/// <summary>Проверяет полный набор read-endpoint'ов IncidentService и права на них.</summary>
[Collection(IncidentCollection.Name)]
public sealed class IncidentReadApiTests(PostgresFixture postgres) : IAsyncLifetime
{
    private IncidentApiFactory _factory = default!;
    private HttpClient _client = default!;

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        _factory = new IncidentApiFactory(
            postgres.ConnectionString,
            kafkaBootstrapServers: "localhost:1",
            startBackgroundServices: false);
        _client = _factory.CreateClient();
        await _factory.ResetDatabaseAsync();
    }

    /// <inheritdoc />
    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task ReportsList_ReturnsOwnReportsWithPagination()
    {
        var now = DateTimeOffset.UtcNow;
        var resident = Guid.CreateVersion7();
        var first = await IncidentClosureSeed.AwaitingAsync(_factory, resident, now.AddHours(-3));
        var second = await IncidentClosureSeed.AwaitingAsync(_factory, resident, now.AddHours(-2));
        await IncidentClosureSeed.AwaitingAsync(_factory, Guid.CreateVersion7(), now.AddHours(-1));

        var response = await GetAsync("/api/v1/reports?page=1&pageSize=1", resident);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.Content.ReadFromJsonAsync<IncidentPage<ReportListItem>>();
        Assert.NotNull(page);
        Assert.Equal(1, page.Page);
        Assert.Equal(1, page.PageSize);
        Assert.Equal(2, page.TotalCount);
        Assert.Equal(2, page.TotalPages);
        Assert.Single(page.Items);
        Assert.Equal("AwaitingResident", page.Items[0].IncidentStatus);
        Assert.NotEqual(first.ReportId, second.ReportId);

        var secondPage = await (await GetAsync("/api/v1/reports?page=2&pageSize=1", resident))
            .Content.ReadFromJsonAsync<IncidentPage<ReportListItem>>();
        Assert.NotNull(secondPage);
        Assert.Single(secondPage.Items);
        Assert.NotEqual(page.Items[0].ReportId, secondPage.Items[0].ReportId);
    }

    [Fact]
    public async Task ReportDetail_IsAvailableToOwnerAndCityAdminOnly()
    {
        var resident = Guid.CreateVersion7();
        var seed = await IncidentClosureSeed.AwaitingAsync(
            _factory, resident, DateTimeOffset.UtcNow.AddHours(-1));

        var own = await GetAsync($"/api/v1/reports/{seed.ReportId}", resident);
        var admin = await GetAsync($"/api/v1/reports/{seed.ReportId}", cityAdmin: true);
        var other = await GetAsync($"/api/v1/reports/{seed.ReportId}", Guid.CreateVersion7());

        Assert.Equal(HttpStatusCode.OK, own.StatusCode);
        Assert.Equal(HttpStatusCode.OK, admin.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, other.StatusCode);

        var view = await own.Content.ReadFromJsonAsync<ReportView>();
        Assert.NotNull(view);
        Assert.Equal(seed.IncidentId, view.IncidentId);
        Assert.Equal("Прорыв трубы во дворе.", view.Description);
        Assert.Single(view.AttachmentIds);
        Assert.Equal("AwaitingResident", view.Incident.Status);
        Assert.Equal(seed.SourceWorkOrderId, view.Incident.CurrentWindow?.SourceWorkOrderId);
    }

    [Fact]
    public async Task Incidents_AreScopedByRoleAndSupportOwnerResolution()
    {
        var now = DateTimeOffset.UtcNow;
        var resident = Guid.CreateVersion7();
        var own = await IncidentClosureSeed.AwaitingAsync(_factory, resident, now.AddHours(-2));
        await IncidentClosureSeed.AwaitingAsync(_factory, Guid.CreateVersion7(), now.AddHours(-1));

        var mine = await GetAsync("/api/v1/me/incidents", resident);
        var residentCity = await GetAsync("/api/v1/city/incidents", resident);
        var city = await GetAsync("/api/v1/city/incidents", cityAdmin: true);
        var ownCard = await GetAsync($"/api/v1/incidents/{own.IncidentId}", resident);
        var foreignCard = await GetAsync($"/api/v1/incidents/{own.IncidentId}", Guid.CreateVersion7());
        var resolution = await GetAsync($"/api/v1/incidents/{own.IncidentId}/resolution", resident);

        Assert.Equal(HttpStatusCode.OK, mine.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, residentCity.StatusCode);
        Assert.Equal(HttpStatusCode.OK, city.StatusCode);
        Assert.Equal(HttpStatusCode.OK, ownCard.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, foreignCard.StatusCode);
        Assert.Equal(HttpStatusCode.OK, resolution.StatusCode);

        var myPage = await mine.Content.ReadFromJsonAsync<IncidentPage<IncidentListItem>>();
        Assert.NotNull(myPage);
        Assert.Single(myPage.Items);
        Assert.Equal(own.IncidentId, myPage.Items[0].IncidentId);

        var cityPage = await city.Content.ReadFromJsonAsync<IncidentPage<IncidentListItem>>();
        Assert.NotNull(cityPage);
        Assert.Equal(2, cityPage.TotalCount);

        var resolutionText = await resolution.Content.ReadAsStringAsync();
        using var json = JsonDocument.Parse(resolutionText);
        Assert.True(json.RootElement.TryGetProperty("currentWindow", out var window));
        Assert.Equal("Open", window.GetProperty("status").GetString());
        Assert.False(json.RootElement.TryGetProperty("evidenceAttachmentIds", out _));
    }

    [Fact]
    public async Task Lists_ValidatePaginationAndAcceptStatusFilters()
    {
        var resident = Guid.CreateVersion7();
        await IncidentClosureSeed.AwaitingAsync(
            _factory, resident, DateTimeOffset.UtcNow.AddHours(-1));

        var invalid = await GetAsync("/api/v1/me/incidents?page=0", resident);
        var tooLarge = await GetAsync("/api/v1/reports?pageSize=101", resident);
        var filtered = await GetAsync(
            "/api/v1/me/incidents?status=AwaitingResident&windowStatus=Open",
            resident);

        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, tooLarge.StatusCode);
        Assert.Equal(HttpStatusCode.OK, filtered.StatusCode);
        var page = await filtered.Content.ReadFromJsonAsync<IncidentPage<IncidentListItem>>();
        Assert.NotNull(page);
        Assert.Single(page.Items);
    }

    private async Task<HttpResponseMessage> GetAsync(
        string path,
        Guid? residentId = null,
        bool cityAdmin = false)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);

        if (cityAdmin)
        {
            request.Headers.Add(TestAuthHandler.EmployeeIdHeader, Guid.CreateVersion7().ToString());
            request.Headers.Add(TestAuthHandler.RolesHeader, "CityAdmin");
        }
        else if (residentId is { } resident)
        {
            request.Headers.Add(TestAuthHandler.UserHeader, resident.ToString());
        }

        return await _client.SendAsync(request);
    }
}
