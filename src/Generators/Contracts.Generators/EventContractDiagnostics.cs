using Microsoft.CodeAnalysis;

namespace Contracts.Generators;

/// <summary>Диагностики неверных описаний контрактов событий.</summary>
internal static class EventContractDiagnostics
{
    public static readonly DiagnosticDescriptor DuplicateContract = new(
        id: "EVGEN001",
        title: "Дубликат контракта события",
        messageFormat: "Событие '{0}' версии {1} описано несколькими контрактами",
        category: "Contracts.Events",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor InvalidMetadata = new(
        id: "EVGEN002",
        title: "Некорректные метаданные контракта события",
        messageFormat: "Имя и топик события, а также тип агрегата должны быть непустыми; имя должно быть допустимым идентификатором C#, версия — положительной",
        category: "Contracts.Events",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor NotAnEventContract = new(
        id: "EVGEN003",
        title: "Тип не реализует IEventContract",
        messageFormat: "Тип '{0}' с атрибутом EventContract должен реализовывать IEventContract",
        category: "Contracts.Events",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor NotPartial = new(
        id: "EVGEN004",
        title: "Контракт события не объявлен partial",
        messageFormat: "Тип '{0}' должен быть объявлен partial: генератор добавляет EventType и EventVersion в его вторую часть",
        category: "Contracts.Events",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor InconsistentVersions = new(
        id: "EVGEN005",
        title: "Версии события расходятся в метаданных",
        messageFormat: "Версии события '{0}' должны находиться в одном топике и иметь один тип агрегата",
        category: "Contracts.Events",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor UnsupportedContract = new(
        id: "EVGEN006",
        title: "Неподдерживаемая форма контракта события",
        messageFormat: "Тип '{0}' не поддерживается генератором: контракт должен быть невложенным негенерическим record-классом",
        category: "Contracts.Events",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);
}
