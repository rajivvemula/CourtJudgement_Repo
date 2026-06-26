namespace CourtJudgment.PdfForms.Interfaces;

/// <summary>
/// Fills an existing PDF's AcroForm fields and produces a new PDF byte array.
///
/// Design notes:
///   - We NEVER mutate the source PDF stream. Output is always a new byte[].
///   - flatten=true "bakes" the form values into static content so the
///     filled form cannot be edited. Courts often require this.
///   - Checkbox values are resolved by looking up the field's actual
///     on-state export value (e.g. "Yes", "On", "1") — NOT assuming "true".
///     The Step-0 inspector reveals these export values per form.
/// </summary>
public interface IPdfFormWriter
{
    /// <summary>
    /// Fill text fields and checkboxes in a PDF template.
    /// </summary>
    /// <param name="templateStream">The blank D-290 PDF template (not modified).</param>
    /// <param name="fieldValues">
    ///   Dictionary of fieldName → value.
    ///   For text fields: the string to write.
    ///   For checkboxes: "true"/"false" — the writer resolves the actual export value.
    /// </param>
    /// <param name="flatten">If true, lock the form fields after filling.</param>
    /// <returns>The filled PDF as a byte array ready to write to disk or stream.</returns>
    byte[] FillForm(Stream templateStream, IDictionary<string, string> fieldValues, bool flatten = false);
}
