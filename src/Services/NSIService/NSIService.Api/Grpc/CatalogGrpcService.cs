using Contracts.Nsi.Grpc;
using Grpc.Core;
using NSIService.Api.Catalog;
using NSIService.Application.Catalog;

namespace NSIService.Api.Grpc;

/// <summary>
/// gRPC-контракт справочников для сервисов-потребителей.
/// </summary>
/// <remarks>
/// REST-снимок остаётся для отладки и ручных проверок; потребители (Dispatch) ходят сюда:
/// снимок крупного справочника выгоднее получать типизированным потоком партий, чем одним JSON.
/// Сервис не требует токена: он слушает только localhost и доступен лишь из доверенной
/// внутренней сети (ADR-003), в отличие от REST-снимка, который идёт через шлюз с JWT.
/// Ошибки предметной области отдаются кодами gRPC: <c>InvalidArgument</c> — неизвестный справочник,
/// <c>NotFound</c> — нет публикации, <c>FailedPrecondition</c> — версия недоступна.
/// </remarks>
/// <param name="snapshotService">Выдача снимка и версии.</param>
/// <param name="streamer">Отправка снимка партиями.</param>
public sealed class CatalogGrpcService(
    ICatalogSnapshotService snapshotService,
    CatalogSnapshotStreamer streamer) : CatalogService.CatalogServiceBase
{
    /// <inheritdoc />
    public override async Task<VersionReply> GetVersion(VersionRequest request, ServerCallContext context)
    {
        try
        {
            var version = await snapshotService.GetVersionAsync(request.Scope, context.CancellationToken);

            return new VersionReply
            {
                Scope = version.Scope,
                CatalogVersion = version.CatalogVersion,
                Checksum = version.Checksum,
                PublishedAt = Google.Protobuf.WellKnownTypes.Timestamp.FromDateTimeOffset(version.PublishedAt),
            };
        }
        catch (CatalogScopeNotSupportedException exception)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, exception.Message));
        }
        catch (CatalogNotPublishedException exception)
        {
            throw new RpcException(new Status(StatusCode.NotFound, exception.Message));
        }
    }

    /// <inheritdoc />
    public override async Task GetSnapshot(
        SnapshotRequest request,
        IServerStreamWriter<SnapshotBatch> responseStream,
        ServerCallContext context)
    {
        CatalogSnapshot snapshot;

        try
        {
            snapshot = await snapshotService.GetAsync(
                request.Scope,
                request.CatalogVersion == 0 ? null : request.CatalogVersion,
                context.CancellationToken);
        }
        catch (CatalogScopeNotSupportedException exception)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, exception.Message));
        }
        catch (CatalogNotPublishedException exception)
        {
            throw new RpcException(new Status(StatusCode.NotFound, exception.Message));
        }
        catch (CatalogVersionConflictException exception)
        {
            throw new RpcException(new Status(StatusCode.FailedPrecondition, exception.Message));
        }

        await streamer.StreamAsync(snapshot, responseStream, context.CancellationToken);
    }
}
