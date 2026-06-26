using System.Text.Json;
using CourtJudgment.Domain;
using Microsoft.Extensions.Logging;

namespace CourtJudgment.Mapping;

/// <summary>
/// Builds a D290Document from extracted fields using the JSON mapping config.
///
/// HOW TRANSFORMS WORK:
///   "passthrough"     — copy the source field value as-is (bool values become "true"/"false")
///   "greaterThanZero" — value is "true" if the field parses as an int > 0
///
/// Adding a new transform in Stage 2: add a case to ApplyTransform(), no config change needed.
/// </summary>
public sealed class D290Mapper : ID290Mapper
{
    private readonly MappingConfig _config;
    private readonly ILogger<D290Mapper> _logger;

    public D290Mapper(MappingConfig config, ILogger<D290Mapper> logger)
    {
        _config = config;
        _logger = logger;
    }

    public D290Document Map(DocumentResult extractedData, IReadOnlyList<RuleResult> validationResults)
    {
        var sections = new List<D290Section>();

        foreach (var sectionConfig in _config.Sections)
        {
            if (!Enum.TryParse<D290SectionType>(sectionConfig.Section, true, out var sectionType))
            {
                _logger.LogWarning("Unknown section '{Section}' in mapping config — skipping.", sectionConfig.Section);
                continue;
            }

            var lines = new List<D290Line>();

            foreach (var lineConfig in sectionConfig.Lines)
            {
                var sourceField = extractedData.GetField(lineConfig.SourceField);
                var rawValue = sourceField?.Value ?? string.Empty;

                var (isChecked, displayValue) = ApplyTransform(lineConfig.Transform, rawValue, lineConfig.LineId);

                lines.Add(new D290Line(
                    LineId: lineConfig.LineId,
                    Label: lineConfig.Label,
                    IsChecked: isChecked,
                    Value: displayValue
                ));
            }

            sections.Add(new D290Section(sectionType, lines));
        }

        var caseNumber = extractedData.GetField("CaseNumber")?.Value ?? "UNKNOWN";

        _logger.LogInformation(
            "Mapped D-290 for case {CaseNumber}: {Sections} sections, {Lines} total lines.",
            caseNumber,
            sections.Count,
            sections.Sum(s => s.Lines.Count));

        return new D290Document(
            CaseNumber: caseNumber,
            GeneratedAt: DateTimeOffset.UtcNow,
            Sections: sections,
            ValidationResults: validationResults
        );
    }

    private static (bool? isChecked, string? value) ApplyTransform(
        string transform, string rawValue, string lineId)
    {
        return transform.ToLowerInvariant() switch
        {
            "passthrough" => ApplyPassthrough(rawValue),
            "greaterthanzero" => ApplyGreaterThanZero(rawValue),
            _ => (null, rawValue)
        };
    }

    private static (bool? isChecked, string? value) ApplyPassthrough(string rawValue)
    {
        // Boolean-flavored values → IsChecked; everything else → Value string
        if (string.Equals(rawValue, "true", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(rawValue, "false", StringComparison.OrdinalIgnoreCase) ||
            rawValue == "1" || rawValue == "0")
        {
            bool b = rawValue == "1" ||
                     string.Equals(rawValue, "true", StringComparison.OrdinalIgnoreCase);
            return (b, null);
        }

        return (null, rawValue);
    }

    private static (bool? isChecked, string? value) ApplyGreaterThanZero(string rawValue)
    {
        if (int.TryParse(rawValue, out int n))
            return (n > 0, null);

        return (false, null);
    }

    public static MappingConfig LoadFromFile(string path)
    {
        var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var json = File.ReadAllText(path);
        return JsonSerializer.Deserialize<MappingConfig>(json, opts)
            ?? throw new InvalidOperationException($"Failed to deserialize mapping config at {path}");
    }
}
