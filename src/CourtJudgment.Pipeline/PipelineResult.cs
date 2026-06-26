using CourtJudgment.Domain;

namespace CourtJudgment.Pipeline;

/// <summary>
/// Everything the pipeline produced from one FL-180 run.
/// Callers (CLI, Blazor) receive this and decide what to do with it.
/// </summary>
public record PipelineResult(
    DocumentResult ExtractionResult,
    IReadOnlyList<RuleResult> RuleResults,
    D290Document D290,
    string OutputJsonPath         // path to the structured JSON written by the "Load" step
);
