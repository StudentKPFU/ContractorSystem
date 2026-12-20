using Contracts.Generators;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace Generators.Tests;

/// <summary>Проверяет генерацию кода и диагностики по атрибутам контрактов событий.</summary>
public sealed class EventContractGeneratorTests
{
    private const string Stubs = """
        namespace Contracts.Events
        {
            [System.AttributeUsage(System.AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
            public sealed class EventContractAttribute(string name, int version, string topic, string aggregateType)
                : System.Attribute
            {
                public string Name { get; } = name;
                public int Version { get; } = version;
                public string Topic { get; } = topic;
                public string AggregateType { get; } = aggregateType;
            }

            public interface IEventContract
            {
                static abstract string EventType { get; }
                static abstract int EventVersion { get; }
            }
        }
        """;

    private const string ValidContract = """
        [EventContract("TestEvent", 1, "test.events", "TestAggregate")]
        public sealed partial record TestEventV1 : IEventContract
        {
        }
        """;

    [Fact]
    public void Generate_ValidContract_EmitsPropertiesNamesAndRegistry()
    {
        var result = Run(Source(ValidContract));

        Assert.Empty(result.Diagnostics);
        Assert.Contains(
            "public static string EventType => global::Contracts.Events.EventTypeNames.TestEvent;",
            result.GeneratedSources["EventContractParts.g.cs"],
            StringComparison.Ordinal);
        Assert.Contains(
            "public static int EventVersion => 1;",
            result.GeneratedSources["EventContractParts.g.cs"],
            StringComparison.Ordinal);
        Assert.Contains(
            "public const string TestEvent = \"TestEvent\";",
            result.GeneratedSources["EventTypeNames.g.cs"],
            StringComparison.Ordinal);
        Assert.Contains(
            "new(\"TestEvent\", 1, \"test.events\", \"TestAggregate\")",
            result.GeneratedSources["EventContracts.g.cs"],
            StringComparison.Ordinal);
        AssertNoCompilationErrors(result);
    }

    [Fact]
    public void Generate_SameNameDifferentVersions_AllowsConsistentMetadata()
    {
        var result = Run(Source("""
            [EventContract("TestEvent", 1, "test.events", "TestAggregate")]
            public sealed partial record TestEventV1 : IEventContract
            {
            }

            [EventContract("TestEvent", 2, "test.events", "TestAggregate")]
            public sealed partial record TestEventV2 : IEventContract
            {
            }
            """));

        Assert.Empty(result.Diagnostics);
        Assert.Equal(1, CountOccurrences(
            result.GeneratedSources["EventTypeNames.g.cs"],
            "public const string TestEvent ="));
        Assert.Equal(2, CountOccurrences(
            result.GeneratedSources["EventContracts.g.cs"],
            "new(\"TestEvent\""));
        AssertNoCompilationErrors(result);
    }

    [Fact]
    public void Generate_DuplicateTypeAndVersion_ReportsEvgen001()
    {
        var result = Run(Source("""
            [EventContract("TestEvent", 1, "test.events", "TestAggregate")]
            public sealed partial record TestEventV1 : IEventContract
            {
            }

            [EventContract("TestEvent", 1, "test.events", "TestAggregate")]
            public sealed partial record DuplicateEventV1 : IEventContract
            {
            }
            """));

        Assert.Equal(2, CountDiagnostics(result, "EVGEN001"));
    }

    [Theory]
    [InlineData("", 1, "test.events", "TestAggregate")]
    [InlineData("Test-Event", 1, "test.events", "TestAggregate")]
    [InlineData("TestEvent", 0, "test.events", "TestAggregate")]
    [InlineData("TestEvent", 1, "", "TestAggregate")]
    [InlineData("TestEvent", 1, "test.events", "")]
    public void Generate_InvalidMetadata_ReportsEvgen002(
        string eventType,
        int version,
        string topic,
        string aggregateType)
    {
        var declaration = $$"""
            [EventContract("{{eventType}}", {{version}}, "{{topic}}", "{{aggregateType}}")]
            public sealed partial record TestEventV1 : IEventContract
            {
            }
            """;

        var result = Run(Source(declaration));

        Assert.Equal(1, CountDiagnostics(result, "EVGEN002"));
    }

    [Fact]
    public void Generate_TypeWithoutInterface_ReportsEvgen003()
    {
        var result = Run(Source("""
            [EventContract("TestEvent", 1, "test.events", "TestAggregate")]
            public sealed partial record TestEventV1
            {
            }
            """));

        Assert.Equal(1, CountDiagnostics(result, "EVGEN003"));
    }

    [Fact]
    public void Generate_NotPartialContract_ReportsEvgen004()
    {
        var result = Run(Source("""
            [EventContract("TestEvent", 1, "test.events", "TestAggregate")]
            public sealed record TestEventV1 : IEventContract
            {
            }
            """));

        Assert.Equal(1, CountDiagnostics(result, "EVGEN004"));
    }

    [Fact]
    public void Generate_VersionsWithDifferentMetadata_ReportsEvgen005()
    {
        var result = Run(Source("""
            [EventContract("TestEvent", 1, "test.events", "TestAggregate")]
            public sealed partial record TestEventV1 : IEventContract
            {
            }

            [EventContract("TestEvent", 2, "other.events", "TestAggregate")]
            public sealed partial record TestEventV2 : IEventContract
            {
            }
            """));

        Assert.Equal(2, CountDiagnostics(result, "EVGEN005"));
        Assert.Equal(0, CountDiagnostics(result, "EVGEN001"));
    }

    [Fact]
    public void Generate_NotRecordContract_ReportsEvgen006()
    {
        var result = Run(Source("""
            [EventContract("TestEvent", 1, "test.events", "TestAggregate")]
            public sealed partial class TestEventV1 : IEventContract
            {
                public static string EventType => "TestEvent";
                public static int EventVersion => 1;
            }
            """));

        Assert.Equal(1, CountDiagnostics(result, "EVGEN006"));
    }

    private static GeneratorResult Run(string source)
    {
        var parseOptions = new CSharpParseOptions(LanguageVersion.Preview);
        var compilation = CSharpCompilation.Create(
            "EventContractGeneratorTests",
            [CSharpSyntaxTree.ParseText(source, parseOptions)],
            GetReferences(),
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable));

        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            [new EventContractGenerator().AsSourceGenerator()],
            parseOptions: parseOptions);
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var outputCompilation, out _);

        var runResult = driver.GetRunResult();
        var generatedSources = runResult.Results
            .SelectMany(result => result.GeneratedSources)
            .ToDictionary(source => source.HintName, source => source.SourceText.ToString());

        return new GeneratorResult(runResult.Diagnostics, generatedSources, outputCompilation);
    }

    private static IEnumerable<MetadataReference> GetReferences()
    {
        var trustedAssemblies = (string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!;
        return trustedAssemblies
            .Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path));
    }

    private static string Source(string declarations)
        => $$"""
            using Contracts.Events;

            {{Stubs}}

            namespace Test.Contracts
            {
            {{declarations}}
            }
            """;

    private static int CountDiagnostics(GeneratorResult result, string id)
        => result.Diagnostics.Count(diagnostic => diagnostic.Id == id);

    private static int CountOccurrences(string source, string value)
    {
        var count = 0;
        var start = 0;
        while ((start = source.IndexOf(value, start, StringComparison.Ordinal)) >= 0)
        {
            count++;
            start += value.Length;
        }

        return count;
    }

    private static void AssertNoCompilationErrors(GeneratorResult result)
    {
        var errors = result.Compilation.GetDiagnostics()
            .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
            .Select(diagnostic => diagnostic.ToString())
            .ToArray();

        Assert.True(errors.Length == 0, string.Join(System.Environment.NewLine, errors));
    }

    private sealed record GeneratorResult(
        System.Collections.Immutable.ImmutableArray<Diagnostic> Diagnostics,
        IReadOnlyDictionary<string, string> GeneratedSources,
        Compilation Compilation);
}
