using CourtJudgment.PdfForms.Interfaces;
using iText.Forms;
using iText.Forms.Fields;
using iText.Kernel.Pdf;
using Microsoft.Extensions.Logging;

namespace CourtJudgment.PdfForms;

/// <summary>
/// Fills a PDF's AcroForm fields using iText7 v8.
///
/// Checkbox strategy — the critical detail:
///   Every checkbox has two appearance states: "Off" and some on-name
///   chosen by the form author (common: "Yes", "On", "1").
///   If you hardcode "Yes" but the form uses "On", the checkbox stays blank.
///   We inspect /AP/N to find the actual on-state name before setting it.
/// </summary>
public sealed class ITextPdfFormWriter : IPdfFormWriter
{
    private readonly ILogger<ITextPdfFormWriter> _logger;

    public ITextPdfFormWriter(ILogger<ITextPdfFormWriter> logger)
    {
        _logger = logger;
    }

    public byte[] FillForm(
        Stream templateStream,
        IDictionary<string, string> fieldValues,
        bool flatten = false)
    {
        if (templateStream.CanSeek) templateStream.Position = 0;

        using var outputStream = new MemoryStream();

        using var reader = new PdfReader(templateStream);
        using var writer = new PdfWriter(outputStream);

        // StampingProperties: open an existing PDF for modification
        using var doc = new PdfDocument(reader, writer, new StampingProperties());

        var form = PdfAcroForm.GetAcroForm(doc, false)
            ?? throw new InvalidOperationException("Template PDF has no AcroForm — cannot fill.");

        int filled = 0, skipped = 0;

        foreach (var (fieldName, logicalValue) in fieldValues)
        {
            var field = form.GetField(fieldName);
            if (field == null)
            {
                _logger.LogWarning("Field '{Name}' not found in template — skipping.", fieldName);
                skipped++;
                continue;
            }

            if (field is PdfButtonFormField btn && !btn.IsRadio())
                SetCheckbox(btn, logicalValue, fieldName);
            else
                field.SetValue(logicalValue);

            filled++;
        }

        if (flatten)
            form.FlattenFields();

        _logger.LogInformation(
            "FillForm: {Filled} filled, {Skipped} skipped, flatten={F}.", filled, skipped, flatten);

        // doc.Close() (via using) flushes into outputStream
        doc.Close();
        return outputStream.ToArray();
    }

    private void SetCheckbox(PdfButtonFormField field, string logicalValue, string fieldName)
    {
        bool wantOn = logicalValue.Equals("true", StringComparison.OrdinalIgnoreCase)
                   || logicalValue == "1"
                   || logicalValue.Equals("yes", StringComparison.OrdinalIgnoreCase);

        if (!wantOn) { field.SetValue("Off"); return; }

        string onValue = FindOnStateName(field) ?? "Yes";

        if (onValue == "Yes" && !HasAppearanceState(field, "Yes"))
        {
            _logger.LogWarning(
                "Checkbox '{Name}': could not resolve on-state, defaulting to 'Yes'.", fieldName);
        }

        field.SetValue(onValue);
    }

    private static string? FindOnStateName(PdfFormField field)
    {
        var widgets = field.GetWidgets();
        if (widgets == null) return null;

        foreach (var widget in widgets)
        {
            var n = widget.GetAppearanceDictionary()?.GetAsDictionary(PdfName.N);
            if (n == null) continue;

            foreach (var key in n.KeySet())
            {
                var name = key.GetValue();
                if (!string.Equals(name, "Off", StringComparison.OrdinalIgnoreCase))
                    return name;
            }
        }
        return null;
    }

    private static bool HasAppearanceState(PdfFormField field, string stateName)
    {
        var widgets = field.GetWidgets();
        if (widgets == null) return false;

        foreach (var widget in widgets)
        {
            var n = widget.GetAppearanceDictionary()?.GetAsDictionary(PdfName.N);
            if (n == null) continue;
            if (n.ContainsKey(new PdfName(stateName))) return true;
        }
        return false;
    }
}
