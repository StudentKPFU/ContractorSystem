using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using NotifyService.Api.Notifications;
using NotifyService.Application.Notifications;
using NotifyService.Infrastructure.Kafka;

namespace NotifyService.Api;

/// <summary>
/// Точка входа сервиса Notify: SignalR-хаб и чтение событий Kafka для сигналов инвалидации.
/// </summary>
public sealed class Program
{
    /// <summary>Запускает сервис.</summary>
    /// <param name="args">Аргументы командной строки.</param>
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        var keycloakAuthority = builder.Configuration["Keycloak:Authority"]
            ?? throw new InvalidOperationException("Keycloak:Authority is required.");

        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.Authority = keycloakAuthority;
                options.Audience = builder.Configuration["Keycloak:Audience"];
                options.RequireHttpsMetadata = !builder.Environment.IsDevelopment()
                    && !new Uri(keycloakAuthority).IsLoopback;
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    NameClaimType = "preferred_username",
                    RoleClaimType = "roles",
                };
            });
        builder.Services.AddAuthorization();

        builder.Services
            .AddOptions<NotifyKafkaOptions>()
            .Bind(builder.Configuration.GetSection(NotifyKafkaOptions.SectionName))
            .Validate(options => !string.IsNullOrWhiteSpace(options.BootstrapServers), "NotifyKafka:BootstrapServers is required.")
            .Validate(options => !string.IsNullOrWhiteSpace(options.GroupId), "NotifyKafka:GroupId is required.")
            .Validate(options => options.Topics is { Length: > 0 }, "NotifyKafka:Topics must contain at least one topic.")
            .ValidateOnStart();

        builder.Services.AddSignalR()
            .AddJsonProtocol(options =>
            {
                options.PayloadSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
            });
        builder.Services.AddSingleton<NotificationDirectory>();
        builder.Services.AddSingleton<NotificationRoutingService>();
        builder.Services.AddSingleton<INotificationSignalPublisher, SignalRNotificationSignalPublisher>();
        builder.Services.AddHostedService<NotifyKafkaConsumer>();
        builder.Services.AddOpenApi();
        builder.Services.AddHealthChecks();

        var app = builder.Build();

        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
        }

        app.UseAuthentication();
        app.UseAuthorization();
        app.MapHub<NotifyHub>("/hub");
        app.MapHealthChecks("/health").AllowAnonymous();
        app.Run();
    }
}
