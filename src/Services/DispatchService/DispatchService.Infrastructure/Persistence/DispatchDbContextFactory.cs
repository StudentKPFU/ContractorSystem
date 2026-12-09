using DispatchService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace DispatchService.Infrastructure.Persistence;

/// <summary>
/// Создаёт контекст для команд <c>dotnet ef</c>.
/// </summary>
/// <remarks>
/// Нужен, чтобы миграции создавались без запуска веб-приложения: инструменты EF
/// находят фабрику в сборке Infrastructure и не поднимают хост сервиса.
/// Строка подключения берётся из переменной окружения <c>DISPATCH_DB</c>,
/// для генерации миграций достаточно любого валидного значения.
/// </remarks>
public sealed class DispatchDbContextFactory : IDesignTimeDbContextFactory<DispatchDbContext>
{
    /// <inheritdoc />
    public DispatchDbContext CreateDbContext(string[] args)
    {
        var connectionString =
            Environment.GetEnvironmentVariable("DISPATCH_DB")
            ?? "Host=localhost;Port=5434;Database=dispatch_db;Username=dispatch_service;Password=dispatch_service_password";

        var options = new DbContextOptionsBuilder<DispatchDbContext>()
            .UseNpgsql(connectionString, npgsql => npgsql.UseNetTopologySuite())
            .Options;

        return new DispatchDbContext(options);
    }
}
