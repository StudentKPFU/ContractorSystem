using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Contracts.Generators;

/// <summary>
/// Создаёт из <c>EventContractAttribute</c> имена событий, реализации <c>IEventContract</c>
/// и общий реестр метаданных для маршрутизации и аудита.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class EventContractGenerator : IIncrementalGenerator
{
    private const string AttributeMetadataName = "Contracts.Events.EventContractAttribute";
    private const string ContractInterfaceDisplayName = "global::Contracts.Events.IEventContract";

    /// <inheritdoc />
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var contracts = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                AttributeMetadataName,
                static (node, _) => node is TypeDeclarationSyntax,
                static (attributeContext, cancellationToken) => ReadContract(attributeContext, cancellationToken))
            .Collect();

        context.RegisterSourceOutput(contracts, static (output, items) => Generate(output, items));
    }

    private static ContractModel ReadContract(
        GeneratorAttributeSyntaxContext context,
        CancellationToken cancellationToken)
    {
        var type = (INamedTypeSymbol)context.TargetSymbol;
        var attribute = context.Attributes[0];
        var arguments = attribute.ConstructorArguments;

        var eventType = arguments.Length > 0 ? arguments[0].Value as string ?? string.Empty : string.Empty;
        var eventVersion = arguments.Length > 1 && arguments[1].Value is int version ? version : 0;
        var topic = arguments.Length > 2 ? arguments[2].Value as string ?? string.Empty : string.Empty;
        var aggregateType = arguments.Length > 3 ? arguments[3].Value as string ?? string.Empty : string.Empty;
        var location = attribute.ApplicationSyntaxReference?.GetSyntax(cancellationToken).GetLocation()
            ?? type.Locations.FirstOrDefault()
            ?? Location.None;

        var isPartial = type.DeclaringSyntaxReferences.Length > 0
            && type.DeclaringSyntaxReferences.All(reference =>
                reference.GetSyntax(cancellationToken) is TypeDeclarationSyntax syntax
                && syntax.Modifiers.Any(SyntaxKind.PartialKeyword));

        var isSupported = type.IsRecord
            && type.TypeKind == TypeKind.Class
            && !type.IsGenericType
            && type.ContainingType is null
            && !type.IsFileLocal;

        return new ContractModel(
            eventType,
            eventVersion,
            topic,
            aggregateType,
            type.ContainingNamespace.IsGlobalNamespace ? string.Empty : type.ContainingNamespace.ToDisplayString(),
            type.Name,
            GetDeclarationModifiers(type),
            type.AllInterfaces.Any(@interface =>
                @interface.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) == ContractInterfaceDisplayName),
            isPartial,
            isSupported,
            location);
    }

    private static string GetDeclarationModifiers(INamedTypeSymbol type)
    {
        var modifiers = new StringBuilder(GetAccessibilityKeyword(type.DeclaredAccessibility));
        if (type.IsSealed)
        {
            modifiers.Append(" sealed");
        }
        else if (type.IsAbstract)
        {
            modifiers.Append(" abstract");
        }

        return modifiers.ToString();
    }

    private static string GetAccessibilityKeyword(Accessibility accessibility)
        => accessibility switch
        {
            Accessibility.Public => "public",
            Accessibility.Internal => "internal",
            Accessibility.Protected => "protected",
            Accessibility.ProtectedAndInternal => "private protected",
            Accessibility.ProtectedOrInternal => "protected internal",
            _ => "private",
        };

    private static void Generate(SourceProductionContext output, ImmutableArray<ContractModel> models)
    {
        var candidates = new List<ContractModel>();

        foreach (var model in models)
        {
            if (!HasValidMetadata(model))
            {
                output.ReportDiagnostic(Diagnostic.Create(
                    EventContractDiagnostics.InvalidMetadata,
                    model.Location));
            }
            else if (!model.ImplementsContract)
            {
                output.ReportDiagnostic(Diagnostic.Create(
                    EventContractDiagnostics.NotAnEventContract,
                    model.Location,
                    model.TypeName));
            }
            else if (!model.IsPartial)
            {
                output.ReportDiagnostic(Diagnostic.Create(
                    EventContractDiagnostics.NotPartial,
                    model.Location,
                    model.TypeName));
            }
            else if (!model.IsSupported)
            {
                output.ReportDiagnostic(Diagnostic.Create(
                    EventContractDiagnostics.UnsupportedContract,
                    model.Location,
                    model.TypeName));
            }
            else
            {
                candidates.Add(model);
            }
        }

        var duplicateTypes = candidates
            .GroupBy(model => (model.EventType, model.EventVersion))
            .Where(group => group.Count() > 1)
            .SelectMany(group => group)
            .ToArray();

        foreach (var model in duplicateTypes)
        {
            output.ReportDiagnostic(Diagnostic.Create(
                EventContractDiagnostics.DuplicateContract,
                model.Location,
                model.EventType,
                model.EventVersion));
        }

        var uniqueCandidates = candidates.Except(duplicateTypes).ToList();
        var inconsistentTypes = uniqueCandidates
            .GroupBy(model => model.EventType, StringComparer.Ordinal)
            .Where(group =>
                group.Select(model => model.Topic).Distinct(StringComparer.Ordinal).Count() > 1
                || group.Select(model => model.AggregateType).Distinct(StringComparer.Ordinal).Count() > 1)
            .SelectMany(group => group)
            .ToArray();

        foreach (var model in inconsistentTypes)
        {
            output.ReportDiagnostic(Diagnostic.Create(
                EventContractDiagnostics.InconsistentVersions,
                model.Location,
                model.EventType));
        }

        var valid = uniqueCandidates
            .Except(inconsistentTypes)
            .OrderBy(model => model.EventType, StringComparer.Ordinal)
            .ThenBy(model => model.EventVersion)
            .ThenBy(model => model.TypeName, StringComparer.Ordinal)
            .ToArray();

        if (valid.Length == 0)
        {
            return;
        }

        EmitContractParts(output, valid);
        EmitEventTypeNames(output, valid);
        EmitRegistry(output, valid);
    }

    private static bool HasValidMetadata(ContractModel model)
        => !string.IsNullOrWhiteSpace(model.EventType)
           && SyntaxFacts.IsValidIdentifier(model.EventType)
           && SyntaxFacts.GetKeywordKind(model.EventType) == SyntaxKind.None
           && model.EventVersion > 0
           && !string.IsNullOrWhiteSpace(model.Topic)
           && !string.IsNullOrWhiteSpace(model.AggregateType);

    private static void EmitContractParts(SourceProductionContext output, IReadOnlyList<ContractModel> contracts)
    {
        var source = new StringBuilder();
        AppendHeader(source);

        foreach (var namespaceGroup in contracts
                     .GroupBy(model => model.Namespace, StringComparer.Ordinal)
                     .OrderBy(group => group.Key, StringComparer.Ordinal))
        {
            var hasNamespace = !string.IsNullOrEmpty(namespaceGroup.Key);
            if (hasNamespace)
            {
                AppendLine(source, $"namespace {namespaceGroup.Key}");
                AppendLine(source, "{");
            }

            foreach (var contract in namespaceGroup)
            {
                AppendLine(source, $"    {contract.DeclarationModifiers} partial record {contract.TypeName}");
                AppendLine(source, "    {");
                AppendLine(source, "        /// <inheritdoc />");
                AppendLine(source, $"        public static string EventType => global::Contracts.Events.EventTypeNames.{contract.EventType};");
                AppendLine(source);
                AppendLine(source, "        /// <inheritdoc />");
                AppendLine(source, $"        public static int EventVersion => {contract.EventVersion};");
                AppendLine(source, "    }");
                AppendLine(source);
            }

            if (hasNamespace)
            {
                AppendLine(source, "}");
                AppendLine(source);
            }
        }

        output.AddSource("EventContractParts.g.cs", SourceText.From(source.ToString(), Encoding.UTF8));
    }

    private static void EmitEventTypeNames(SourceProductionContext output, IReadOnlyList<ContractModel> contracts)
    {
        var source = new StringBuilder();
        AppendHeader(source);
        AppendLine(source, "namespace Contracts.Events;");
        AppendLine(source);
        AppendLine(source, "/// <summary>Имена событий, зарегистрированных атрибутом <see cref=\"EventContractAttribute\"/>.</summary>");
        AppendLine(source, "public static class EventTypeNames");
        AppendLine(source, "{");

        var names = contracts
            .Select(contract => contract.EventType)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

        foreach (var name in names)
        {
            AppendLine(source, $"    /// <summary>Имя события <c>{name}</c> из каталога.</summary>");
            AppendLine(source, $"    public const string {name} = {SymbolDisplay.FormatLiteral(name, quote: true)};");
            AppendLine(source);
        }

        source.Length -= 1;
        AppendLine(source, "}");
        output.AddSource("EventTypeNames.g.cs", SourceText.From(source.ToString(), Encoding.UTF8));
    }

    private static void EmitRegistry(SourceProductionContext output, IReadOnlyList<ContractModel> contracts)
    {
        var source = new StringBuilder();
        AppendHeader(source);
        AppendLine(source, "using System;");
        AppendLine(source, "using System.Collections.Generic;");
        AppendLine(source, "using System.Diagnostics.CodeAnalysis;");
        AppendLine(source, "using System.Linq;");
        AppendLine(source);
        AppendLine(source, "namespace Contracts.Events;");
        AppendLine(source);
        AppendLine(source, "/// <summary>Метаданные версии контракта события.</summary>");
        AppendLine(source, "/// <param name=\"EventType\">Имя события из каталога.</param>");
        AppendLine(source, "/// <param name=\"EventVersion\">Версия контракта события.</param>");
        AppendLine(source, "/// <param name=\"Topic\">Топик Kafka, в который публикуется событие.</param>");
        AppendLine(source, "/// <param name=\"AggregateType\">Тип агрегата, к которому относится событие.</param>");
        AppendLine(source, "public sealed record EventContractDescriptor(");
        AppendLine(source, "    string EventType,");
        AppendLine(source, "    int EventVersion,");
        AppendLine(source, "    string Topic,");
        AppendLine(source, "    string AggregateType);");
        AppendLine(source);
        AppendLine(source, "/// <summary>Сгенерированный реестр метаданных контрактов событий.</summary>");
        AppendLine(source, "public static class EventContracts");
        AppendLine(source, "{");
        AppendLine(source, "    private static readonly EventContractDescriptor[] Descriptors =");
        AppendLine(source, "    [");

        foreach (var contract in contracts)
        {
            AppendLine(source,
                $"        new({SymbolDisplay.FormatLiteral(contract.EventType, quote: true)}, "
                + $"{contract.EventVersion}, "
                + $"{SymbolDisplay.FormatLiteral(contract.Topic, quote: true)}, "
                + $"{SymbolDisplay.FormatLiteral(contract.AggregateType, quote: true)}),");
        }

        AppendLine(source, "    ];");
        AppendLine(source);
        AppendLine(source, "    private static readonly Dictionary<(string EventType, int EventVersion), EventContractDescriptor> ByTypeAndVersion =");
        AppendLine(source, "        Descriptors.ToDictionary(static descriptor => (descriptor.EventType, descriptor.EventVersion));");
        AppendLine(source);
        AppendLine(source, "    private static readonly Dictionary<string, string> TopicsByEvent =");
        AppendLine(source, "        Descriptors");
        AppendLine(source, "            .GroupBy(static descriptor => descriptor.EventType, StringComparer.Ordinal)");
        AppendLine(source, "            .ToDictionary(static group => group.Key, static group => group.First().Topic, StringComparer.Ordinal);");
        AppendLine(source);
        AppendLine(source, "    /// <summary>Все зарегистрированные версии контрактов событий.</summary>");
        AppendLine(source, "    public static IReadOnlyList<EventContractDescriptor> All => Descriptors;");
        AppendLine(source);
        AppendLine(source, "    /// <summary>Находит метаданные события по имени и версии контракта.</summary>");
        AppendLine(source, "    public static bool TryGet(");
        AppendLine(source, "        string eventType,");
        AppendLine(source, "        int eventVersion,");
        AppendLine(source, "        [NotNullWhen(true)] out EventContractDescriptor? descriptor)");
        AppendLine(source, "        => ByTypeAndVersion.TryGetValue((eventType, eventVersion), out descriptor);");
        AppendLine(source);
        AppendLine(source, "    /// <summary>Возвращает метаданные события или сообщает, что контракт не зарегистрирован.</summary>");
        AppendLine(source, "    public static EventContractDescriptor GetRequired(string eventType, int eventVersion)");
        AppendLine(source, "    {");
        AppendLine(source, "        if (TryGet(eventType, eventVersion, out var descriptor))");
        AppendLine(source, "        {");
        AppendLine(source, "            return descriptor;");
        AppendLine(source, "        }");
        AppendLine(source);
        AppendLine(source, "        throw new InvalidOperationException(");
        AppendLine(source, "            $\"Для события '{eventType}' версии {eventVersion} не зарегистрирован контракт.\");");
        AppendLine(source, "    }");
        AppendLine(source);
        AppendLine(source, "    /// <summary>Возвращает топик события по имени или <see langword=\"null\"/>, если контракт не зарегистрирован.</summary>");
        AppendLine(source, "    public static string? FindTopic(string eventType)");
        AppendLine(source, "        => TopicsByEvent.TryGetValue(eventType, out var topic) ? topic : null;");
        AppendLine(source, "}");

        output.AddSource("EventContracts.g.cs", SourceText.From(source.ToString(), Encoding.UTF8));
    }

    private static void AppendHeader(StringBuilder source)
    {
        AppendLine(source, "// <auto-generated />");
        AppendLine(source, "#nullable enable");
        AppendLine(source);
    }

    private static void AppendLine(StringBuilder source, string text = "")
        => source.Append(text).Append('\n');
}
