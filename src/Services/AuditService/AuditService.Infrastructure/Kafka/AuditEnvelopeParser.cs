using System.Security.Cryptography;
using System.Text.Json;
using AuditService.Infrastructure.ClickHouse;

namespace AuditService.Infrastructure.Kafka;

/// <summary>Проверяет общий конверт, не десериализуя неизвестное тело события в типизированный контракт.</summary>
internal static class AuditEnvelopeParser
{
    public static bool TryParse(
        ReadOnlyMemory<byte> raw,
        string topic,
        uint partition,
        ulong offset,
        string? kafkaKey,
        out AuditEventRow? row,
        out string error)
    {
        row = null;
        error = string.Empty;

        try
        {
            using var document = JsonDocument.Parse(raw);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                error = "Event envelope must be a JSON object.";
                return false;
            }

            if (!TryRequiredGuid(root, "eventId", out var eventId)
                || !TryRequiredString(root, "eventType", out var eventType)
                || !TryRequiredPositiveInt(root, "eventVersion", out var eventVersion)
                || !TryRequiredDateTime(root, "occurredAt", out var occurredAt)
                || !TryRequiredGuid(root, "correlationId", out var correlationId)
                || !root.TryGetProperty("payload", out var payload)
                || payload.ValueKind != JsonValueKind.Object)
            {
                error = "Event envelope is missing a valid required field or object payload.";
                return false;
            }

            if (!TryOptionalGuid(root, "causationId", out var causationId)
                || !TryOptionalGuid(root, "actorId", out var actorId)
                || !TryOptionalGuid(root, "tenantId", out var tenantId)
                || !TryOptionalString(root, "actorRole", out var actorRole))
            {
                error = "Event envelope contains an invalid optional metadata field.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(kafkaKey))
            {
                error = "Kafka record has no aggregate key.";
                return false;
            }

            row = new AuditEventRow(
                eventId,
                topic,
                partition,
                offset,
                ResolveAggregateType(eventType),
                kafkaKey,
                eventType,
                checked((uint)eventVersion),
                occurredAt,
                correlationId,
                causationId,
                actorId,
                actorRole,
                tenantId,
                System.Text.Encoding.UTF8.GetString(raw.Span),
                Convert.ToHexString(SHA256.HashData(raw.Span)).ToLowerInvariant());

            return true;
        }
        catch (JsonException exception)
        {
            error = exception.Message;
            return false;
        }
    }

    private static string ResolveAggregateType(string eventType)
        => eventType switch
        {
            "ReportCreated" => "Report",
            "IncidentCreated" or "IncidentRejected" or "IncidentStatusChanged"
                or "ResidentDecisionReceived" or "IncidentClosed" => "Incident",
            "WorkOrderAssigned" or "WorkOrderAccepted" or "WorkOrderRejectedByContractor"
                or "WorkOrderReassigned" or "WorkOrderAssignedToWorker"
                or "WorkOrderAssignedToTeamMembers" or "WorkOrderAssignedToWholeCrew"
                or "WorkStarted" or "WorkCompletionSubmitted" or "WorkCompletionRejected"
                or "WorkOrderWorkersReassigned" or "WorkOrderResolved" or "WorkOrderClosed"
                or "WorkOrderReopenedForRework" or "SlaViolationDetected"
                or "ManualReviewDecisionRecorded" => "WorkOrder",
            "PenaltyIssued" or "PenaltyDisputed" or "PenaltyResolved"
                or "InvoiceIssued" or "InvoicePaymentRegistered" => "Penalty",
            "AttachmentUploaded" or "AttachmentScanCompleted" or "AttachmentOrphanDetected" => "Attachment",
            "NotificationDelivered" or "NotificationFailed" => "Notification",
            "CatalogVersionPublished" or "FacilityResponsibilityChanged" => "CatalogScope",
            _ => string.Empty,
        };

    private static bool TryRequiredGuid(JsonElement root, string name, out Guid value)
    {
        value = Guid.Empty;
        return root.TryGetProperty(name, out var element)
               && element.ValueKind == JsonValueKind.String
               && element.TryGetGuid(out value);
    }

    private static bool TryRequiredString(JsonElement root, string name, out string value)
    {
        value = string.Empty;
        if (!root.TryGetProperty(name, out var element) || element.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        value = element.GetString() ?? string.Empty;
        return !string.IsNullOrWhiteSpace(value);
    }

    private static bool TryRequiredPositiveInt(JsonElement root, string name, out int value)
    {
        value = 0;
        return root.TryGetProperty(name, out var element)
               && element.TryGetInt32(out value)
               && value > 0;
    }

    private static bool TryRequiredDateTime(JsonElement root, string name, out DateTimeOffset value)
    {
        value = default;
        return root.TryGetProperty(name, out var element)
               && element.ValueKind == JsonValueKind.String
               && element.TryGetDateTimeOffset(out value);
    }

    private static bool TryOptionalGuid(JsonElement root, string name, out Guid? value)
    {
        value = null;
        if (!root.TryGetProperty(name, out var element) || element.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        if (element.ValueKind != JsonValueKind.String || !element.TryGetGuid(out var parsed))
        {
            return false;
        }

        value = parsed;
        return true;
    }

    private static bool TryOptionalString(JsonElement root, string name, out string? value)
    {
        value = null;
        if (!root.TryGetProperty(name, out var element) || element.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        if (element.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        value = element.GetString();
        return true;
    }
}
