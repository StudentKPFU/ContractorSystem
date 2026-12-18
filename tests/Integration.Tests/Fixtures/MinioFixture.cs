using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Minio;
using Minio.DataModel.Args;
using Xunit;

namespace Integration.Tests.Fixtures;

/// <summary>
/// Контейнер MinIO для интеграционных тестов File Storage.
/// </summary>
/// <remarks>
/// Используется обычный контейнер с ожиданием <c>/minio/health/live</c>: отдельный модуль
/// Testcontainers.Minio тянет другую версию Testcontainers. Бакет создаётся при старте.
/// </remarks>
public sealed class MinioFixture : IAsyncLifetime
{
    /// <summary>Ключ доступа тестового хранилища.</summary>
    public const string AccessKey = "minioadmin";

    /// <summary>Секретный ключ тестового хранилища.</summary>
    public const string SecretKey = "minioadmin";

    /// <summary>Бакет для вложений.</summary>
    public const string Bucket = "attachments";

    private readonly IContainer _container = new ContainerBuilder()
        // Образ тот же, что в deploy/docker-compose.yml: quay.io/minio на Docker Desktop
        // отвечает 401, а minio/minio недоступен в этом окружении.
        .WithImage("elestio/minio:latest")
        .WithPortBinding(9000, assignRandomHostPort: true)
        .WithEnvironment("MINIO_ROOT_USER", AccessKey)
        .WithEnvironment("MINIO_ROOT_PASSWORD", SecretKey)
        .WithCommand("server", "/data")
        .WithWaitStrategy(
            Wait.ForUnixContainer()
                .UntilHttpRequestIsSucceeded(request => request.ForPort(9000).ForPath("/minio/health/live")))
        .Build();

    /// <summary>Публичный адрес хранилища на хосте, например <c>localhost:54321</c>.</summary>
    public string Endpoint => $"localhost:{_container.GetMappedPublicPort(9000)}";

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        await _container.StartAsync();

        var client = new MinioClient()
            .WithEndpoint(Endpoint)
            .WithCredentials(AccessKey, SecretKey)
            .WithSSL(false)
            .Build();

        await client.MakeBucketAsync(new MakeBucketArgs().WithBucket(Bucket));
    }

    /// <inheritdoc />
    public Task DisposeAsync() => _container.DisposeAsync().AsTask();
}
