using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace AuditService.Api;

/// <summary>
/// Точка входа сервиса Audit.
/// </summary>
public static class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        var authority = builder.Configuration["Keycloak:Authority"]
            ?? throw new InvalidOperationException("Keycloak:Authority is required.");
        var audience = builder.Configuration["Keycloak:Audience"]
            ?? throw new InvalidOperationException("Keycloak:Audience is required.");
        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.Authority = authority;
                options.Audience = audience;
                options.RequireHttpsMetadata = !builder.Environment.IsDevelopment() && !new Uri(authority).IsLoopback;
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    NameClaimType = "preferred_username",
                    RoleClaimType = "roles",
                };
            });
        builder.Services.AddAuthorizationBuilder()
            .AddPolicy("CityAdmin", policy => policy.RequireAuthenticatedUser().RequireRole("CityAdmin"));

        builder.Services
            .AddOptions<AuditService.Infrastructure.ClickHouse.ClickHouseOptions>()
            .Bind(builder.Configuration.GetSection(AuditService.Infrastructure.ClickHouse.ClickHouseOptions.SectionName))
            .Validate(options => Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out var uri)
                && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps),
                "ClickHouse:BaseUrl must be an absolute HTTP or HTTPS URL.")
            .Validate(options => !string.IsNullOrWhiteSpace(options.Username), "ClickHouse:Username is required.")
            .Validate(options => !string.IsNullOrWhiteSpace(options.Password), "ClickHouse:Password is required.")
            .ValidateOnStart();

        builder.Services
            .AddOptions<AuditService.Infrastructure.Kafka.AuditKafkaOptions>()
            .Bind(builder.Configuration.GetSection(AuditService.Infrastructure.Kafka.AuditKafkaOptions.SectionName))
            .Validate(options => !string.IsNullOrWhiteSpace(options.BootstrapServers), "AuditKafka:BootstrapServers is required.")
            .Validate(options => !string.IsNullOrWhiteSpace(options.GroupId), "AuditKafka:GroupId is required.")
            .Validate(options => options.Topics is { Length: > 0 }, "AuditKafka:Topics must contain at least one topic.")
            .ValidateOnStart();

        builder.Services.AddHttpClient<AuditService.Infrastructure.ClickHouse.ClickHouseEventStoreWriter>();
        builder.Services.AddHttpClient<AuditService.Infrastructure.ClickHouse.ClickHouseAuditHistoryReader>();
        builder.Services.AddHostedService<AuditService.Infrastructure.Kafka.AuditKafkaConsumer>();

        builder.Services.AddOpenApi();
        builder.Services.AddHealthChecks()
            .AddCheck<AuditDependencyHealthCheck>("audit-dependencies");

        var app = builder.Build();

        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
        }

        app.UseAuthentication();
        app.UseAuthorization();
        app.MapAuditHistory();
        app.MapHealthChecks("/health");
        app.MapHealthChecks("/health/live", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
        {
            Predicate = _ => false,
        });
        app.Run();
    }
}
