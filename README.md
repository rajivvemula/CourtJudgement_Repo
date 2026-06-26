# CourtJudgment ETL Pipeline

Configuration-driven ETL that reads FL-180 Judgment (Family Law) PDFs and produces a filled D-290 Judgment Information Sheet, an Excel report, structured JSON, and a Blazor review UI.

**Jurisdiction:** Superior Court of California, County of San Diego

---

## Quick Start (zero external dependencies)

```bash
# Run the full pipeline using stub data
dotnet run --project src/CourtJudgment.Cli -- --run

# Inspect AcroForm fields in both sample PDFs
dotnet run --project src/CourtJudgment.Cli -- --inspect

# Run xUnit tests (no Azure, no PDFs needed)
dotnet test
```

Output lands in `output/`: a `.json` file, an `.xlsx` report, and (when D-290.pdf is in `samples/`) a filled `D290_filled_*.pdf`.

---

## Adding a new document type in Stage 2

This is config-only — **no code changes, no recompile.**

1. **Add a schema file** `config/schemas/fl310.json`:
   ```json
   {
     "schemaId": "fl310",
     "displayName": "FL-310 Order ...",
     "fields": [
       { "name": "CaseNumber", "acroFieldName": "case_num", ... },
       ...
     ]
   }
   ```

2. **Add rules** `config/rules/fl310-rules.json`:
   ```json
   [{ "id": "FL310-001", "field": "CaseNumber", "operator": "required", ... }]
   ```

3. **Add a mapping** `config/mappings/fl310-mapping.json`:
   ```json
   { "sourceSchemaId": "fl310", "targetForm": "D-290", "sections": [...] }
   ```

4. **Run** — the pipeline discovers all config files at startup.
   The log line `Total rules loaded: N` confirms how many were picked up.

---

## Project Structure

```
CourtJudgment.sln
├── src/
│   ├── CourtJudgment.Domain        — records: ExtractedField, DocumentResult, D290Document, RuleResult
│   ├── CourtJudgment.PdfForms      — AcroForm read (IPdfFormReader) + write (IPdfFormWriter) via iText7
│   ├── CourtJudgment.Extraction    — IDocumentExtractor: StubExtractor, AcroFormExtractor, AzureDocIntelligenceExtractor
│   ├── CourtJudgment.Rules         — IRuleEngine: JSON-driven declarative rules, RuleLoader, RuleOperators
│   ├── CourtJudgment.Mapping       — ID290Mapper: maps extracted fields → D290Document via JSON config
│   ├── CourtJudgment.Cms           — ICmsDataSource + StubCmsDataSource (Odyssey integration = Stage 2)
│   ├── CourtJudgment.Pipeline      — EtlRunner: Extract → Validate → Map → Load (JSON)
│   ├── CourtJudgment.Reporting     — ExcelReportWriter (ClosedXML) + ID290Generator / AcroFormD290Generator
│   ├── CourtJudgment.Web           — Blazor Server: upload FL-180, review fields, approve & generate D-290
│   └── CourtJudgment.Cli           — Console: --inspect (Step 0) and --run (full pipeline)
└── tests/
    └── CourtJudgment.Rules.Tests   — 13 xUnit tests for rule operators (no external deps)
```

---

## Configuration Files

| File | Purpose |
|------|---------|
| `config/schemas/fl180.json` | 12 FL-180 fields — logical name, AcroField widget name, OCR hint, required flag |
| `config/rules/d290-rules.json` | 6 declarative rules — required, notEmpty, regexMatch, dateBefore, crossField |
| `config/mappings/d290-mapping.json` | Maps extracted fields → 4 D-290 sections + transform type |
| `samples/fl180-stub.json` | Fixture data for StubExtractor (runs with no PDF or cloud account) |
| `samples/FL-180.pdf` | *(Place here)* Filled FL-180 source document |
| `samples/D-290.pdf` | *(Place here)* Blank D-290 template for form-fill |

---

## Step 0: AcroForm Inspector

Before configuring field mappings, run the inspector to learn the exact widget names in each PDF:

```bash
dotnet run --project src/CourtJudgment.Cli -- --inspect
```

This prints every AcroField (name, type, current value, export values for checkboxes) and dumps JSON to the output folder. The output tells you what to put in `acroFieldName` in the schema.

> **Important for checkboxes:** The "on" export value is NOT always `"Yes"` or `"true"`.  
> It could be `"On"`, `"1"`, `"Yes"`, or anything the form author chose.  
> The inspector reveals the real value. The writer (`ITextPdfFormWriter`) resolves it automatically.

---

## Extractor Modes

| Mode | When to use | Config |
|------|-------------|--------|
| `StubExtractor` | Local development, CI/CD, no PDF available | `services.AddStubExtractor(samplesDir)` |
| `AcroFormExtractor` | Digital FL-180 PDFs with filled AcroForm fields | `services.AddAcroFormExtractor()` |
| `AzureDocIntelligenceExtractor` | Scanned/handwritten PDFs | `services.AddAzureDocIntelligenceExtractor(...)` *(Stage 2)* |

The schema `extractionMode` field controls per-field routing:
- `AcroForm` → read the widget directly  
- `Ocr` → send to Azure  
- `OcrWithFallback` → try AcroForm first, fall back to OCR if empty

---

## Rule Operators

| Operator | Description | Example value |
|----------|-------------|---------------|
| `required` | Field must exist in result | `null` |
| `notEmpty` | Field must have a non-blank value | `null` |
| `equals` | Field value must equal this string | `"true"` |
| `regexMatch` | Field value must match regex | `"^\d{2}[A-Z]{2}\d{6}$"` |
| `dateBefore` | Field date must not be before this *field name's* date | `"MarriageDate"` |
| `crossField` | Implication expression | `"NumberOfChildren > 0 => ChildSupportFlag == true"` |

---

## Licensing Note

**iText7** (used in `CourtJudgment.PdfForms`) is **AGPL-licensed**. For internal court tooling this is acceptable. Before any commercial deployment or SaaS offering in Stage 2, purchase a commercial iText license or evaluate an alternative (e.g., Aspose.PDF, PdfSharp).

**ClosedXML** (Excel reports) is MIT-licensed.  
**PdfPig** (PDF inspection) is Apache 2.0-licensed.  
**Azure.AI.DocumentIntelligence** is MIT-licensed.

---

## Stage 2 Roadmap

- [ ] Activate `AcroFormExtractor` against real FL-180.pdf (run Step 0 first to map widget names)
- [ ] Provision Azure Document Intelligence; activate `AzureDocIntelligenceExtractor` for scanned forms
- [ ] Implement `OdysseyDataSource` once CMS access is granted (replaces `StubCmsDataSource`)
- [ ] Wire `CourtJudgment.Web` Blazor app to production hosting
- [ ] Scale to 800+ forms — batch mode in `EtlRunner`
- [ ] Replace iText7 AGPL with commercial license or MIT alternative
