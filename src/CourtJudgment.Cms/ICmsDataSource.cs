namespace CourtJudgment.Cms;

/// <summary>
/// Extension seam for Stage 2: Odyssey (Tyler Technologies) case management integration.
///
/// STAGE 2 STATUS: Access pending — no DB credentials yet.
///
/// In Stage 2, implement this interface against the Odyssey REST API or direct
/// SQL connection (using whatever access the client grants).
/// Register the real implementation in DI alongside the extractors.
///
/// For Stage 1 POC, only StubCmsDataSource is registered — no real DB calls.
/// </summary>
public interface ICmsDataSource
{
    /// <summary>Date the respondent filed their response; may come from CMS, not the PDF.</summary>
    Task<string?> GetResponseDateAsync(string caseNumber, CancellationToken ct = default);

    /// <summary>Date the respondent was served; validates against what's on the FL-180.</summary>
    Task<string?> GetProofOfServiceDateAsync(string caseNumber, CancellationToken ct = default);

    /// <summary>Whether a fee waiver is on file in the CMS (cross-reference with PDF flag).</summary>
    Task<bool> GetFeeWaiverOnFileAsync(string caseNumber, CancellationToken ct = default);
}
