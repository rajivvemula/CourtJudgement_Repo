namespace CourtJudgment.Domain;

/// <summary>
/// The four physical sections of the D-290 Judgment Information Sheet
/// as shown on the San Diego Superior Court form SDSC D-290 (New 4/18).
/// </summary>
public enum D290SectionType
{
    Children,
    OtherIssues,
    JurisdictionAndDisclosure,
    FeeWaivers
}

/// <summary>
/// One line/entry within a D-290 section.
/// A line can be a checkbox (IsChecked), a text value (Value), or both.
///
/// The "LineId" matches the key in config/mappings/d290-mapping.json,
/// so mappings are config-driven — never hard-coded here.
/// </summary>
public record D290Line(
    string LineId,
    string Label,
    bool? IsChecked,
    string? Value
);

/// <summary>
/// A grouping of related D-290 lines under one of the four section headings.
/// </summary>
public record D290Section(
    D290SectionType SectionType,
    IReadOnlyList<D290Line> Lines
);

/// <summary>
/// The fully assembled D-290 document ready for PDF form-fill or review.
/// Built by CourtJudgment.Mapping from a DocumentResult.
/// </summary>
public record D290Document(
    string CaseNumber,
    DateTimeOffset GeneratedAt,
    IReadOnlyList<D290Section> Sections,
    IReadOnlyList<RuleResult> ValidationResults
)
{
    /// <summary>true if any rule with Severity=Error failed.</summary>
    public bool HasErrors =>
        ValidationResults.Any(r => !r.Passed && r.Severity == RuleSeverity.Error);

    /// <summary>Convenience accessor — find lines across all sections by LineId.</summary>
    public D290Line? GetLine(string lineId) =>
        Sections.SelectMany(s => s.Lines)
                .FirstOrDefault(l => string.Equals(l.LineId, lineId, StringComparison.OrdinalIgnoreCase));
}
