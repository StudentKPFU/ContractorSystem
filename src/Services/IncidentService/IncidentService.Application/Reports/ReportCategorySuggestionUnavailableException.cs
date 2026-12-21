namespace IncidentService.Application.Reports;

/// <summary>Подсказка категории временно недоступна: модель отключена или вернула непригодный ответ.</summary>
/// <param name="message">Описание причины для журнала.</param>
/// <param name="innerException">Исключение внешнего клиента или разбора, если оно есть.</param>
public sealed class ReportCategorySuggestionUnavailableException(string message, Exception? innerException = null)
    : Exception(message, innerException);
