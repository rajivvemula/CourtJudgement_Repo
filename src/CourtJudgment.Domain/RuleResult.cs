namespace CourtJudgment.Domain;

/// <summary>
/// Severity levels match court workflow priority:
///   Error   = block submission (e.g. missing case number)
///   Warning = flag for clerk review (e.g. confidence below threshold)
///   Info    = purely informational note
/// </summary>
public enum RuleSeverity { Info, Warning, Error }

/// <summary>
/// The result of running one declarative rule against a DocumentResult.
///
/// Each rule in config/rules/*.json maps to exactly one RuleResult.
/// The rule engine collects them all and returns RuleResult[].
/// </summary>
/// <param name="RuleId">Matches the "id" field in the JSON rule definition.</param>
/// <param name="Passed">true = rule satisfied, false = violation detected.</param>
/// <param name="Severity">How serious a failure is.</param>
/// <param name="Message">Human-readable message shown in the Blazor exceptions panel.</param>
/// <param name="FieldName">Which field triggered this result (null for cross-field rules).</param>
public record RuleResult(
    string RuleId,
    bool Passed,
    RuleSeverity Severity,
    string Message,
    string? FieldName = null
);
