using FileStorageService.Application.Options;
using FileStorageService.Application.Storage;
using FileStorageService.Domain.Uploads;
using FileStorageService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FileStorageService.Infrastructure.Uploads;

/// <summary>
/// Удаляет объекты незавершённых загрузок и помечает их сессии истёкшими.
/// </summary>
/// <remarks>
/// Выборка идёт с <c>FOR UPDATE SKIP LOCKED</c>: несколько экземпляров сервиса могут чистить
/// очередь одновременно и не мешать друг другу. Объект удаляется до отметки <c>Expired</c>;
/// если удаление не удалось, сессия остаётся <c>Issued</c> и будет повторена в следующем цикле.
/// </remarks>
/// <param name="dbContext">Контекст базы File Storage.</param>
/// <param name="objectStorage">Объектное хранилище.</param>
/// <param name="options">Настройки очистки.</param>
/// <param name="logger">Логгер.</param>
public sealed class CleanupExpiredUploadsHandler(
    FileStorageDbContext dbContext,
    IObjectStorage objectStorage,
    IOptions<FileStorageOptions> options,
    ILogger<CleanupExpiredUploadsHandler> logger)
{
    /// <summary>Обрабатывает одну пачку истёкших сессий.</summary>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Сколько сессий закрыто и сколько объектов не удалось удалить.</returns>
    public async Task<CleanupResult> HandleAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var now = DateTimeOffset.UtcNow;
        var cutoff = now - settings.CleanupGracePeriod;

        await using var transaction = await dbContext.Database
            .BeginTransactionAsync(cancellationToken)
            .ConfigureAwait(false);

        var sessions = await dbContext.UploadSessions
            .FromSqlInterpolated($"""
                SELECT *
                FROM upload_session
                WHERE status = 'Issued' AND expires_at < {cutoff}
                ORDER BY expires_at
                LIMIT {settings.CleanupBatchSize}
                FOR UPDATE SKIP LOCKED
                """)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var expired = 0;
        var failed = 0;

        foreach (var session in sessions)
        {
            try
            {
                await objectStorage.DeleteAsync(session.ObjectKey, cancellationToken).ConfigureAwait(false);
                session.MarkExpired(now);
                expired++;
            }
            catch (Exception exception)
            {
                failed++;
                logger.LogWarning(
                    exception,
                    "Не удалось удалить объект {ObjectKey} сессии {UploadSessionId}; повтор в следующем цикле.",
                    session.ObjectKey,
                    session.Id);
            }
        }

        if (expired > 0)
        {
            await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

        return new CleanupResult(expired, failed);
    }
}

/// <summary>Результат одного цикла очистки.</summary>
/// <param name="Expired">Сколько сессий помечено истёкшими и сколько объектов удалено.</param>
/// <param name="Failed">Сколько объектов не удалось удалить.</param>
public sealed record CleanupResult(int Expired, int Failed);
