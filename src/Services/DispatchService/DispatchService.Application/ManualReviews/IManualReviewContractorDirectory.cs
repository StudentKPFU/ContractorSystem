namespace DispatchService.Application.ManualReviews;

/// <summary>Организация, доступная для назначения мэрией.</summary>
/// <param name="Id">Идентификатор организации.</param>
/// <param name="CityCode">Город организации.</param>
public sealed record EligibleContractor(Guid Id, string CityCode);

/// <summary>Проверка организации по локальной проекции NSI.</summary>
public interface IManualReviewContractorDirectory
{
    /// <summary>Находит активную организацию, имеющую право получать наряды.</summary>
    /// <param name="contractorId">Идентификатор организации.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Организация либо <c>null</c>, если она не подходит.</returns>
    Task<EligibleContractor?> FindEligibleAsync(
        Guid contractorId,
        CancellationToken cancellationToken = default);
}
