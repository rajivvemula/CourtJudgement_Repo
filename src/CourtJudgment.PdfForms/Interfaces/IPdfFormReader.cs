using CourtJudgment.PdfForms.Models;

namespace CourtJudgment.PdfForms.Interfaces;

/// <summary>
/// Step-0 inspector: enumerate every AcroField in a PDF.
///
/// WHY does this exist as a separate interface?
///   We use it in two distinct contexts:
///     1. The CLI --inspect command (discovery/debug: "what fields does this PDF have?")
///     2. The extraction pipeline (read field values from a digital FL-180)
///   Keeping it as an interface means we can substitute a test-double in unit tests.
/// </summary>
public interface IPdfFormReader
{
    /// <summary>
    /// Returns all AcroForm fields found in the PDF stream.
    /// Returns an empty list if the PDF has no AcroForm (i.e. scanned/flat).
    /// </summary>
    IReadOnlyList<AcroFieldInfo> ReadAllFields(Stream pdfStream);

    /// <summary>
    /// Read a single named field's current value.
    /// Returns null if the field does not exist.
    /// </summary>
    string? ReadFieldValue(Stream pdfStream, string fieldName);

    /// <summary>
    /// true if the PDF has any AcroForm structure at all.
    /// Used by the extraction pipeline to decide AcroForm vs OCR branch.
    /// </summary>
    bool HasAcroForm(Stream pdfStream);
}
