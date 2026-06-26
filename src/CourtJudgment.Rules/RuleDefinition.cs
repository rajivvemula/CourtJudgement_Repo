namespace CourtJudgment.Rules;

/// <summary>
/// The in-memory representation of one rule loaded from config/rules/*.json.
///
/// CONCEPT — why store rules as data, not code?
///   If rules were written as C# if-statements, adding a new rule = modify code + recompile.
///   As JSON-driven data, a new rule = drop a JSON file. The engine handles it automatically.
///
/// The "operator" string maps to a handler in RuleOperators.cs.
/// Adding a new operator in Stage 2 = add one method to that file, no schema changes.
/// </summary>
public record RuleDefinition(
    string Id,          // e.g. "RULE-001"
    string Field,       // logical field name from the schema, e.g. "CaseNumber"
    string Operator,    // "required" | "notEmpty" | "equals" | "regexMatch" | "dateBefore" | "crossField"
    string? Value,      // operator-dependent comparison value, null for "required"/"notEmpty"
    string Severity,    // "Error" | "Warning" | "Info"
    string Message      // human-readable failure message shown in the UI
);
