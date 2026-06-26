using CourtJudgment.PdfForms.Interfaces;
using CourtJudgment.PdfForms.Models;
using iText.Forms;
using iText.Forms.Fields;
using iText.Kernel.Pdf;
using Microsoft.Extensions.Logging;

namespace CourtJudgment.PdfForms;

/// <summary>
/// Reads AcroForm fields from a PDF using iText7 v8.
///
/// Stream handling note:
///   We read the entire stream into a byte[] before opening iText7.
///   This avoids stream-ownership conflicts (iText7 v8 may close the
///   underlying stream when the PdfDocument is disposed). Callers can
///   safely reuse or dispose their original stream after calling us.
/// </summary>
public sealed class ITextPdfFormReader : IPdfFormReader
{
    private readonly ILogger<ITextPdfFormReader> _logger;

    public ITextPdfFormReader(ILogger<ITextPdfFormReader> logger)
    {
        _logger = logger;
    }

    public bool HasAcroForm(Stream pdfStream)
    {
        var bytes = ReadBytes(pdfStream);
        using var reader = new PdfReader(new MemoryStream(bytes));
        using var doc = new PdfDocument(reader);
        var form = PdfAcroForm.GetAcroForm(doc, false);
        bool has = form?.GetAllFormFields().Count > 0;
        _logger.LogDebug("HasAcroForm: {Result}", has);
        return has;
    }

    public string? ReadFieldValue(Stream pdfStream, string fieldName)
    {
        var bytes = ReadBytes(pdfStream);
        using var reader = new PdfReader(new MemoryStream(bytes));
        using var doc = new PdfDocument(reader);
        var form = PdfAcroForm.GetAcroForm(doc, false);
        if (form == null) return null;

        var field = form.GetField(fieldName);
        return field?.GetValueAsString();
    }

    public IReadOnlyList<AcroFieldInfo> ReadAllFields(Stream pdfStream)
    {
        var bytes = ReadBytes(pdfStream);
        using var reader = new PdfReader(new MemoryStream(bytes));
        using var doc = new PdfDocument(reader);
        var form = PdfAcroForm.GetAcroForm(doc, false);

        if (form == null)
        {
            _logger.LogInformation("No AcroForm found — document is scanned or flat.");
            return Array.Empty<AcroFieldInfo>();
        }

        var results = new List<AcroFieldInfo>();

        foreach (var (name, field) in form.GetAllFormFields())
        {
            results.Add(BuildFieldInfo(name, field, doc));
        }

        _logger.LogInformation("Found {Count} AcroForm fields.", results.Count);
        return results;
    }

    private static AcroFieldInfo BuildFieldInfo(string name, PdfFormField field, PdfDocument doc)
    {
        AcroFieldType fieldType;
        string[]? exportValues = null;
        string[]? options = null;

        if (field is PdfButtonFormField btnField)
        {
            fieldType = btnField.IsRadio() ? AcroFieldType.RadioGroup : AcroFieldType.Checkbox;
            exportValues = GetOnStateNames(field);
        }
        else if (field is PdfChoiceFormField choiceField)
        {
            fieldType = AcroFieldType.Dropdown;
            options = ReadChoiceOptions(choiceField);
        }
        else
        {
            fieldType = AcroFieldType.Text;
        }

        int page = ResolvePageNumber(field, doc);

        return new AcroFieldInfo(
            FieldName: name,
            FieldType: fieldType,
            CurrentValue: field.GetValueAsString(),
            ExportValues: exportValues,
            Options: options,
            PageNumber: page
        );
    }

    private static string[] GetOnStateNames(PdfFormField field)
    {
        // Each checkbox widget stores its on-state as an appearance state key
        // under /AP/N. Everything except "Off" is an on-state.
        var states = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var widgets = field.GetWidgets();
        if (widgets == null) return Array.Empty<string>();

        foreach (var widget in widgets)
        {
            var ap = widget.GetAppearanceDictionary();
            var n = ap?.GetAsDictionary(PdfName.N);
            if (n == null) continue;

            foreach (var key in n.KeySet())
            {
                var v = key.GetValue();
                if (!string.Equals(v, "Off", StringComparison.OrdinalIgnoreCase))
                    states.Add(v);
            }
        }

        return states.ToArray();
    }

    private static string[] ReadChoiceOptions(PdfChoiceFormField field)
    {
        // In iText7 v8 GetOptions() returns a PdfArray.
        // Each element is either a PdfString or a 2-element PdfArray [exportVal, displayVal].
        var arr = field.GetOptions();
        if (arr == null) return Array.Empty<string>();

        var list = new List<string>();
        for (int i = 0; i < arr.Size(); i++)
        {
            var item = arr.Get(i);
            if (item is iText.Kernel.Pdf.PdfString s)
                list.Add(s.ToUnicodeString());
            else if (item is iText.Kernel.Pdf.PdfArray sub && sub.Size() > 1)
                list.Add(sub.GetAsString(1)?.ToUnicodeString() ?? "");
        }
        return list.ToArray();
    }

    private static int ResolvePageNumber(PdfFormField field, PdfDocument doc)
    {
        var widgets = field.GetWidgets();
        if (widgets == null || widgets.Count == 0) return 1;
        var p = widgets[0].GetPage();
        if (p == null) return 1;
        int n = doc.GetPageNumber(p);
        return n > 0 ? n : 1;
    }

    private static byte[] ReadBytes(Stream stream)
    {
        if (stream.CanSeek) stream.Position = 0;
        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        return ms.ToArray();
    }
}
