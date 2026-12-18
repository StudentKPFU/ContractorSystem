using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using AuditService.Api;
using AuditService.Infrastructure.ClickHouse;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Xunit;

namespace Integration.Tests.Audit;

public sealed class AuditHistoryEndpointTests
{
    [Fact]
    public async Task History_requires_city_admin_and_valid_query()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddAuthentication("Test")
            .AddScheme<AuthenticationSchemeOptions, TestAuthenticationHandler>("Test", _ => { });
        builder.Services.AddAuthorizationBuilder()
            .AddPolicy("CityAdmin", policy => policy.RequireAuthenticatedUser().RequireRole("CityAdmin"));
        builder.Services.Configure<ClickHouseOptions>(options =>
        {
            options.BaseUrl = "http://clickhouse/";
            options.Username = "audit";
            options.Password = "test";
        });
        builder.Services.AddHttpClient<ClickHouseAuditHistoryReader>()
            .ConfigurePrimaryHttpMessageHandler(() => new EmptyHistoryHandler());

        await using var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapAuditHistory();
        await app.StartAsync();
        using var client = app.GetTestClient();
        const string url = "/events?aggregateType=Incident&aggregateId=42";

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(url)).StatusCode);
        client.DefaultRequestHeaders.Add("X-Test-Role", "Worker");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(url)).StatusCode);
        client.DefaultRequestHeaders.Remove("X-Test-Role");
        client.DefaultRequestHeaders.Add("X-Test-Role", "CityAdmin");
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/events?aggregateType=Incident")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(url + "&limit=1001")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(url + "&cursor=invalid!")).StatusCode);
    }

    private sealed class TestAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var role = Request.Headers["X-Test-Role"].ToString();
            if (string.IsNullOrEmpty(role))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var identity = new ClaimsIdentity([new Claim(ClaimTypes.Role, role)], Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(
                new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }

    private sealed class EmptyHistoryHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(string.Empty) });
    }
}
