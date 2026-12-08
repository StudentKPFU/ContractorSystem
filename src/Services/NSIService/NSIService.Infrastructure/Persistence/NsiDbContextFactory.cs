using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace NSIService.Infrastructure.Persistence;

/// <summary>
/// Фабрика контекста для <c>dotnet ef</c>: миграции создаются без запуска хоста.
/// </summary>
/// <remarks>
/// Строка подключения берётся из переменной окружения <c>NSI_DB</c>, иначе — локальная база
/// из <c>deploy/docker-compose.yml</c>. Для генерации миграций подключение не требуется.
/// </remarks>
public sealed class NsiDbContextFactory : IDesignTimeDbContextFactory<NsiDbContext>
{
    private const string DefaultConnectionString =
        "Host=localhost;Port=5435;Database=nsi_db;Username=nsi_service;Password=nsi_service_password";

    /// <inheritdoc />
    public NsiDbContext CreateDbContext(string[] args)
        => new(new DbContextOptionsBuilder<NsiDbContext>()
            .UseNpgsql(Environment.GetEnvironmentVariable("NSI_DB") ?? DefaultConnectionString, npgsql => npgsql.UseNetTopologySuite())
            .Options);
}
