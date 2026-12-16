namespace AuditService.Api;

/// <summary>
/// Точка входа сервиса Audit.
/// </summary>
public static class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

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
        builder.Services.AddHostedService<AuditService.Infrastructure.Kafka.AuditKafkaConsumer>();

        builder.Services.AddOpenApi();
        builder.Services.AddHealthChecks();

        var app = builder.Build();

        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
        }

        app.MapHealthChecks("/health");
        app.Run();
    }
}
