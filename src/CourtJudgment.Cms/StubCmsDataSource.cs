using Microsoft.Extensions.Logging;

namespace CourtJudgment.Cms;

/// <summary>
/// Returns hard-coded plausible values so the pipeline can run without CMS access.
///
/// Replace with OdysseyDataSource in Stage 2 — no other code changes needed.
/// </summary>
public sealed class StubCmsDataSource : ICmsDataSource
{
    private readonly ILogger<StubCmsDataSource> _logger;

    public StubCmsDataSource(ILogger<StubCmsDataSource> logger)
    {
        _logger = logger;
    }

    public Task<string?> GetResponseDateAsync(string caseNumber, CancellationToken ct = default)
    {
        _logger.LogDebug("[STUB] GetResponseDate for case {CaseNumber}", caseNumber);
        return Task.FromResult<string?>("09/22/2023");
    }

    public Task<string?> GetProofOfServiceDateAsync(string caseNumber, CancellationToken ct = default)
    {
        _logger.LogDebug("[STUB] GetProofOfServiceDate for case {CaseNumber}", caseNumber);
        return Task.FromResult<string?>("09/01/2023");
    }

    public Task<bool> GetFeeWaiverOnFileAsync(string caseNumber, CancellationToken ct = default)
    {
        _logger.LogDebug("[STUB] GetFeeWaiverOnFile for case {CaseNumber}", caseNumber);
        return Task.FromResult(false);
    }
}
