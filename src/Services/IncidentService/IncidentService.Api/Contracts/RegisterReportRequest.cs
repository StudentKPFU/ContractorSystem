using System.ComponentModel.DataAnnotations;

namespace IncidentService.Api.Contracts;

/// <summary>
/// Тело запроса на регистрацию обращения.
/// </summary>
public sealed class RegisterReportRequest
{
    /// <summary>Код категории из справочника NSI.</summary>
    [Required(ErrorMessage = "Категория обязательна.")]
    [MaxLength(64, ErrorMessage = "Код категории длиннее 64 символов.")]
    public string CategoryCode { get; init; } = string.Empty;

    /// <summary>Описание проблемы.</summary>
    [Required(ErrorMessage = "Описание обязательно.")]
    [MinLength(10, ErrorMessage = "Описание короче 10 символов.")]
    [MaxLength(4000, ErrorMessage = "Описание длиннее 4000 символов.")]
    public string Description { get; init; } = string.Empty;

    /// <summary>Адрес текстом, необязателен.</summary>
    [MaxLength(500, ErrorMessage = "Адрес длиннее 500 символов.")]
    public string? AddressText { get; init; }

    /// <summary>Широта.</summary>
    [Range(-90.0, 90.0, ErrorMessage = "Широта вне диапазона -90…90.")]
    public double Latitude { get; init; }

    /// <summary>Долгота.</summary>
    [Range(-180.0, 180.0, ErrorMessage = "Долгота вне диапазона -180…180.")]
    public double Longitude { get; init; }

    /// <summary>Вид объекта из справочника NSI. Необязателен: житель может ошибиться или не выбрать.</summary>
    [MaxLength(64, ErrorMessage = "Код вида объекта длиннее 64 символов.")]
    public string? AssetKindCode { get; init; }

    /// <summary>Идентификаторы файлов из File Storage.</summary>
    public IReadOnlyList<Guid> AttachmentIds { get; init; } = [];
}
