using System.Text.RegularExpressions;
using CourtJudgment.Domain;

namespace CourtJudgment.Rules;

/// <summary>
/// Pure static functions, one per supported operator.
/// Each returns true = rule PASSED, false = rule FAILED.
///
/// To add a new operator in Stage 2:
///   1. Add a method here following the same signature pattern.
///   2. Add a case in DeclarativeRuleEngine.EvaluateRule().
///   3. Drop a new rule JSON using the new operator name.
///   No other changes needed.
/// </summary>
internal static class RuleOperators
{
    /// <summary>Field must exist in the result (regardless of value).</summary>
    public static bool Required(string? value) =>
        value != null;

    /// <summary>Field must exist AND not be blank/whitespace.</summary>
    public static bool NotEmpty(string? value) =>
        !string.IsNullOrWhiteSpace(value);

    /// <summary>Field value must equal the rule's value (case-insensitive).</summary>
    public static bool Equals(string? fieldValue, string? ruleValue) =>
        string.Equals(fieldValue?.Trim(), ruleValue?.Trim(), StringComparison.OrdinalIgnoreCase);

    /// <summary>Field value must match the regex pattern in the rule's value.</summary>
    public static bool RegexMatch(string? fieldValue, string? pattern)
    {
        if (string.IsNullOrWhiteSpace(fieldValue) || string.IsNullOrWhiteSpace(pattern))
            return false;
        return Regex.IsMatch(fieldValue.Trim(), pattern, RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1));
    }

    /// <summary>
    /// The field (a date) must NOT be before the date in another field.
    /// ruleValue = the name of the "earlier" field (e.g. "MarriageDate").
    /// Returns false (fails) if fieldDate < otherFieldDate.
    /// </summary>
    public static bool DateNotBefore(string? fieldValue, string? otherFieldValue)
    {
        if (!TryParseDate(fieldValue, out var fieldDate) ||
            !TryParseDate(otherFieldValue, out var otherDate))
            return true; // can't parse → don't raise a date-order error

        return fieldDate >= otherDate;
    }

    // Dates in court forms: MM/DD/YYYY or MM-DD-YYYY or YYYY-MM-DD
    private static bool TryParseDate(string? raw, out DateTime date)
    {
        date = DateTime.MinValue;
        if (string.IsNullOrWhiteSpace(raw)) return false;

        return DateTime.TryParseExact(raw.Trim(),
            new[] { "MM/dd/yyyy", "M/d/yyyy", "MM-dd-yyyy", "yyyy-MM-dd" },
            null,
            System.Globalization.DateTimeStyles.None,
            out date);
    }
}
