using CourtJudgment.Domain;

namespace CourtJudgment.Rules;

/// <summary>
/// Validates a DocumentResult against a set of declarative rules.
///
/// The engine is fully stateless — the same instance can run against
/// multiple documents concurrently (safe in Blazor server-side).
/// </summary>
public interface IRuleEngine
{
    /// <summary>
    /// Evaluate all loaded rules against the extracted fields.
    /// Returns one RuleResult per rule, regardless of pass/fail.
    /// Callers can filter by !Passed and Severity to build exception lists.
    /// </summary>
    IReadOnlyList<RuleResult> Evaluate(DocumentResult document);
}
