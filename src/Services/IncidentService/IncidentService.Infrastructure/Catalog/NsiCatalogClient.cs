using Contracts.Nsi;
using Contracts.Nsi.Grpc;
using Grpc.Core;

namespace IncidentService.Infrastructure.Catalog;

/// <summary>Версия справочника, полученная от NSI.</summary>
/// <param name="Version">Номер версии.</param>
/// <param name="Checksum">Контрольная сумма снимка.</param>
/// <param name="PublishedAt">Момент публикации.</param>
public sealed record NsiCatalogVersion(long Version, string Checksum, DateTimeOffset PublishedAt);

/// <summary>Категория из снимка NSI.</summary>
/// <param name="Code">Код категории.</param>
/// <param name="Name">Наименование.</param>
/// <param name="IsActive">Признак использования.</param>
public sealed record NsiCategory(string Code, string Name, bool IsActive);

/// <summary>
/// Клиент gRPC-сервиса NSI для синхронизации категорий.
/// </summary>
/// <remarks>
/// Канал — доверенная внутренняя сеть: NSI слушает gRPC только на localhost, токен не нужен.
/// </remarks>
/// <param name="client">Сгенерированный клиент.</param>
public sealed class NsiCatalogClient(CatalogService.CatalogServiceClient client)
{
    /// <summary>Возвращает последнюю опубликованную версию справочника категорий.</summary>
    /// <param name="cancellationToken">Отмена операции.</param>
    public async Task<NsiCatalogVersion> GetVersionAsync(CancellationToken cancellationToken)
    {
        var reply = await client.GetVersionAsync(
            new VersionRequest { Scope = NsiCatalogScopes.Categories },
            cancellationToken: cancellationToken);

        return new NsiCatalogVersion(reply.CatalogVersion, reply.Checksum, reply.PublishedAt.ToDateTimeOffset());
    }

    /// <summary>Возвращает снимок категорий указанной версии.</summary>
    /// <param name="version">Версия справочника.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    public async Task<IReadOnlyList<NsiCategory>> GetCategoriesAsync(long version, CancellationToken cancellationToken)
    {
        using var call = client.GetSnapshot(
            new SnapshotRequest { Scope = NsiCatalogScopes.Categories, CatalogVersion = version },
            cancellationToken: cancellationToken);

        var categories = new List<NsiCategory>();

        await foreach (var batch in call.ResponseStream.ReadAllAsync(cancellationToken))
        {
            if (batch.ItemsCase == SnapshotBatch.ItemsOneofCase.Categories)
            {
                categories.AddRange(batch.Categories.Items.Select(item => new NsiCategory(item.Code, item.Name, item.IsActive)));
            }
        }

        return categories;
    }
}
