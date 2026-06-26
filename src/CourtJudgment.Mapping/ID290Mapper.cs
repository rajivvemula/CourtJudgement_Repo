using CourtJudgment.Domain;

namespace CourtJudgment.Mapping;

/// <summary>
/// Transforms a DocumentResult into a D290Document using the mapping config.
/// </summary>
public interface ID290Mapper
{
    D290Document Map(DocumentResult extractedData, IReadOnlyList<RuleResult> validationResults);
}
