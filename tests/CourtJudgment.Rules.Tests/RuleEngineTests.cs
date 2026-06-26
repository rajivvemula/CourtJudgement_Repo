using CourtJudgment.Domain;
using CourtJudgment.Rules;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CourtJudgment.Rules.Tests;

/// <summary>
/// Tests for DeclarativeRuleEngine.
///
/// KEY DESIGN: We pass rules as a List<RuleDefinition> directly —
/// NO file system, NO JSON parsing, NO config paths needed.
/// This is why we separated RuleLoader from DeclarativeRuleEngine.
///
/// Each test follows Arrange / Act / Assert (AAA) structure.
/// </summary>
public class RuleEngineTests
{
    // ── Helpers ─────────────────────────────────────────────────

    private static DeclarativeRuleEngine BuildEngine(params RuleDefinition[] rules) =>
        new(rules, NullLogger<DeclarativeRuleEngine>.Instance);

    private static DocumentResult BuildDocument(params (string name, string value)[] fields)
    {
        var extractedFields = fields
            .Select(f => new ExtractedField(f.name, f.value, 1.0, 1))
            .ToList();

        return new DocumentResult(
            SchemaId: "fl180",
            SourceFileName: "test",
            Fields: extractedFields,
            HasAcroForm: false,
            ExtractedAt: DateTimeOffset.UtcNow
        );
    }

    // ── required operator ───────────────────────────────────────

    [Fact]
    public void Required_FieldPresent_Passes()
    {
        var engine = BuildEngine(new RuleDefinition("R01", "CaseNumber", "required", null, "Error", "Missing"));
        var doc = BuildDocument(("CaseNumber", "24FL123456"));

        var results = engine.Evaluate(doc);

        Assert.Single(results);
        Assert.True(results[0].Passed);
    }

    [Fact]
    public void Required_FieldMissing_Fails()
    {
        var engine = BuildEngine(new RuleDefinition("R01", "CaseNumber", "required", null, "Error", "Missing"));
        var doc = BuildDocument(); // no fields at all

        var results = engine.Evaluate(doc);

        Assert.False(results[0].Passed);
        Assert.Equal(RuleSeverity.Error, results[0].Severity);
    }

    // ── notEmpty operator ───────────────────────────────────────

    [Fact]
    public void NotEmpty_BlankValue_Fails()
    {
        var engine = BuildEngine(new RuleDefinition("R02", "Petitioner", "notEmpty", null, "Error", "Blank petitioner"));
        var doc = BuildDocument(("Petitioner", "   ")); // whitespace only

        var results = engine.Evaluate(doc);

        Assert.False(results[0].Passed);
    }

    [Fact]
    public void NotEmpty_NonBlankValue_Passes()
    {
        var engine = BuildEngine(new RuleDefinition("R02", "Petitioner", "notEmpty", null, "Error", "Blank petitioner"));
        var doc = BuildDocument(("Petitioner", "Jane Doe"));

        var results = engine.Evaluate(doc);

        Assert.True(results[0].Passed);
    }

    // ── regexMatch operator ─────────────────────────────────────

    [Fact]
    public void RegexMatch_ValidCaseNumber_Passes()
    {
        var engine = BuildEngine(new RuleDefinition(
            "R03", "CaseNumber", "regexMatch", @"^\d{2}[A-Z]{2}\d{6}$", "Warning", "Bad format"));
        var doc = BuildDocument(("CaseNumber", "24FL123456"));

        Assert.True(engine.Evaluate(doc)[0].Passed);
    }

    [Fact]
    public void RegexMatch_InvalidCaseNumber_Fails()
    {
        var engine = BuildEngine(new RuleDefinition(
            "R03", "CaseNumber", "regexMatch", @"^\d{2}[A-Z]{2}\d{6}$", "Warning", "Bad format"));
        var doc = BuildDocument(("CaseNumber", "BADFORMAT"));

        Assert.False(engine.Evaluate(doc)[0].Passed);
    }

    // ── dateBefore (date ordering) ──────────────────────────────

    [Fact]
    public void DateNotBefore_SeparationAfterMarriage_Passes()
    {
        // Rule: SeparationDate must not be before MarriageDate
        var engine = BuildEngine(new RuleDefinition(
            "R04", "SeparationDate", "dateBefore", "MarriageDate", "Error", "Separation before marriage"));
        var doc = BuildDocument(
            ("MarriageDate", "06/15/2010"),
            ("SeparationDate", "03/22/2023")
        );

        Assert.True(engine.Evaluate(doc)[0].Passed);
    }

    [Fact]
    public void DateNotBefore_SeparationBeforeMarriage_Fails()
    {
        var engine = BuildEngine(new RuleDefinition(
            "R04", "SeparationDate", "dateBefore", "MarriageDate", "Error", "Separation before marriage"));
        var doc = BuildDocument(
            ("MarriageDate", "06/15/2023"),
            ("SeparationDate", "01/01/2020") // earlier than marriage
        );

        Assert.False(engine.Evaluate(doc)[0].Passed);
    }

    [Fact]
    public void DateNotBefore_UnparsableDates_PassesGracefully()
    {
        // If either date is garbage, we shouldn't crash or block the user
        var engine = BuildEngine(new RuleDefinition(
            "R04", "SeparationDate", "dateBefore", "MarriageDate", "Error", "Separation before marriage"));
        var doc = BuildDocument(
            ("MarriageDate", "not-a-date"),
            ("SeparationDate", "also-not-a-date")
        );

        Assert.True(engine.Evaluate(doc)[0].Passed); // graceful: can't parse → pass
    }

    // ── crossField operator ─────────────────────────────────────

    [Fact]
    public void CrossField_ChildrenButNoSupportFlag_Fails()
    {
        var rule = new RuleDefinition(
            "R05", "ChildSupportFlag", "crossField",
            "NumberOfChildren > 0 => ChildSupportFlag == true",
            "Warning", "Children listed but child support not checked");

        var engine = BuildEngine(rule);
        var doc = BuildDocument(
            ("NumberOfChildren", "2"),
            ("ChildSupportFlag", "false")  // antecedent true, consequent false
        );

        Assert.False(engine.Evaluate(doc)[0].Passed);
    }

    [Fact]
    public void CrossField_NoChildren_SupressesConsequent()
    {
        var rule = new RuleDefinition(
            "R05", "ChildSupportFlag", "crossField",
            "NumberOfChildren > 0 => ChildSupportFlag == true",
            "Warning", "Children listed but child support not checked");

        var engine = BuildEngine(rule);
        var doc = BuildDocument(
            ("NumberOfChildren", "0"),
            ("ChildSupportFlag", "false") // antecedent false → whole implication is true
        );

        Assert.True(engine.Evaluate(doc)[0].Passed);
    }

    // ── multiple rules ───────────────────────────────────────────

    [Fact]
    public void MultipleRules_MixedResults_CorrectCounts()
    {
        var rules = new[]
        {
            new RuleDefinition("R01", "CaseNumber", "required", null, "Error", "Missing case number"),
            new RuleDefinition("R02", "Petitioner", "notEmpty", null, "Error", "Blank petitioner"),
            new RuleDefinition("R03", "CaseNumber", "regexMatch", @"^\d{2}[A-Z]{2}\d{6}$", "Warning", "Bad format"),
        };
        var engine = BuildEngine(rules);

        var doc = BuildDocument(
            ("CaseNumber", "24FL123456"),  // R01 pass, R03 pass
            ("Petitioner", "Jane Doe")     // R02 pass
        );

        var results = engine.Evaluate(doc);

        Assert.Equal(3, results.Count);
        Assert.All(results, r => Assert.True(r.Passed));
    }

    [Fact]
    public void SeverityParsedCorrectly_FromString()
    {
        var engine = BuildEngine(
            new RuleDefinition("R1", "X", "required", null, "Warning", "msg"),
            new RuleDefinition("R2", "Y", "required", null, "Error", "msg"),
            new RuleDefinition("R3", "Z", "required", null, "Info", "msg")
        );
        var doc = BuildDocument(); // all missing → all fail

        var results = engine.Evaluate(doc);

        Assert.Equal(RuleSeverity.Warning, results.First(r => r.RuleId == "R1").Severity);
        Assert.Equal(RuleSeverity.Error,   results.First(r => r.RuleId == "R2").Severity);
        Assert.Equal(RuleSeverity.Info,    results.First(r => r.RuleId == "R3").Severity);
    }
}
