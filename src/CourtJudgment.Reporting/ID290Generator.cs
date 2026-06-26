using CourtJudgment.Domain;

namespace CourtJudgment.Reporting;

/// <summary>
/// Produces a filled D-290 PDF from a D290Document.
///
/// WHY an interface?
///   The default implementation fills an AcroForm PDF template (Stage 1).
///   Stage 2 could add a LayoutRenderGenerator that uses a print library
///   to produce the D-290 from scratch (no template dependency).
///   Both plug in via DI — callers never change.
/// </summary>
public interface ID290Generator
{
    /// <summary>
    /// Fill the D-290 PDF template with values from the document.
    /// </summary>
    /// <param name="d290TemplatePath">Path to the blank D-290 PDF.</param>
    /// <param name="document">The assembled D-290 data.</param>
    /// <param name="flatten">Flatten (lock) the form after filling.</param>
    /// <returns>Filled PDF as bytes, ready to write to disk or stream to the browser.</returns>
    byte[] Generate(string d290TemplatePath, D290Document document, bool flatten = false);
}
