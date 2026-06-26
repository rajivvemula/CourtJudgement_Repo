using CourtJudgment.PdfForms;
using Microsoft.Extensions.DependencyInjection;

namespace CourtJudgment.Reporting;

public static class ReportingServiceExtensions
{
    public static IServiceCollection AddReporting(this IServiceCollection services)
    {
        services.AddPdfForms();   // ID290Generator needs IPdfFormWriter
        services.AddTransient<ID290Generator, AcroFormD290Generator>();
        services.AddTransient<ExcelReportWriter>();
        return services;
    }
}
