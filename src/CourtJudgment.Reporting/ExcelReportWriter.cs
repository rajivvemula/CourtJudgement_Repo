using ClosedXML.Excel;
using CourtJudgment.Domain;
using Microsoft.Extensions.Logging;

namespace CourtJudgment.Reporting;

/// <summary>
/// Produces a two-sheet Excel report from a pipeline run.
///
/// Sheet 1 "Fields":
///   One row per extracted field — Name | Value | Confidence | Rule Status
///   Rows with confidence below 0.75 are highlighted yellow.
///   Rows with rule errors are highlighted red.
///
/// Sheet 2 "Exceptions":
///   One row per failed rule — Rule ID | Severity | Field | Message
///
/// WHY ClosedXML?
///   It's MIT-licensed and produces xlsx files without requiring Excel.
///   No COM interop, no Office dependency.
/// </summary>
public sealed class ExcelReportWriter
{
    private readonly ILogger<ExcelReportWriter> _logger;

    public ExcelReportWriter(ILogger<ExcelReportWriter> logger)
    {
        _logger = logger;
    }

    public byte[] Generate(DocumentResult extraction, IReadOnlyList<RuleResult> ruleResults)
    {
        using var wb = new XLWorkbook();

        WriteFieldsSheet(wb, extraction, ruleResults);
        WriteExceptionsSheet(wb, ruleResults);

        using var ms = new MemoryStream();
        wb.SaveAs(ms);

        _logger.LogInformation(
            "Excel report generated: {Fields} fields, {Exceptions} exceptions.",
            extraction.Fields.Count,
            ruleResults.Count(r => !r.Passed));

        return ms.ToArray();
    }

    private static void WriteFieldsSheet(
        XLWorkbook wb,
        DocumentResult extraction,
        IReadOnlyList<RuleResult> ruleResults)
    {
        var ws = wb.Worksheets.Add("Fields");

        // Header row
        var headers = new[] { "Field Name", "Value", "Confidence", "Source Page", "Rule Status" };
        for (int i = 0; i < headers.Length; i++)
        {
            ws.Cell(1, i + 1).Value = headers[i];
            ws.Cell(1, i + 1).Style.Font.Bold = true;
            ws.Cell(1, i + 1).Style.Fill.BackgroundColor = XLColor.LightGray;
        }

        // Build lookup: field → any failed rule
        var failedRuleByField = ruleResults
            .Where(r => !r.Passed && r.FieldName != null)
            .GroupBy(r => r.FieldName!)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        int row = 2;
        foreach (var field in extraction.Fields)
        {
            ws.Cell(row, 1).Value = field.Name;
            ws.Cell(row, 2).Value = field.Value;
            ws.Cell(row, 3).Value = field.Confidence.ToString("P0");
            ws.Cell(row, 4).Value = field.SourcePage;

            bool hasFailed = failedRuleByField.TryGetValue(field.Name, out var failedRule);
            ws.Cell(row, 5).Value = hasFailed ? $"FAIL: {failedRule!.Severity}" : "PASS";

            // Colour coding
            if (hasFailed && failedRule!.Severity == RuleSeverity.Error)
                HighlightRow(ws, row, 5, XLColor.LightPink);
            else if (field.Confidence < 0.75)
                HighlightRow(ws, row, 5, XLColor.LightYellow);

            row++;
        }

        ws.Columns().AdjustToContents();
    }

    private static void WriteExceptionsSheet(XLWorkbook wb, IReadOnlyList<RuleResult> ruleResults)
    {
        var ws = wb.Worksheets.Add("Exceptions");

        var headers = new[] { "Rule ID", "Severity", "Field", "Message", "Passed" };
        for (int i = 0; i < headers.Length; i++)
        {
            ws.Cell(1, i + 1).Value = headers[i];
            ws.Cell(1, i + 1).Style.Font.Bold = true;
            ws.Cell(1, i + 1).Style.Fill.BackgroundColor = XLColor.LightGray;
        }

        int row = 2;
        foreach (var r in ruleResults.Where(r => !r.Passed))
        {
            ws.Cell(row, 1).Value = r.RuleId;
            ws.Cell(row, 2).Value = r.Severity.ToString();
            ws.Cell(row, 3).Value = r.FieldName ?? "(cross-field)";
            ws.Cell(row, 4).Value = r.Message;
            ws.Cell(row, 5).Value = r.Passed ? "Yes" : "No";

            if (r.Severity == RuleSeverity.Error)
                ws.Row(row).Style.Fill.BackgroundColor = XLColor.LightPink;
            else if (r.Severity == RuleSeverity.Warning)
                ws.Row(row).Style.Fill.BackgroundColor = XLColor.LightYellow;

            row++;
        }

        ws.Columns().AdjustToContents();
    }

    private static void HighlightRow(IXLWorksheet ws, int row, int colCount, XLColor color)
    {
        for (int c = 1; c <= colCount; c++)
            ws.Cell(row, c).Style.Fill.BackgroundColor = color;
    }
}
