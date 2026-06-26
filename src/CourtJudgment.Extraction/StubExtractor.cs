using System.Text.Json;
using CourtJudgment.Domain;
using Microsoft.Extensions.Logging;

namespace CourtJudgment.Extraction;

/// <summary>
/// Returns pre-baked field values from a JSON fixture file.
///
/// WHY a stub extractor?
///   - Lets the pipeline run end-to-end without a real PDF or Azure account.
///   - xUnit tests use the stub so they run in CI with zero external dependencies.
///   - Stage 2 will swap it for AzureDocIntelligenceExtractor via config — no code change.
///
/// Fixture format (samples/fl180-stub.json):
/// {
///   "fields": {
///     "CaseNumber": "24FL123456",
///     "Petitioner": "Jane Smith",
///     ...
///   }
/// }
///
/// All field values are returned with Confidence=1.0 (we trust our own fixture).
/// </summary>
public sealed class StubExtractor : IDocumentExtractor
{
    private readonly ILogger<StubExtractor> _logger;
    private readonly string _fixtureDirectory;

    // The fixture file is looked up as: {fixtureDirectory}/{schema.SchemaId}-stub.json
    public StubExtractor(ILogger<StubExtractor> logger, string fixtureDirectory)
    {
        _logger = logger;
        _fixtureDirectory = fixtureDirectory;
    }

    public Task<DocumentResult> ExtractAsync(Stream pdf, DocumentSchema schema, CancellationToken ct = default)
    {
        var fixturePath = Path.Combine(_fixtureDirectory, $"{schema.SchemaId}-stub.json");

        if (!File.Exists(fixturePath))
            throw new FileNotFoundException(
                $"Stub fixture not found: {fixturePath}. " +
                $"Create it with field values for schema '{schema.SchemaId}'.");

        var json = File.ReadAllText(fixturePath);
        var doc = JsonDocument.Parse(json);

        var fields = new List<ExtractedField>();

        if (doc.RootElement.TryGetProperty("fields", out var fieldsEl))
        {
            foreach (var prop in fieldsEl.EnumerateObject())
            {
                // Only load fields that are declared in the schema (no unknown fields slip through)
                var fieldSchema = schema.Fields.FirstOrDefault(
                    f => string.Equals(f.Name, prop.Name, StringComparison.OrdinalIgnoreCase));

                if (fieldSchema == null)
                {
                    _logger.LogDebug("Stub field '{Name}' not in schema — skipping.", prop.Name);
                    continue;
                }

                fields.Add(new ExtractedField(
                    Name: prop.Name,
                    Value: prop.Value.GetString() ?? string.Empty,
                    Confidence: 1.0,   // stub data is authoritative
                    SourcePage: 1
                ));
            }
        }

        _logger.LogInformation(
            "StubExtractor loaded {Count} fields from fixture '{Path}'.", fields.Count, fixturePath);

        var result = new DocumentResult(
            SchemaId: schema.SchemaId,
            SourceFileName: "stub",
            Fields: fields,
            HasAcroForm: false,
            ExtractedAt: DateTimeOffset.UtcNow
        );

        return Task.FromResult(result);
    }
}
