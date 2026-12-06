using Contracts.Events;
using Contracts.Events.Incident;
using Contracts.Messaging.Outbox;
using IncidentService.Application.Reports;
using IncidentService.Domain.Incidents;
using IncidentService.Domain.Reports;
using IncidentService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace IncidentService.Infrastructure.Reports;

/// <summary>
/// Регистрирует обращение, инцидент и событие <c>IncidentCreated</c> в одной транзакции.
/// </summary>
/// <remarks>
/// Транзакцию создаёт EF Core вокруг <see cref="DbContext.SaveChangesAsync"/>: событие в Outbox
/// и бизнес-изменение попадают в неё вместе (ADR-002). Гонка двух запросов с одним ключом
/// идемпотентности разрешается уникальным индексом: проигравший откатывается и возвращает
/// уже созданные данные.
/// </remarks>
/// <param name="dbContext">Контекст базы Incident.</param>
/// <param name="outbox">Запись события в Outbox текущей транзакции.</param>
public sealed class RegisterReportHandler(IncidentDbContext dbContext, IOutboxWriter outbox) : IRegisterReportHandler
{
    /// <summary>Имя уникального индекса идемпотентности: по нему распознаём гонку.</summary>
    private const string IdempotencyIndex = "uq_report_idempotency";

    /// <inheritdoc />
    public async Task<RegisterReportResult> HandleAsync(
        RegisterReportCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var existing = await FindExistingAsync(command, cancellationToken);

        if (existing is not null)
        {
            return existing;
        }

        var now = TruncateToMicroseconds(DateTimeOffset.UtcNow);
        var reportId = Guid.CreateVersion7();

        var report = new Report
        {
            Id = reportId,
            ResidentId = command.ResidentId,
            IdempotencyKey = command.IdempotencyKey,
            Channel = ReportChannel.Portal,
            CategoryCode = command.CategoryCode,
            Description = command.Description,
            AddressText = command.AddressText,
            Latitude = command.Latitude,
            Longitude = command.Longitude,
            Status = ReportStatus.Validated,
            CreatedAt = now,
            ValidatedAt = now,
            Attachments =
            [
                .. command.AttachmentIds.Select(attachmentId => new ReportAttachment
                {
                    ReportId = reportId,
                    AttachmentId = attachmentId,
                    CreatedAt = now,
                }),
            ],
        };

        var incident = new Incident
        {
            Id = Guid.CreateVersion7(),
            ReportId = reportId,
            CategoryCode = command.CategoryCode,
            // STUB-04: объект из NSI не определяется, маршрутизация по объекту — Этап 2 (N-11).
            AssetId = null,
            Latitude = command.Latitude,
            Longitude = command.Longitude,
            Status = IncidentStatus.Registered,
            RegisteredAt = now,
        };

        dbContext.Reports.Add(report);
        dbContext.Incidents.Add(incident);

        var payload = new IncidentCreatedV1
        {
            IncidentId = incident.Id,
            ReportId = report.Id,
            ResidentId = command.ResidentId,
            CategoryCode = command.CategoryCode,
            AssetId = null,
            Latitude = command.Latitude,
            Longitude = command.Longitude,
            AttachmentIds = command.AttachmentIds,
            RegisteredAt = now,
        };

        // Один момент времени для регистрации и конверта: occurredAt — бизнес-время события.
        // STUB-03: tenantId не заполняется — в MVP один город.
        var envelope = EventEnvelope<IncidentCreatedV1>.Create(payload, command.CorrelationId, now) with
        {
            ActorId = command.ResidentId,
            ActorRole = "Resident",
        };

        outbox.Enqueue(envelope, AggregateTypes.Incident, incident.Id.ToString());

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsIdempotencyViolation(exception))
        {
            // Параллельный запрос с тем же ключом успел первым. Транзакция уже откатилась,
            // поэтому можно очистить трекер и вернуть его результат вместо ошибки.
            dbContext.ChangeTracker.Clear();

            var concurrent = await FindExistingAsync(command, cancellationToken);

            if (concurrent is null)
            {
                throw;
            }

            return concurrent;
        }

        return new RegisterReportResult(report.Id, incident.Id, incident.RegisteredAt, Created: true);
    }

    private async Task<RegisterReportResult?> FindExistingAsync(
        RegisterReportCommand command,
        CancellationToken cancellationToken)
    {
        var report = await dbContext.Reports
            .AsNoTracking()
            .FirstOrDefaultAsync(
                item => item.ResidentId == command.ResidentId && item.IdempotencyKey == command.IdempotencyKey,
                cancellationToken);

        if (report is null)
        {
            return null;
        }

        var incident = await dbContext.Incidents
            .AsNoTracking()
            .Where(item => item.ReportId == report.Id)
            .Select(item => new { item.Id, item.RegisteredAt })
            .SingleAsync(cancellationToken);

        return new RegisterReportResult(report.Id, incident.Id, incident.RegisteredAt, Created: false);
    }

    private static bool IsIdempotencyViolation(DbUpdateException exception)
    {
        if (exception.InnerException is not PostgresException postgresException)
        {
            return false;
        }

        return postgresException.SqlState == PostgresErrorCodes.UniqueViolation
               && postgresException.ConstraintName == IdempotencyIndex;
    }

    /// <summary>
    /// Обрезает время до микросекунд: PostgreSQL хранит <c>timestamptz</c> с точностью до
    /// микросекунды, а <see cref="DateTimeOffset"/> — до 100 нс. Без обрезки значение из БД
    /// отличалось бы от значения в конверте на несколько тиков.
    /// </summary>
    private static DateTimeOffset TruncateToMicroseconds(DateTimeOffset value)
        => new(value.Ticks - (value.Ticks % 10), value.Offset);
}
