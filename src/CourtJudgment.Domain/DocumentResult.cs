namespace CourtJudgment.Domain;

/// <summary>
/// The output of running an extractor against one PDF.
///
/// WHY IReadOnlyList instead of List?
///   We want callers to iterate, not append. Returning an interface
///   (not a concrete List) lets us swap the backing collection later
///   without breaking callers.
///
/// SchemaId ties this result back to the JSON schema that was used
/// (e.g. "fl180"), so downstream stages know what rules/mappings apply.
/// </summary>
public record DocumentResult(
    string SchemaId,
    string SourceFileName,
    IReadOnlyList<ExtractedField> Fields,
    bool HasAcroForm,
    DateTimeOffset ExtractedAt
)
{
    /// <summary>Convenience: look up a field by its logical name.</summary>
    public ExtractedField? GetField(string name) =>
        Fields.FirstOrDefault(f => string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase));
}
