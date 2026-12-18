using AuditService.Infrastructure.ClickHouse;
using AuditService.Infrastructure.Kafka;
using Confluent.Kafka;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace AuditService.Api;

/// <summary>Проверяет доступность журнала и бизнес-топиков перед приёмом трафика.</summary>
public sealed class AuditDependencyHealthCheck(
    IHttpClientFactory clients,
    IOptions<ClickHouseOptions> clickHouse,
    IOptions<AuditKafkaOptions> kafka) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(3));
            var settings = clickHouse.Value;
            var endpoint = new Uri(new Uri(settings.BaseUrl),
                "?query=SELECT%20count()%20FROM%20system.tables%20WHERE%20database%3D%27audit%27%20AND%20name%20IN%20(%27event_store%27%2C%27event_ingest_failure%27)");
            using var request = new HttpRequestMessage(HttpMethod.Get, endpoint);
            request.Headers.TryAddWithoutValidation("X-ClickHouse-User", settings.Username);
            request.Headers.TryAddWithoutValidation("X-ClickHouse-Key", settings.Password);
            using var response = await clients.CreateClient().SendAsync(request, timeout.Token);
            response.EnsureSuccessStatusCode();
            if ((await response.Content.ReadAsStringAsync(timeout.Token)).Trim() != "2")
            {
                return HealthCheckResult.Unhealthy("Audit tables are missing in ClickHouse.");
            }

            using var admin = new AdminClientBuilder(new AdminClientConfig
            {
                BootstrapServers = kafka.Value.BootstrapServers,
            }).Build();
            var metadata = admin.GetMetadata(TimeSpan.FromSeconds(3));
            var available = metadata.Topics.Where(topic => !topic.Error.IsError).Select(topic => topic.Topic).ToHashSet(StringComparer.Ordinal);
            var missing = kafka.Value.Topics.Where(topic => !available.Contains(topic)).ToArray();
            return missing.Length == 0
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Unhealthy($"Kafka topics are missing: {string.Join(", ", missing)}.");
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            return HealthCheckResult.Unhealthy("Audit dependency check failed.", exception);
        }
    }
}
