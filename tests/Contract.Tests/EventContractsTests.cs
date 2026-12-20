using System.Reflection;
using System.Text.Json;
using Contracts.Events;
using Xunit;

namespace Contract.Tests;

/// <summary>Проверяет, что сгенерированный реестр соответствует контрактам и их JSON-схемам.</summary>
public sealed class EventContractsTests
{
    [Fact]
    public void Registry_ContainsEveryEventContractType()
    {
        var contractTypes = typeof(IEventContract).Assembly.GetTypes()
            .Where(type => type is { IsInterface: false, IsAbstract: false }
                           && typeof(IEventContract).IsAssignableFrom(type))
            .ToArray();

        Assert.NotEmpty(contractTypes);

        foreach (var contractType in contractTypes)
        {
            var eventType = (string)contractType
                .GetProperty("EventType", BindingFlags.Public | BindingFlags.Static)!
                .GetValue(null)!;
            var eventVersion = (int)contractType
                .GetProperty("EventVersion", BindingFlags.Public | BindingFlags.Static)!
                .GetValue(null)!;

            Assert.True(
                EventContracts.TryGet(eventType, eventVersion, out _),
                $"Контракт {contractType.FullName} отсутствует в реестре.");
        }

        Assert.Equal(contractTypes.Length, EventContracts.All.Count);
    }

    [Fact]
    public void Registry_EveryDescriptorHasEventSchemaInDocsAndContracts()
    {
        var contractSchemas = LoadEventSchemas(Path.Combine(AppContext.BaseDirectory, "contracts"));
        var docsSchemas = LoadEventSchemas(
            Path.Combine(AppContext.BaseDirectory, "docs", "events", "contracts"));

        Assert.Equal(EventContracts.All.Count, contractSchemas.Count);
        Assert.Equal(contractSchemas.Keys.Order(), docsSchemas.Keys.Order());

        foreach (var descriptor in EventContracts.All)
        {
            Assert.True(
                contractSchemas.ContainsKey((descriptor.EventType, descriptor.EventVersion)),
                $"Для события {descriptor.EventType} v{descriptor.EventVersion} нет JSON-схемы.");
        }
    }

    [Fact]
    public void FindTopic_KnownEvent_ReturnsDescriptorTopic()
    {
        foreach (var descriptor in EventContracts.All)
        {
            Assert.Equal(descriptor.Topic, EventContracts.FindTopic(descriptor.EventType));
        }
    }

    [Fact]
    public void FindTopic_UnknownEvent_ReturnsNull()
    {
        Assert.Null(EventContracts.FindTopic("UnknownEvent"));
    }

    private static Dictionary<(string EventType, int EventVersion), string> LoadEventSchemas(string contractsDirectory)
    {
        var schemas = new Dictionary<(string EventType, int EventVersion), string>();

        foreach (var schemaPath in Directory.EnumerateFiles(
                     contractsDirectory,
                     "*.schema.json",
                     SearchOption.AllDirectories))
        {
            using var document = JsonDocument.Parse(File.ReadAllText(schemaPath));
            if (!TryReadEventMetadata(document.RootElement, out var eventType, out var eventVersion))
            {
                continue;
            }

            var added = schemas.TryAdd((eventType, eventVersion), schemaPath);
            Assert.True(added, $"Найдено несколько схем события {eventType} v{eventVersion}.");
        }

        return schemas;
    }

    private static bool TryReadEventMetadata(
        JsonElement root,
        out string eventType,
        out int eventVersion)
    {
        eventType = string.Empty;
        eventVersion = 0;

        if (!root.TryGetProperty("allOf", out var allOf) || allOf.ValueKind != JsonValueKind.Array)
        {
            return false;
        }

        foreach (var part in allOf.EnumerateArray())
        {
            if (part.ValueKind != JsonValueKind.Object
                || !part.TryGetProperty("properties", out var properties)
                || !properties.TryGetProperty("eventType", out var eventTypeProperty)
                || !properties.TryGetProperty("eventVersion", out var eventVersionProperty)
                || !eventTypeProperty.TryGetProperty("const", out var eventTypeValue)
                || !eventVersionProperty.TryGetProperty("const", out var eventVersionValue)
                || eventTypeValue.GetString() is not { } type
                || !eventVersionValue.TryGetInt32(out var version))
            {
                continue;
            }

            eventType = type;
            eventVersion = version;
            return true;
        }

        return false;
    }
}
