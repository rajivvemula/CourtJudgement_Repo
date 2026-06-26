using Microsoft.Extensions.DependencyInjection;

namespace CourtJudgment.Cms;

public static class CmsServiceExtensions
{
    public static IServiceCollection AddStubCms(this IServiceCollection services)
    {
        services.AddTransient<ICmsDataSource, StubCmsDataSource>();
        return services;
    }
}
