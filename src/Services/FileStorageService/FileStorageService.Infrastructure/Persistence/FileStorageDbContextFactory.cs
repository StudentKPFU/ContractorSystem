using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FileStorageService.Infrastructure.Persistence;

/// <summary>
/// Фабрика контекста для <c>dotnet ef</c>: миграции создаются без запуска хоста.
/// </summary>
/// <remarks>
/// Строка подключения берётся из переменной окружения <c>FILESTORAGE_DB</c>, иначе — локальная база
/// из <c>deploy/docker-compose.yml</c>. Для генерации миграций подключение не требуется.
/// </remarks>
public sealed class FileStorageDbContextFactory : IDesignTimeDbContextFactory<FileStorageDbContext>
{
    private const string DefaultConnectionString =
        "Host=localhost;Port=5437;Database=filestorage_db;Username=filestorage_service;Password=filestorage_service_password";

    /// <inheritdoc />
    public FileStorageDbContext CreateDbContext(string[] args)
        => new(new DbContextOptionsBuilder<FileStorageDbContext>()
            .UseNpgsql(Environment.GetEnvironmentVariable("FILESTORAGE_DB") ?? DefaultConnectionString)
            .Options);
}
