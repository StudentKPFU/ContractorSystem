using System.Security.Cryptography;
using FileStorageService.Application.Storage;
using Microsoft.Extensions.Options;
using Minio;
using Minio.DataModel;
using Minio.DataModel.Args;
using Minio.Exceptions;

namespace FileStorageService.Infrastructure.Storage;

/// <summary>
/// Доступ к MinIO: временные ссылки, метаданные и контрольная сумма.
/// </summary>
/// <remarks>
/// Подпись ссылки включает хост, поэтому в конфигурации должен быть адрес, по которому к хранилищу
/// ходит клиент (в dev — <c>localhost:9000</c>), а не внутреннее имя контейнера.
/// </remarks>
/// <param name="client">Клиент MinIO.</param>
/// <param name="options">Настройки хранилища.</param>
public sealed class MinioObjectStorage(IMinioClient client, IOptions<MinioOptions> options) : IObjectStorage
{
    private const int MaxPresignedLifetimeSeconds = 7 * 24 * 60 * 60;

    private readonly MinioOptions _options = options.Value;

    /// <inheritdoc />
    public async Task<UploadTarget> CreateUploadTargetAsync(
        string objectKey,
        string contentType,
        long sizeBytes,
        TimeSpan lifetime,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(contentType))
        {
            throw new ArgumentException("MIME-тип обязателен.", nameof(contentType));
        }

        if (sizeBytes <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(sizeBytes), sizeBytes, "Размер файла должен быть положительным.");
        }

        if (lifetime <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(lifetime), lifetime, "Срок действия политики должен быть положительным.");
        }

        var policy = new PostPolicy();
        policy.SetBucket(_options.Bucket);
        policy.SetKey(CheckObjectKey(objectKey));
        policy.SetContentType(contentType);
        policy.SetContentRange(sizeBytes, sizeBytes);
        policy.SetExpires(DateTime.UtcNow.Add(lifetime));

        var (url, fields) = await client.PresignedPostPolicyAsync(policy).ConfigureAwait(false);

        var formFields = new Dictionary<string, string>(fields, StringComparer.Ordinal)
        {
            // Политика содержит условие на Content-Type, но SDK не добавляет его в поля формы.
            ["Content-Type"] = contentType,
        };

        return new UploadTarget(url, formFields);
    }

    /// <inheritdoc />
    public async Task<string> CreateViewUrlAsync(
        string objectKey,
        TimeSpan lifetime,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var args = new PresignedGetObjectArgs()
            .WithBucket(_options.Bucket)
            .WithObject(CheckObjectKey(objectKey))
            .WithExpiry(ToExpirySeconds(lifetime));

        return await client.PresignedGetObjectAsync(args).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<StoredObject?> StatAsync(string objectKey, CancellationToken cancellationToken)
    {
        var args = new StatObjectArgs()
            .WithBucket(_options.Bucket)
            .WithObject(CheckObjectKey(objectKey));

        try
        {
            var stat = await client.StatObjectAsync(args, cancellationToken).ConfigureAwait(false);

            return new StoredObject(stat.ContentType, stat.Size, stat.ETag);
        }
        catch (ObjectNotFoundException)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public async Task DeleteAsync(string objectKey, CancellationToken cancellationToken)
    {
        var args = new RemoveObjectArgs()
            .WithBucket(_options.Bucket)
            .WithObject(CheckObjectKey(objectKey));

        await client.RemoveObjectAsync(args, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<string> ComputeSha256Async(string objectKey, CancellationToken cancellationToken)
    {
        byte[]? hash = null;

        var args = new GetObjectArgs()
            .WithBucket(_options.Bucket)
            .WithObject(CheckObjectKey(objectKey))
            .WithCallbackStream(
                async (stream, token) => hash = await SHA256.HashDataAsync(stream, token).ConfigureAwait(false));

        await client.GetObjectAsync(args, cancellationToken).ConfigureAwait(false);

        return Convert.ToHexStringLower(hash ?? throw new InvalidOperationException("Не удалось посчитать SHA-256."));
    }

    private static string CheckObjectKey(string objectKey)
        => string.IsNullOrWhiteSpace(objectKey)
            ? throw new ArgumentException("Ключ объекта обязателен.", nameof(objectKey))
            : objectKey;

    private static int ToExpirySeconds(TimeSpan lifetime)
    {
        if (lifetime <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(lifetime), lifetime, "Срок действия ссылки должен быть положительным.");
        }

        var seconds = (int)Math.Ceiling(lifetime.TotalSeconds);

        return Math.Clamp(seconds, 1, MaxPresignedLifetimeSeconds);
    }
}
