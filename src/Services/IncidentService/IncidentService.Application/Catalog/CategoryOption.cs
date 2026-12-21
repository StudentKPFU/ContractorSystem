namespace IncidentService.Application.Catalog;

/// <summary>Активная категория NSI, доступная для подсказки обращения.</summary>
/// <param name="Code">Код категории.</param>
/// <param name="Name">Название категории.</param>
public sealed record CategoryOption(string Code, string Name);
