using System.Security.Cryptography;
using System.Text.Json;

namespace NSIService.Application.Catalog;

/// <summary>
/// Контрольная сумма снимка справочника.
/// </summary>
/// <remarks>
/// Считается по каноническому JSON набора: порядок сущностей задан запросами, порядок полей —
/// объявлением записей, поэтому две одинаковые выборки дают одинаковую сумму. Потребитель
/// сравнивает сумму из события с суммой из снимка и не разбирает содержимое.
/// </remarks>
public static class CatalogChecksum
{
    /// <summary>Считает контрольную сумму набора сущностей.</summary>
    /// <param name="items">Содержимое снимка.</param>
    /// <returns>SHA-256 в нижнем регистре hex.</returns>
    public static string Compute(CatalogSnapshotItems items)
    {
        ArgumentNullException.ThrowIfNull(items);

        var json = JsonSerializer.SerializeToUtf8Bytes(items);
        var hash = SHA256.HashData(json);

        return Convert.ToHexStringLower(hash);
    }
}
