using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace CourtJudgment.Rules;

/// <summary>
/// Loads rule definitions from all *.json files in a directory.
///
/// WHY discover files by glob?
///   Stage 2 adds new document types. Each type can have its own
///   rules file (e.g. config/rules/fl310-rules.json).
///   The loader picks them all up automatically — no code change needed.
/// </summary>
public static class RuleLoader
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public static IReadOnlyList<RuleDefinition> LoadFromDirectory(
        string rulesDirectory,
        ILogger? logger = null)
    {
        if (!Directory.Exists(rulesDirectory))
            throw new DirectoryNotFoundException($"Rules directory not found: {rulesDirectory}");

        var all = new List<RuleDefinition>();

        foreach (var file in Directory.GetFiles(rulesDirectory, "*.json"))
        {
            try
            {
                var json = File.ReadAllText(file);
                var rules = JsonSerializer.Deserialize<List<RuleDefinition>>(json, JsonOpts) ?? [];
                all.AddRange(rules);
                logger?.LogInformation("Loaded {Count} rules from {File}", rules.Count, Path.GetFileName(file));
            }
            catch (Exception ex)
            {
                logger?.LogError(ex, "Failed to load rules from {File}", file);
                throw;
            }
        }

        logger?.LogInformation("Total rules loaded: {Total} from {Dir}", all.Count, rulesDirectory);
        return all;
    }
}
