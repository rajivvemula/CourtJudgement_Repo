namespace CourtJudgment.Domain;

/// <summary>
/// Represents a single field value pulled from a source PDF.
///
/// WHY a record?
///   Records are immutable value-objects. Once the extractor
///   creates an ExtractedField, nothing downstream should mutate it —
///   overrides in the Blazor UI go into a separate OverrideSet, not here.
///
/// WHY Confidence?
///   AcroForm reads are 1.0 (exact). OCR reads are 0.0–1.0 depending
///   on Azure Document Intelligence's layout model score. The Blazor UI
///   colour-codes anything below 0.75 so a clerk can review it.
/// </summary>
/// <param name="Name">Logical field name as declared in the JSON schema (e.g. "CaseNumber").</param>
/// <param name="Value">The raw string value extracted from the PDF.</param>
/// <param name="Confidence">0.0 = completely uncertain, 1.0 = exact AcroForm read.</param>
/// <param name="SourcePage">1-based page number where the value was found.</param>
public record ExtractedField(
    string Name,
    string Value,
    double Confidence,
    int SourcePage
);
