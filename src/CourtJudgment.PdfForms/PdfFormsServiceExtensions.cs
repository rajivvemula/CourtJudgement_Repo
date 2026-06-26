using CourtJudgment.PdfForms.Interfaces;
using Microsoft.Extensions.DependencyInjection;

namespace CourtJudgment.PdfForms;

/// <summary>
/// Extension method pattern for Microsoft.Extensions.DependencyInjection.
///
/// CONCEPT — why extension methods on IServiceCollection?
///   Instead of each host (CLI, Blazor) having to know which concrete
///   class implements which interface, each project exposes one
///   "AddXxx()" method. The host just calls AddPdfForms() and the
///   wiring is encapsulated here.
///
///   Transient = a new instance every time one is requested.
///   For stateless services (no shared mutable fields) this is safest.
/// </summary>
public static class PdfFormsServiceExtensions
{
    public static IServiceCollection AddPdfForms(this IServiceCollection services)
    {
        services.AddTransient<IPdfFormReader, ITextPdfFormReader>();
        services.AddTransient<IPdfFormWriter, ITextPdfFormWriter>();
        return services;
    }
}
