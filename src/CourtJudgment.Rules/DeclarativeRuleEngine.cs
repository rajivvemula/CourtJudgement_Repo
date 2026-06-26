using CourtJudgment.Domain;
using Microsoft.Extensions.Logging;

namespace CourtJudgment.Rules;

/// <summary>
/// Runs loaded rule definitions against a DocumentResult.
///
/// HOW RULES ARE LOADED:
///   Rules are loaded by RuleLoader (a separate concern) and injected
///   as IReadOnlyList&lt;RuleDefinition&gt; into this class.
///   The engine itself knows nothing about file paths or JSON parsing —
///   it only knows how to evaluate.
///
/// WHY SEPARATE LOADER FROM ENGINE?
///   This makes unit tests trivially simple: just pass a List&lt;RuleDefinition&gt;
///   directly — no file system, no JSON, no config paths needed.
/// </summary>
public sealed class DeclarativeRuleEngine : IRuleEngine
{
    private readonly IReadOnlyList<RuleDefinition> _rules;
    private readonly ILogger<DeclarativeRuleEngine> _logger;

    public DeclarativeRuleEngine(
        IReadOnlyList<RuleDefinition> rules,
        ILogger<DeclarativeRuleEngine> logger)
    {
        _rules = rules;
        _logger = logger;
    }

    public IReadOnlyList<RuleResult> Evaluate(DocumentResult document)
    {
        var results = new List<RuleResult>(_rules.Count);

        foreach (var rule in _rules)
        {
            var result = EvaluateRule(rule, document);
            results.Add(result);

            if (!result.Passed)
            {
                _logger.LogWarning(
                    "Rule {Id} FAILED [{Severity}] on field '{Field}': {Message}",
                    rule.Id, rule.Severity, rule.Field, rule.Message);
            }
        }

        _logger.LogInformation(
            "Rule evaluation: {Total} rules, {Failures} failures.",
            _rules.Count, results.Count(r => !r.Passed));

        return results;
    }

    private static RuleResult EvaluateRule(RuleDefinition rule, DocumentResult doc)
    {
        var severity = Enum.TryParse<RuleSeverity>(rule.Severity, true, out var sev)
            ? sev
            : RuleSeverity.Warning;

        // Get the primary field value
        var fieldValue = doc.GetField(rule.Field)?.Value;

        bool passed;

        switch (rule.Operator.ToLowerInvariant())
        {
            case "required":
                passed = RuleOperators.Required(fieldValue);
                break;

            case "notempty":
                passed = RuleOperators.NotEmpty(fieldValue);
                break;

            case "equals":
                passed = RuleOperators.Equals(fieldValue, rule.Value);
                break;

            case "regexmatch":
                passed = RuleOperators.RegexMatch(fieldValue, rule.Value);
                break;

            case "datebefore":
                // rule.Value is the name of the "earlier" reference field
                var refFieldValue = doc.GetField(rule.Value ?? string.Empty)?.Value;
                // "dateBefore" in our rules means: field must NOT be before the reference
                // e.g. SeparationDate dateBefore MarriageDate → SeparationDate must be ≥ MarriageDate
                passed = RuleOperators.DateNotBefore(fieldValue, refFieldValue);
                break;

            case "crossfield":
                // Cross-field rules are complex expressions evaluated in a dedicated method
                passed = EvaluateCrossField(rule.Value, doc);
                break;

            default:
                // Unknown operator → log and treat as passed so we don't block unknowingly
                passed = true;
                break;
        }

        return new RuleResult(
            RuleId: rule.Id,
            Passed: passed,
            Severity: severity,
            Message: rule.Message,
            FieldName: rule.Field
        );
    }

    /// <summary>
    /// Evaluates the one cross-field rule defined in the config:
    ///   "NumberOfChildren > 0 => ChildSupportFlag == true"
    ///
    /// DESIGN NOTE:
    ///   For Stage 2, replace this with a proper expression evaluator
    ///   (e.g. NCalc, DynamicExpresso, or a custom mini-parser).
    ///   For the POC, we parse the specific pattern used in our config.
    /// </summary>
    private static bool EvaluateCrossField(string? expression, DocumentResult doc)
    {
        if (string.IsNullOrWhiteSpace(expression)) return true;

        // Pattern: "{fieldA} {op} {val} => {fieldB} {op2} {val2}"
        // For now: hardcoded to handle "NumberOfChildren > 0 => ChildSupportFlag == true"
        var parts = expression.Split("=>", 2, StringSplitOptions.TrimEntries);
        if (parts.Length != 2) return true;

        // Evaluate the antecedent (left side of =>)
        bool antecedent = EvaluateSimpleCondition(parts[0], doc);
        if (!antecedent) return true;  // implication: false => anything = true

        // Evaluate the consequent (right side of =>)
        return EvaluateSimpleCondition(parts[1], doc);
    }

    private static bool EvaluateSimpleCondition(string condition, DocumentResult doc)
    {
        // Supports: "{field} > {num}", "{field} == {val}"
        condition = condition.Trim();

        if (condition.Contains(" > "))
        {
            var p = condition.Split(" > ", 2);
            var val = doc.GetField(p[0].Trim())?.Value;
            return int.TryParse(val, out int n) && int.TryParse(p[1].Trim(), out int threshold) && n > threshold;
        }

        if (condition.Contains(" == "))
        {
            var p = condition.Split(" == ", 2);
            var val = doc.GetField(p[0].Trim())?.Value;
            return string.Equals(val?.Trim(), p[1].Trim(), StringComparison.OrdinalIgnoreCase);
        }

        return true;
    }
}
