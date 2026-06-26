using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CourtJudgment.Rules;

public static class RulesServiceExtensions
{
    /// <summary>
    /// Registers IRuleEngine as a singleton loaded from the given directory.
    ///
    /// WHY singleton?
    ///   Rules are loaded once at startup and never change during a run.
    ///   Singleton avoids reloading the JSON files on every pipeline call.
    ///   If you want live-reload (e.g. edit rules without restarting), switch
    ///   to a scoped factory that checks file modification timestamps.
    /// </summary>
    public static IServiceCollection AddRuleEngine(
        this IServiceCollection services,
        string rulesDirectory)
    {
        services.AddSingleton<IRuleEngine>(sp =>
        {
            var logger = sp.GetRequiredService<ILogger<DeclarativeRuleEngine>>();
            // RuleLoader is static; use a generic ILogger for its log messages
            var loaderLogger = sp.GetService<ILogger<DeclarativeRuleEngine>>();

            var rules = RuleLoader.LoadFromDirectory(rulesDirectory, loaderLogger);
            return new DeclarativeRuleEngine(rules, logger);
        });

        return services;
    }
}
