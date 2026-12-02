using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Json.Schema;
using Xunit;

namespace Contract.Tests;

/// <summary>
/// Загружает JSON-схемы контрактов, скопированные в каталог сборки из <c>/contracts</c>.
/// </summary>
internal static partial class TestContracts
{
    private static readonly string SchemaDirectory = Path.Combine(AppContext.BaseDirectory, "contracts");

    /// <summary>Читает схему по имени файла.</summary>
    public static JsonSchema Load(string fileName)
        => JsonSchema.FromText(ResolveReferences(Path.Combine(SchemaDirectory, fileName)));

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

    /// <remarks>
    /// Файлы в <c>/contracts</c> — копии <c>docs/events/contracts</c>, и в них остаются
    /// относительные ссылки вида <c>"$ref": "../envelope.schema.json"</c>. При этом документ
    /// конверта объявляет собственный <c>$id</c>, который не совпадает с целью ссылки, поэтому
    /// ссылка разворачивается подстановкой содержимого файла: без сети и без правки схем.
    /// </remarks>
    private static string ResolveReferences(string schemaPath)
    {
        var text = File.ReadAllText(schemaPath);
        var directory = Path.GetDirectoryName(schemaPath)!;

        foreach (Match match in ReferencePattern().Matches(text))
        {
            var target = match.Groups["target"].Value;
            var referencedPath = Path.GetFullPath(Path.Combine(directory, target));

            // Ссылка написана для раскладки docs (contracts/incident/..., contracts/dispatch/...),
            // а копии лежат плоско, поэтому при отсутствии файла он ищется в каталоге схем по имени.
            if (!File.Exists(referencedPath))
            {
                referencedPath = Path.Combine(SchemaDirectory, Path.GetFileName(target));
            }

            var referenced = JsonNode.Parse(File.ReadAllText(referencedPath))!.AsObject();

            referenced.Remove("$schema");
            referenced.Remove("$id");
            text = text.Replace(match.Value, referenced.ToJsonString());
        }

        return text;
    }

    [GeneratedRegex("""\{\s*"\$ref"\s*:\s*"(?<target>[^"]+)"\s*\}""")]
    private static partial Regex ReferencePattern();
}
