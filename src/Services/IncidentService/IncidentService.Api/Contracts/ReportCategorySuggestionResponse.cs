namespace IncidentService.Api.Contracts;

/// <summary>Ответ с одной подсказкой категории либо без неё.</summary>
/// <param name="Suggestion">Подсказка или <c>null</c>, если подходящей категории нет.</param>
public sealed record ReportCategorySuggestionResponse(ReportCategorySuggestionDto? Suggestion);

/// <summary>Подсказанная активная категория обращения.</summary>
/// <param name="CategoryCode">Код категории из локальной проекции NSI.</param>
/// <param name="CategoryName">Название категории из локальной проекции NSI.</param>
/// <param name="Reason">Короткое пояснение модели, не более 150 символов.</param>
public sealed record ReportCategorySuggestionDto(string CategoryCode, string CategoryName, string Reason);
