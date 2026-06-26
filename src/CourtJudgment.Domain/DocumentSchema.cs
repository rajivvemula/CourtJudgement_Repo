namespace CourtJudgment.Domain;

/// <summary>
/// HOW EXTRACTION IS CONFIGURED
///
/// Instead of hard-coding "field name → PDF widget name" in C# code,
/// we load a DocumentSchema from a JSON file at runtime.
/// This means adding support for a new form = drop a JSON file, no recompile.
///
/// ExtractionMode decides the branch:
///   AcroForm → read PDF widget values directly via CourtJudgment.PdfForms
///   Ocr      → send the page image to Azure Document Intelligence
///   OcrWithFallback → try AcroForm first; if empty, fall back to OCR
/// </summary>
public enum ExtractionMode { AcroForm, Ocr, OcrWithFallback }

/// <summary>
/// Schema for a single extractable field — loaded from config/schemas/*.json.
/// </summary>
public record FieldSchema(
    string Name,             // logical name used throughout the pipeline, e.g. "CaseNumber"
    string? AcroFieldName,   // PDF widget name when ExtractionMode is AcroForm, e.g. "case_number"
    string? OcrHint,         // label text hint for OCR location, e.g. "Case No"
    ExtractionMode ExtractionMode,
    bool Required,
    string? Description
);

/// <summary>
/// Top-level schema for one document type — loaded from config/schemas/fl180.json etc.
/// All field names referenced in rules and mappings must appear here.
/// </summary>
public record DocumentSchema(
    string SchemaId,          // e.g. "fl180"
    string DisplayName,       // e.g. "FL-180 Judgment (Family Law)"
    IReadOnlyList<FieldSchema> Fields
);
