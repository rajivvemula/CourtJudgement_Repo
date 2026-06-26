using CourtJudgment.Domain;
using CourtJudgment.PdfForms.Interfaces;
using Microsoft.Extensions.Logging;

namespace CourtJudgment.Reporting;

/// <summary>
/// Fills the blank D-290 PDF AcroForm using values from a D290Document.
///
/// REQUIRES a fillable (AcroForm) D-290 template.
/// If the template is a scanned/flat PDF (no AcroForm fields), this returns
/// the original PDF unchanged and logs a clear warning — it does NOT crash.
///
/// HOW TO GET A FILLABLE D-290 TEMPLATE:
///   Request the official fillable PDF from the San Diego Superior Court clerk's
///   office or download it from courts.ca.gov if a digital form is available.
///   Run '--inspect' on it to confirm it has AcroForm fields before using.
/// </summary>
public sealed class AcroFormD290Generator : ID290Generator
{
    private readonly IPdfFormReader _reader;
    private readonly IPdfFormWriter _writer;
    private readonly ILogger<AcroFormD290Generator> _logger;

    public AcroFormD290Generator(
        IPdfFormReader reader,
        IPdfFormWriter writer,
        ILogger<AcroFormD290Generator> logger)
    {
        _reader = reader;
        _writer = writer;
        _logger = logger;
    }

    public byte[] Generate(string d290TemplatePath, D290Document document, bool flatten = false)
    {
        if (!File.Exists(d290TemplatePath))
            throw new FileNotFoundException($"D-290 template not found: {d290TemplatePath}");

        // Check whether the template actually has fillable form fields before attempting to write
        using var checkStream = File.OpenRead(d290TemplatePath);
        if (!_reader.HasAcroForm(checkStream))
        {
            _logger.LogWarning(
                "D-290 template '{Path}' is a scanned/flat PDF with no AcroForm fields. " +
                "PDF form-fill skipped. The data has been saved to JSON and Excel. " +
                "To enable PDF form-fill: obtain a fillable D-290 template from the court " +
                "and replace the file in samples/.",
                d290TemplatePath);

            // Return the original template bytes unchanged so the caller can still save a PDF
            using var originalStream = File.OpenRead(d290TemplatePath);
            using var ms = new MemoryStream();
            originalStream.CopyTo(ms);
            return ms.ToArray();
        }

        // Build field-value dictionary from D290 sections + lines
        var fieldValues = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var section in document.Sections)
        {
            foreach (var line in section.Lines)
            {
                if (line.IsChecked.HasValue)
                    fieldValues[line.LineId] = line.IsChecked.Value ? "true" : "false";
                else if (!string.IsNullOrWhiteSpace(line.Value))
                    fieldValues[line.LineId] = line.Value;
            }
        }

        if (!string.IsNullOrWhiteSpace(document.CaseNumber))
            fieldValues["case_number"] = document.CaseNumber;

        _logger.LogInformation(
            "Filling D-290 AcroForm template with {Count} field values (flatten={F}).",
            fieldValues.Count, flatten);

        using var templateStream = File.OpenRead(d290TemplatePath);
        return _writer.FillForm(templateStream, fieldValues, flatten);
    }
}
