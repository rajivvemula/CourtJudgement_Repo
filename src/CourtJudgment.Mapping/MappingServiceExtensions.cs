using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CourtJudgment.Mapping;

public static class MappingServiceExtensions
{
    public static IServiceCollection AddD290Mapper(
        this IServiceCollection services,
        string mappingConfigPath)
    {
        services.AddSingleton<ID290Mapper>(sp =>
        {
            var config = D290Mapper.LoadFromFile(mappingConfigPath);
            var logger = sp.GetRequiredService<ILogger<D290Mapper>>();
            return new D290Mapper(config, logger);
        });
        return services;
    }
}
