using System.Text.Json;
using Json.Schema;
using Xunit;

namespace Contract.Tests;

/// <summary>
/// Загружает JSON-схемы контрактов, скопированные в каталог сборки из <c>/contracts</c>.
/// </summary>
internal static class TestContracts
{
    private static readonly string SchemaDirectory = Path.Combine(AppContext.BaseDirectory, "contracts");

    private static readonly Dictionary<string, JsonSchema> Schemas = LoadAllSchemas();

    /// <summary>Читает схему по пути относительно каталога контрактов.</summary>
    public static JsonSchema Load(string relativePath) => Schemas[ToKey(relativePath)];

    /// <summary>Проверяет JSON по схеме и падает с перечнем нарушений.</summary>
    public static void AssertValid(JsonSchema schema, string json)
    {
        using var document = JsonDocument.Parse(json);
        var results = schema.Evaluate(
            document.RootElement,
            new EvaluationOptions
            {
                OutputFormat = OutputFormat.List,
                RequireFormatValidation = true,
            });

        Assert.True(results.IsValid, $"JSON не соответствует схеме:{Environment.NewLine}{Describe(results)}");
    }

    /// <remarks>
    /// Схемы ссылаются друг на друга относительно <c>$id</c>: из
    /// <c>…/contracts/incident/incident-created.schema.json</c> ссылка <c>../event-envelope.schema.json</c>
    /// указывает на <c>…/contracts/event-envelope.schema.json</c>. <see cref="JsonSchema.FromText"/>
    /// регистрирует разобранную схему в <see cref="SchemaRegistry.Global"/> по её <c>$id</c>, поэтому
    /// каталог читается целиком один раз, а ссылки разрешает реестр схем.
    /// </remarks>
    private static Dictionary<string, JsonSchema> LoadAllSchemas()
    {
        var schemas = new Dictionary<string, JsonSchema>(StringComparer.OrdinalIgnoreCase);

        foreach (var schemaPath in Directory.EnumerateFiles(SchemaDirectory, "*.schema.json", SearchOption.AllDirectories))
        {
            var key = ToKey(Path.GetRelativePath(SchemaDirectory, schemaPath));
            schemas[key] = JsonSchema.FromText(File.ReadAllText(schemaPath));
        }

        return schemas;
    }

    private static string ToKey(string relativePath) => relativePath.Replace('\\', '/');

    private static string Describe(EvaluationResults results)
    {
        var lines = new List<string>();
        Collect(results, lines);

        return lines.Count == 0 ? "(схема не сообщила подробностей)" : string.Join(Environment.NewLine, lines);

        static void Collect(EvaluationResults node, List<string> lines)
        {
            if (node.Errors is { Count: > 0 })
            {
                var errors = string.Join("; ", node.Errors.Select(error => $"{error.Key}: {error.Value}"));
                lines.Add($"{node.InstanceLocation}: {errors}");
            }

            if (node.Details is null)
            {
                return;
            }

            foreach (var detail in node.Details)
            {
                Collect(detail, lines);
            }
        }
    }
}
