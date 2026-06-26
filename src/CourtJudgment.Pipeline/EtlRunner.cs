using System.Text.Json;
using CourtJudgment.Domain;
using CourtJudgment.Extraction;
using CourtJudgment.Mapping;
using CourtJudgment.Rules;
using Microsoft.Extensions.Logging;

namespace CourtJudgment.Pipeline;

/// <summary>
/// Orchestrates the four ETL stages:
///   Extract → Validate → Map → Load (write JSON to disk)
///
/// DESIGN PRINCIPLES:
///   • Fully driven by config objects — no hard-coded field names here.
///   • Each stage is timed and logged independently via ILogger.
///   • The runner itself has no knowledge of PDF internals, rules logic,
///     or mapping transforms. Those are encapsulated in the injected services.
///   • CancellationToken threads through every async call so the Blazor UI
///     can cancel a long-running operation if the user navigates away.
/// </summary>
public sealed class EtlRunner
{
    private readonly IDocumentExtractor _extractor;
    private readonly IRuleEngine _ruleEngine;
    private readonly ID290Mapper _mapper;
    private readonly ILogger<EtlRunner> _logger;
    private readonly string _outputDirectory;

    public EtlRunner(
        IDocumentExtractor extractor,
        IRuleEngine ruleEngine,
        ID290Mapper mapper,
        ILogger<EtlRunner> logger,
        string outputDirectory)
    {
        _extractor = extractor;
        _ruleEngine = ruleEngine;
        _mapper = mapper;
        _logger = logger;
        _outputDirectory = outputDirectory;
    }

    public async Task<PipelineResult> RunAsync(
        Stream pdfStream,
        DocumentSchema schema,
        string sourceFileName,
        CancellationToken ct = default)
    {
        _logger.LogInformation(
            "=== ETL Pipeline START | Schema={Schema} | File={File} ===",
            schema.SchemaId, sourceFileName);

        // ── Stage 1: Extract ──────────────────────────────────────────────
        _logger.LogInformation("[1/4] Extract");
        var extractionResult = await _extractor.ExtractAsync(pdfStream, schema, ct);
        _logger.LogInformation(
            "[1/4] Extracted {Count} fields (HasAcroForm={HasAcroForm})",
            extractionResult.Fields.Count, extractionResult.HasAcroForm);

        // ── Stage 2: Validate ─────────────────────────────────────────────
        _logger.LogInformation("[2/4] Validate");
        var ruleResults = _ruleEngine.Evaluate(extractionResult);
        int failures = ruleResults.Count(r => !r.Passed);
        _logger.LogInformation("[2/4] {Total} rules run, {Fail} failures.", ruleResults.Count, failures);

        // ── Stage 3: Map ──────────────────────────────────────────────────
        _logger.LogInformation("[3/4] Map → D-290");
        var d290 = _mapper.Map(extractionResult, ruleResults);
        _logger.LogInformation("[3/4] D-290 built: {Sections} sections.", d290.Sections.Count);

        // ── Stage 4: Load (write structured JSON) ────────────────────────
        _logger.LogInformation("[4/4] Load → JSON");
        Directory.CreateDirectory(_outputDirectory);

        var safeName = Path.GetFileNameWithoutExtension(sourceFileName);
        var timestamp = DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmss");
        var jsonPath = Path.Combine(_outputDirectory, $"{safeName}_{timestamp}.json");

        var payload = new
        {
            SchemaId = schema.SchemaId,
            SourceFile = sourceFileName,
            ExtractedAt = extractionResult.ExtractedAt,
            Fields = extractionResult.Fields,
            RuleResults = ruleResults,
            D290 = d290
        };

        var jsonOpts = new JsonSerializerOptions { WriteIndented = true };
        await File.WriteAllTextAsync(jsonPath, JsonSerializer.Serialize(payload, jsonOpts), ct);

        _logger.LogInformation("[4/4] JSON written to {Path}", jsonPath);
        _logger.LogInformation("=== ETL Pipeline COMPLETE ===");

        return new PipelineResult(
            ExtractionResult: extractionResult,
            RuleResults: ruleResults,
            D290: d290,
            OutputJsonPath: jsonPath
        );
    }
}
