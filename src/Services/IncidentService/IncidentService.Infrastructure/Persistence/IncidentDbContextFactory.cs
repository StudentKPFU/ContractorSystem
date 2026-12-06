using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace IncidentService.Infrastructure.Persistence;

/// <summary>
/// Фабрика контекста для <c>dotnet ef</c>: миграции создаются без запуска хоста.
/// </summary>
/// <remarks>
/// Строка подключения берётся из переменной окружения <c>INCIDENT_DB</c>, иначе — локальная
/// база из <c>deploy/docker-compose.yml</c>. Для генерации миграций подключение не требуется.
/// </remarks>
public sealed class IncidentDbContextFactory : IDesignTimeDbContextFactory<IncidentDbContext>
{
    private const string DefaultConnectionString =
        "Host=localhost;Port=5433;Database=incident_db;Username=incident_service;Password=incident_service_password";

    /// <inheritdoc />
    public IncidentDbContext CreateDbContext(string[] args)
        => new(new DbContextOptionsBuilder<IncidentDbContext>()
            .UseNpgsql(Environment.GetEnvironmentVariable("INCIDENT_DB") ?? DefaultConnectionString)
            .Options);
}
