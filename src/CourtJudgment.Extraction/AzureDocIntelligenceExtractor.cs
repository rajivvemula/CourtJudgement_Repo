using Azure;
using Azure.AI.DocumentIntelligence;
using CourtJudgment.Domain;
using Microsoft.Extensions.Logging;

namespace CourtJudgment.Extraction;

/// <summary>
/// Sends the PDF to Azure Document Intelligence and maps results back
/// to logical field names using each field's OcrHint from the schema.
///
/// PREREQUISITES (Stage 2):
///   Provision Azure Document Intelligence → add Endpoint + ApiKey to appsettings.json.
///   Register this class as IDocumentExtractor instead of StubExtractor.
///
/// SDK note (v1.0.0 GA):
///   Constructor: new AnalyzeDocumentOptions(modelId, BinaryData bytes)
///   Client method: AnalyzeDocumentAsync(WaitUntil, AnalyzeDocumentOptions, ct)
///   Property for bytes: AnalyzeDocumentOptions.BytesSource
/// </summary>
public sealed class AzureDocIntelligenceExtractor : IDocumentExtractor
{
    private readonly DocumentIntelligenceClient _client;
    private readonly ILogger<AzureDocIntelligenceExtractor> _logger;

    public AzureDocIntelligenceExtractor(
        DocumentIntelligenceClient client,
        ILogger<AzureDocIntelligenceExtractor> logger)
    {
        _client = client;
        _logger = logger;
    }

    public async Task<DocumentResult> ExtractAsync(Stream pdf, DocumentSchema schema, CancellationToken ct = default)
    {
        _logger.LogInformation("Sending PDF to Azure Document Intelligence (prebuilt-layout)...");

        if (pdf.CanSeek) pdf.Position = 0;
        var pdfBytes = await ReadBytesAsync(pdf, ct);

        // v1.0.0: AnalyzeDocumentOptions takes (modelId, bytesSource)
        var options = new AnalyzeDocumentOptions("prebuilt-layout", BinaryData.FromBytes(pdfBytes));

        var operation = await _client.AnalyzeDocumentAsync(WaitUntil.Completed, options, ct);
        var analyzeResult = operation.Value;

        var fields = new List<ExtractedField>();

        foreach (var fieldSchema in schema.Fields)
        {
            if (fieldSchema.OcrHint == null) continue;

            ExtractedField? matched = null;

            // Try key-value pairs (works well for labelled form fields like "Case No:")
            if (analyzeResult.KeyValuePairs != null)
            {
                foreach (var kv in analyzeResult.KeyValuePairs)
                {
                    var keyText = kv.Key?.Content ?? string.Empty;
                    if (keyText.Contains(fieldSchema.OcrHint, StringComparison.OrdinalIgnoreCase))
                    {
                        matched = new ExtractedField(
                            Name: fieldSchema.Name,
                            Value: kv.Value?.Content ?? string.Empty,
                            Confidence: (double)kv.Confidence,
                            SourcePage: 1);
                        break;
                    }
                }
            }

            // Fall back to structured document fields
            if (matched == null && analyzeResult.Documents != null)
            {
                foreach (var doc in analyzeResult.Documents)
                {
                    foreach (var fieldEntry in doc.Fields)
                    {
                        if (fieldEntry.Key.Contains(fieldSchema.OcrHint, StringComparison.OrdinalIgnoreCase))
                        {
                            var f = fieldEntry.Value;
                            matched = new ExtractedField(
                                Name: fieldSchema.Name,
                                Value: f.ValueString ?? f.Content ?? string.Empty,
                                Confidence: f.Confidence.HasValue ? (double)f.Confidence.Value : 0.5,
                                SourcePage: 1);
                            break;
                        }
                    }
                    if (matched != null) break;
                }
            }

            fields.Add(matched ?? new ExtractedField(fieldSchema.Name, string.Empty, 0.0, 1));
        }

        _logger.LogInformation(
            "Azure extraction: {Total} fields, {Low} below 75% confidence.",
            fields.Count, fields.Count(f => f.Confidence < 0.75));

        return new DocumentResult(
            SchemaId: schema.SchemaId,
            SourceFileName: "azure-ocr",
            Fields: fields,
            HasAcroForm: false,
            ExtractedAt: DateTimeOffset.UtcNow);
    }

    private static async Task<byte[]> ReadBytesAsync(Stream stream, CancellationToken ct)
    {
        using var ms = new MemoryStream();
        await stream.CopyToAsync(ms, ct);
        return ms.ToArray();
    }
}
