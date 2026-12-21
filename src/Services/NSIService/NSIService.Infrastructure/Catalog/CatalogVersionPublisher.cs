using Contracts.Common;
using Contracts.Events;
using Contracts.Events.Catalog;
using Contracts.Messaging.Outbox;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NSIService.Application.Catalog;
using NSIService.Domain.Catalog;
using NSIService.Infrastructure.Persistence;

namespace NSIService.Infrastructure.Catalog;

/// <summary>
/// Публикует версию справочника и ставит событие <c>CatalogVersionPublished</c> в Outbox.
/// </summary>
/// <remarks>
/// Версия, отметки <c>catalog_version_id</c> и событие сохраняются одним <c>SaveChanges</c>:
/// событие не может уйти в Kafka без записи версии и наоборот (ADR-002).
/// Гонку двух публикаций разрешает уникальный индекс <c>uq_nsi_catalog_version</c>.
/// </remarks>
/// <param name="dbContext">Контекст базы NSI.</param>
/// <param name="outbox">Запись события в Outbox текущей транзакции.</param>
/// <param name="snapshotSource">Источник содержимого справочника.</param>
public sealed class CatalogVersionPublisher(
    NsiDbContext dbContext,
    IOutboxWriter outbox,
    ICatalogSnapshotSource snapshotSource) : ICatalogVersionPublisher
{
    private const string CatalogVersionIndex = "uq_nsi_catalog_version";

    /// <inheritdoc />
    public async Task<CatalogVersionPublishedResult> PublishAsync(
        string scope,
        CatalogActor actor,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);

        if (!CatalogScopes.IsSupported(scope))
        {
            throw new CatalogScopeNotSupportedException(scope);
        }

        var items = await snapshotSource.BuildAsync(scope, cancellationToken);
        var checksum = CatalogChecksum.Compute(items);
        var publishedAt = DateTimeOffset.UtcNow.TruncateToMicroseconds();

        var currentVersion = await dbContext.CatalogVersions
            .Where(version => version.Scope == scope)
            .MaxAsync(version => (long?)version.VersionNumber, cancellationToken);

        var catalogVersion = CatalogVersion.Create(
            Guid.CreateVersion7(),
            scope,
            (currentVersion ?? 0) + 1,
            publishedAt,
            actor.Name ?? actor.Id.ToString(),
            checksum);

        dbContext.CatalogVersions.Add(catalogVersion);

        var payload = new CatalogVersionPublishedV1
        {
            Scope = scope,
            CatalogVersion = catalogVersion.VersionNumber,
            Checksum = checksum,
            PublishedBy = actor.Id,
            PublishedAt = publishedAt,
        };

        var envelope = EventEnvelope<CatalogVersionPublishedV1>.Create(payload, Guid.CreateVersion7(), publishedAt) with
        {
            ActorId = actor.Id,
            ActorRole = actor.Role,
        };

        outbox.Enqueue(envelope, AggregateTypes.CatalogScope, scope);

        // Явная транзакция нужна из-за отметок версии: ExecuteUpdate выполняется сразу,
        // поэтому версия должна быть вставлена раньше, иначе внешний ключ
        // fk_facility_catalog_version не найдёт строку. Обе операции остаются атомарными.
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            await StampScopeRowsAsync(scope, catalogVersion.Id, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsVersionConflict(exception))
        {
            await transaction.RollbackAsync(cancellationToken);

            throw new CatalogVersionConflictException(
                $"Версию справочника '{scope}' одновременно опубликовал другой запрос. Повторите публикацию.");
        }

        return new CatalogVersionPublishedResult(
            scope,
            catalogVersion.VersionNumber,
            checksum,
            publishedAt,
            CountItems(items));
    }

    private async Task StampScopeRowsAsync(string scope, Guid catalogVersionId, CancellationToken cancellationToken)
    {
        switch (scope)
        {
            case CatalogScopes.Facilities:
                await dbContext.Facilities.ExecuteUpdateAsync(
                    setters => setters.SetProperty(facility => facility.CatalogVersionId, catalogVersionId),
                    cancellationToken);
                break;

            case CatalogScopes.CoverageAreas:
                await dbContext.CoverageAreas.ExecuteUpdateAsync(
                    setters => setters.SetProperty(area => area.CatalogVersionId, catalogVersionId),
                    cancellationToken);
                break;

            case CatalogScopes.Teams:
                await dbContext.ContractorTeams.ExecuteUpdateAsync(
                    setters => setters.SetProperty(team => team.CatalogVersionId, catalogVersionId),
                    cancellationToken);
                break;

            case CatalogScopes.SlaRules:
                await dbContext.SlaRules.ExecuteUpdateAsync(
                    setters => setters.SetProperty(rule => rule.CatalogVersionId, catalogVersionId),
                    cancellationToken);
                break;

            default:
                // У остальных справочников нет колонки версии: снимок и сумма и так отражают состояние.
                break;
        }
    }

    private static bool IsVersionConflict(DbUpdateException exception)
        => exception.InnerException is PostgresException postgresException
           && postgresException.SqlState == PostgresErrorCodes.UniqueViolation
           && postgresException.ConstraintName == CatalogVersionIndex;

    private static int CountItems(CatalogSnapshotItems items)
        => items.Cities.Count
           + items.Organizations.Count
           + items.Categories.Count
           + items.CoverageAreas.Count
           + items.AssetKinds.Count
           + items.Streets.Count
           + items.Facilities.Count
           + items.Addresses.Count
           + items.Responsibilities.Count
           + items.Employees.Count
           + items.Teams.Count
           + items.TeamMembers.Count
           + items.SlaRules.Count;

}
