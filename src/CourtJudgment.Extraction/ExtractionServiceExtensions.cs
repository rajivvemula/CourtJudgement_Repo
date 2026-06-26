using CourtJudgment.PdfForms;
using Microsoft.Extensions.DependencyInjection;

namespace CourtJudgment.Extraction;

/// <summary>
/// DI registration for the Extraction layer.
///
/// The extractor that gets injected as IDocumentExtractor depends on
/// what the host registers. For the CLI stub mode:
///   services.AddStubExtractor(fixtureDir)
///
/// For the real AcroForm path:
///   services.AddAcroFormExtractor()
///
/// For Azure OCR (Stage 2):
///   services.AddAzureExtractor(endpoint, apiKey)
///
/// The pipeline always receives IDocumentExtractor — it never knows which.
/// </summary>
public static class ExtractionServiceExtensions
{
    public static IServiceCollection AddStubExtractor(
        this IServiceCollection services,
        string fixtureDirectory)
    {
        services.AddPdfForms(); // StubExtractor doesn't use PdfForms but pipeline might need it
        services.AddTransient<IDocumentExtractor>(sp =>
        {
            var logger = sp.GetRequiredService<Microsoft.Extensions.Logging.ILogger<StubExtractor>>();
            return new StubExtractor(logger, fixtureDirectory);
        });
        return services;
    }

    public static IServiceCollection AddAcroFormExtractor(this IServiceCollection services)
    {
        services.AddPdfForms();
        services.AddTransient<IDocumentExtractor, AcroFormExtractor>();
        return services;
    }

    // Stage 2: call this when Azure credentials are available
    public static IServiceCollection AddAzureDocIntelligenceExtractor(
        this IServiceCollection services,
        string endpoint,
        string apiKey)
    {
        services.AddSingleton(_ =>
            new Azure.AI.DocumentIntelligence.DocumentIntelligenceClient(
                new Uri(endpoint),
                new Azure.AzureKeyCredential(apiKey)));

        services.AddTransient<IDocumentExtractor, AzureDocIntelligenceExtractor>();
        return services;
    }
}
