using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using CourtJudgment.Extraction;
using CourtJudgment.Mapping;
using CourtJudgment.Rules;

namespace CourtJudgment.Pipeline;

public static class PipelineServiceExtensions
{
    /// <summary>
    /// Registers EtlRunner as a transient service.
    ///
    /// Transient (not singleton) because each run operates on a different stream
    /// and the runner holds no state between calls — it's safe for concurrent Blazor requests.
    /// </summary>
    public static IServiceCollection AddEtlRunner(
        this IServiceCollection services,
        string outputDirectory)
    {
        services.AddTransient<EtlRunner>(sp => new EtlRunner(
            extractor: sp.GetRequiredService<IDocumentExtractor>(),
            ruleEngine: sp.GetRequiredService<IRuleEngine>(),
            mapper: sp.GetRequiredService<ID290Mapper>(),
            logger: sp.GetRequiredService<ILogger<EtlRunner>>(),
            outputDirectory: outputDirectory
        ));
        return services;
    }
}
