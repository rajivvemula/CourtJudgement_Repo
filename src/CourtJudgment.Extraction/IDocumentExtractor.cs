using CourtJudgment.Domain;

namespace CourtJudgment.Extraction;

/// <summary>
/// The single extraction contract.
///
/// Every concrete extractor (Stub, AcroForm, Azure OCR) implements this one interface.
/// The pipeline calls IDocumentExtractor without knowing WHICH implementation it got —
/// that decision is made once at startup in the DI container, driven by appsettings.json.
///
/// WHY Task<DocumentResult>?
///   Azure Document Intelligence is a cloud call and inherently async.
///   Stub and AcroForm extractors just return Task.FromResult(…) — same interface,
///   no extra threads.
/// </summary>
public interface IDocumentExtractor
{
    Task<DocumentResult> ExtractAsync(Stream pdf, DocumentSchema schema, CancellationToken ct = default);
}
