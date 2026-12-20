using Microsoft.CodeAnalysis;

namespace Contracts.Generators;

/// <summary>Данные контракта, извлечённые из атрибута и символа типа.</summary>
internal sealed record ContractModel(
    string EventType,
    int EventVersion,
    string Topic,
    string AggregateType,
    string Namespace,
    string TypeName,
    string DeclarationModifiers,
    bool ImplementsContract,
    bool IsPartial,
    bool IsSupported,
    Location Location);
