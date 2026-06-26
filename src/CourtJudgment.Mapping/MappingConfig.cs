namespace CourtJudgment.Mapping;

/// <summary>
/// Deserialization model for config/mappings/d290-mapping.json.
/// Each class mirrors the JSON structure exactly.
/// </summary>
public record MappingConfig(
    string SourceSchemaId,
    string TargetForm,
    IReadOnlyList<SectionMapping> Sections
);

public record SectionMapping(
    string Section,                   // matches D290SectionType enum name
    IReadOnlyList<LineMapping> Lines
);

public record LineMapping(
    string LineId,           // unique key used by the D290 form writer
    string Label,            // display text for the Blazor UI and Excel report
    string SourceField,      // logical field name from the schema
    string Transform         // "passthrough" | "greaterThanZero" | future transforms
);
