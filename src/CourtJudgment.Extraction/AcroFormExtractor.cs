using CourtJudgment.Domain;
using CourtJudgment.PdfForms.Interfaces;
using Microsoft.Extensions.Logging;

namespace CourtJudgment.Extraction;

/// <summary>
/// Reads field values directly from a digital (non-scanned) PDF's AcroForm widgets.
///
/// HOW IT WORKS:
///   The schema tells us the logical name ("CaseNumber") and the widget name
///   in the PDF ("case_number"). We call IPdfFormReader.ReadFieldValue for each field.
///   Fields with ExtractionMode=Ocr are skipped — they'll be handled by the OCR extractor.
///
/// Confidence:
///   AcroForm reads are exact — the value is digitally encoded in the PDF.
///   We return 1.0 for filled fields, 0.0 for empty/missing ones so the
///   Blazor UI can flag blanks for review.
/// </summary>
public sealed class AcroFormExtractor : IDocumentExtractor
{
    private readonly IPdfFormReader _reader;
    private readonly ILogger<AcroFormExtractor> _logger;

    public AcroFormExtractor(IPdfFormReader reader, ILogger<AcroFormExtractor> logger)
    {
        _reader = reader;
        _logger = logger;
    }

    public Task<DocumentResult> ExtractAsync(Stream pdf, DocumentSchema schema, CancellationToken ct = default)
    {
        var fields = new List<ExtractedField>();

        // Read every field value in one pass (reader copies stream internally)
        var allAcroFields = _reader.ReadAllFields(pdf);
        bool hasForm = allAcroFields.Count > 0;

        foreach (var fieldSchema in schema.Fields)
        {
            if (fieldSchema.ExtractionMode == ExtractionMode.Ocr)
            {
                _logger.LogDebug("Field '{Name}' is OCR-only — skipping AcroForm read.", fieldSchema.Name);
                continue;
            }

            if (fieldSchema.AcroFieldName == null)
            {
                _logger.LogWarning("Field '{Name}' has no AcroFieldName in schema.", fieldSchema.Name);
                continue;
            }

            // Look up the AcroField by widget name (the PDF's internal name)
            var match = allAcroFields.FirstOrDefault(
                f => string.Equals(f.FieldName, fieldSchema.AcroFieldName, StringComparison.OrdinalIgnoreCase));

            var value = match?.CurrentValue ?? string.Empty;
            double confidence = string.IsNullOrWhiteSpace(value) ? 0.0 : 1.0;

            fields.Add(new ExtractedField(
                Name: fieldSchema.Name,
                Value: value,
                Confidence: confidence,
                SourcePage: match?.PageNumber ?? 1
            ));

            _logger.LogDebug("Field '{Name}' = '{Value}' (confidence={C:P0})",
                fieldSchema.Name, value, confidence);
        }

        _logger.LogInformation(
            "AcroFormExtractor: {Total} fields, {Empty} empty/missing.",
            fields.Count, fields.Count(f => f.Confidence < 1.0));

        return Task.FromResult(new DocumentResult(
            SchemaId: schema.SchemaId,
            SourceFileName: "acroform-read",
            Fields: fields,
            HasAcroForm: hasForm,
            ExtractedAt: DateTimeOffset.UtcNow
        ));
    }
}
