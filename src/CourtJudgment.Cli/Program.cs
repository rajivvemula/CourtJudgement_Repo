using System.Text.Json;
using CourtJudgment.Cms;
using CourtJudgment.Extraction;
using CourtJudgment.Mapping;
using CourtJudgment.Pipeline;
using CourtJudgment.PdfForms;
using CourtJudgment.PdfForms.Interfaces;
using CourtJudgment.Reporting;
using CourtJudgment.Rules;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

// ─────────────────────────────────────────────────────────────────
// CourtJudgment CLI
// Usage:
//   dotnet run -- --inspect          Run Step-0 inspector on both PDFs
//   dotnet run -- --run              Run full pipeline on FL-180.pdf (stub mode)
//   dotnet run -- (no args)          Run both: inspect then pipeline
// ─────────────────────────────────────────────────────────────────

var baseDir  = AppContext.BaseDirectory;
var repoRoot = FindRepoRoot(baseDir);

var configDir   = Path.Combine(repoRoot, "config");
var samplesDir  = Path.Combine(repoRoot, "samples");
var outputDir   = Path.Combine(repoRoot, "output");
var schemaPath  = Path.Combine(configDir, "schemas", "fl180.json");
var mappingPath = Path.Combine(configDir, "mappings", "d290-mapping.json");
var rulesDir    = Path.Combine(configDir, "rules");
// Scan samples/ for any FL-180 PDF (handles different naming conventions)
var fl180Path = FindSamplePdf(samplesDir, "FL-180") ?? Path.Combine(samplesDir, "FL-180.pdf");
var d290Path  = FindSamplePdf(samplesDir, "D-290")  ?? Path.Combine(samplesDir, "D-290.pdf");

bool runInspect  = args.Length == 0 || args.Contains("--inspect");
bool runPipeline = args.Length == 0 || args.Contains("--run");

// ── DI Container ─────────────────────────────────────────────────
var host = Host.CreateDefaultBuilder(args)
    .ConfigureLogging(log =>
    {
        log.ClearProviders();
        log.AddConsole();
        log.SetMinimumLevel(LogLevel.Information);
    })
    .ConfigureServices(services =>
    {
        services.AddPdfForms();
        services.AddAcroFormExtractor();   // reads real AcroForm field values from PDF
        services.AddRuleEngine(rulesDir);
        services.AddD290Mapper(mappingPath);
        services.AddStubCms();
        services.AddReporting();
        services.AddEtlRunner(outputDir);
    })
    .Build();

var logger = host.Services.GetRequiredService<ILogger<Program>>();
logger.LogInformation("CourtJudgment CLI started. RepoRoot={Root}", repoRoot);

if (runInspect)  await RunInspectorAsync(host.Services, fl180Path, d290Path, outputDir);
if (runPipeline) await RunPipelineAsync(host.Services, schemaPath, fl180Path, outputDir, d290Path, logger);

logger.LogInformation("Done.");

// ── Step 0: Inspector ────────────────────────────────────────────
static async Task RunInspectorAsync(IServiceProvider sp, string fl180Path, string d290Path, string outputDir)
{
    Console.WriteLine("\n═══════ STEP 0: PDF AcroForm Inspector ═══════");
    var reader = sp.GetRequiredService<IPdfFormReader>();

    foreach (var (label, path) in new[] { ("FL-180", fl180Path), ("D-290", d290Path) })
    {
        Console.WriteLine($"\n── {label}: {path}");

        if (!File.Exists(path))
        {
            Console.WriteLine("   [NOT FOUND] Place the PDF in samples/ and re-run.");
            continue;
        }

        using var stream = File.OpenRead(path);
        var fields = reader.ReadAllFields(stream);

        if (fields.Count == 0)
        {
            Console.WriteLine("   [No AcroForm fields — document is scanned/flat]");
            continue;
        }

        Console.WriteLine($"   {fields.Count} AcroForm fields found:");
        Console.WriteLine($"   {"Field Name",-40} {"Type",-12} {"Value",-20} Export Values");
        Console.WriteLine($"   {new string('-', 90)}");

        foreach (var f in fields)
        {
            var exports = f.ExportValues != null ? string.Join("|", f.ExportValues) : "";
            Console.WriteLine($"   {f.FieldName,-40} {f.FieldType,-12} {(f.CurrentValue ?? ""),-20} {exports}");
        }

        var jsonPath = Path.Combine(outputDir, $"{label.Replace("-", "")}_fields.json");
        var opts = new JsonSerializerOptions { WriteIndented = true };
        await File.WriteAllTextAsync(jsonPath, JsonSerializer.Serialize(fields, opts));
        Console.WriteLine($"\n   Dumped JSON → {jsonPath}");
    }
}

// ── Full Pipeline ─────────────────────────────────────────────────
static async Task RunPipelineAsync(
    IServiceProvider sp,
    string schemaPath,
    string fl180Path,
    string outputDir,
    string d290TemplatePath,
    ILogger logger)
{
    Console.WriteLine("\n═══════ FULL PIPELINE (AcroForm Extractor) ═══════");

    var schemaJson = await File.ReadAllTextAsync(schemaPath);
    var schemaOpts = new JsonSerializerOptions
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };
    var schema = JsonSerializer.Deserialize<CourtJudgment.Domain.DocumentSchema>(schemaJson, schemaOpts)
        ?? throw new InvalidOperationException("Could not load FL-180 schema.");

    logger.LogInformation("Schema '{Id}' loaded: {Count} fields.", schema.SchemaId, schema.Fields.Count);

    var runner = sp.GetRequiredService<EtlRunner>();
    var sourceFileName = Path.GetFileName(fl180Path);
    if (!File.Exists(fl180Path))
        throw new FileNotFoundException($"FL-180 not found in samples/: {fl180Path}");
    using var fl180Stream = File.OpenRead(fl180Path);
    var result = await runner.RunAsync(fl180Stream, schema, sourceFileName);

    // ── Print D-290 to console ──
    Console.WriteLine($"\n── D-290  Case: {result.D290.CaseNumber}  Generated: {result.D290.GeneratedAt:u}");
    Console.WriteLine($"   Errors: {(result.D290.HasErrors ? "YES ← manual review required" : "NONE")}");

    foreach (var section in result.D290.Sections)
    {
        Console.WriteLine($"\n  [{section.SectionType}]");
        foreach (var line in section.Lines)
        {
            var cb = line.IsChecked.HasValue ? (line.IsChecked.Value ? "[✓]" : "[ ]") : "   ";
            Console.WriteLine($"    {cb} {line.Label}{(line.Value != null ? $": {line.Value}" : "")}");
        }
    }

    // ── Rule results ──
    Console.WriteLine("\n  Rules:");
    foreach (var r in result.RuleResults)
        Console.WriteLine($"    {(r.Passed ? "✓" : "✗")} [{r.Severity,-8}] {r.RuleId}: {r.Message}");

    // ── Excel report ──
    Directory.CreateDirectory(outputDir);
    var excel = sp.GetRequiredService<ExcelReportWriter>();
    var excelBytes = excel.Generate(result.ExtractionResult, result.RuleResults);
    var excelPath = Path.Combine(outputDir, $"report_{DateTimeOffset.UtcNow:yyyyMMddHHmmss}.xlsx");
    await File.WriteAllBytesAsync(excelPath, excelBytes);
    Console.WriteLine($"\n  Excel  → {excelPath}");

    // ── D-290 PDF (filled if template has AcroForm, otherwise original copy) ──
    if (File.Exists(d290TemplatePath))
    {
        var gen = sp.GetRequiredService<ID290Generator>();
        var pdfBytes = gen.Generate(d290TemplatePath, result.D290);
        var pdfPath = Path.Combine(outputDir, $"D290_output_{DateTimeOffset.UtcNow:yyyyMMddHHmmss}.pdf");
        await File.WriteAllBytesAsync(pdfPath, pdfBytes);
        Console.WriteLine($"  D-290  → {pdfPath}");
        Console.WriteLine($"         (See log above — 'WARNING' means template has no fillable fields yet)");
    }
    else
    {
        Console.WriteLine($"  [D-290.pdf not found in samples/ — place it there to enable this output]");
    }

    Console.WriteLine($"  JSON   → {result.OutputJsonPath}");
}

static string FindRepoRoot(string startPath)
{
    var dir = new DirectoryInfo(startPath);
    while (dir != null)
    {
        if (Directory.Exists(Path.Combine(dir.FullName, "config")))
            return dir.FullName;
        dir = dir.Parent;
    }
    return startPath;
}

// Finds the first PDF in samplesDir whose filename contains the keyword (case-insensitive).
// Handles naming like "FL-180.pdf", "FL-180 Judgment (Family Law).pdf", "D-290.pdf", etc.
static string? FindSamplePdf(string samplesDir, string keyword)
{
    if (!Directory.Exists(samplesDir)) return null;
    return Directory.GetFiles(samplesDir, "*.pdf")
        .FirstOrDefault(f => Path.GetFileName(f).Contains(keyword, StringComparison.OrdinalIgnoreCase));
}
