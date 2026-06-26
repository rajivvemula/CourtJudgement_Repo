namespace CourtJudgment.PdfForms.Models;

/// <summary>
/// The four widget types an AcroForm PDF can contain.
/// We need to know the type because:
///   - Text fields: set a string value
///   - Checkboxes:  set the "on" export value (NOT the string "true")
///   - Radio:       set the chosen export value in the group
///   - Dropdown:    set one of the listed options
/// </summary>
public enum AcroFieldType { Text, Checkbox, RadioGroup, Dropdown }

/// <summary>
/// A snapshot of one AcroForm widget as reported by the Step-0 inspector.
///
/// The inspector dumps these to JSON so you can see exactly what widget
/// names and export values the real PDF uses — before writing any mapping config.
/// </summary>
public record AcroFieldInfo(
    string FieldName,         // the key iText7 uses — must match exactly when writing
    AcroFieldType FieldType,
    string? CurrentValue,     // the value currently set in the PDF (blank = empty form)
    string[]? ExportValues,   // for checkboxes/radio: the on-state export strings
    string[]? Options,        // for dropdowns: the list of allowed option strings
    int PageNumber            // 1-based; useful for matching OCR coordinates
);
