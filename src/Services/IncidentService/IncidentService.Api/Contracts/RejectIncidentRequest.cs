namespace IncidentService.Api.Contracts;

/// <summary>Тело запроса претензии жителя.</summary>
public sealed class RejectIncidentRequest
{
    /// <summary>Обязательный комментарий к претензии, до 2000 символов.</summary>
    public string? Comment { get; init; }
}
