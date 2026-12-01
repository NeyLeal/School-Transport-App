using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using SchoolTransport.Infrastructure.Persistence;

namespace SchoolTransport.API.Extensions;

public class BancoHealthCheck(SchoolTransportDbContext context, ILogger<BancoHealthCheck> logger) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext checkContext, CancellationToken cancellationToken = default)
    {
        try
        {
            return await context.Database.CanConnectAsync(cancellationToken)
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Unhealthy();
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Banco de dados indisponível na verificação de prontidão.");
            return HealthCheckResult.Unhealthy();
        }
    }
}

public static class HealthExtensions
{
    public const string TagProntidao = "pronto";

    public static IServiceCollection AddSaude(this IServiceCollection services)
    {
        services.AddHealthChecks()
            .AddCheck<BancoHealthCheck>("banco", tags: [TagProntidao]);

        return services;
    }

    public static IEndpointRouteBuilder MapSaude(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapHealthChecks("/health/live", new HealthCheckOptions
        {
            Predicate = _ => false,
            ResponseWriter = EscreverStatusAsync
        });

        endpoints.MapHealthChecks("/health/ready", new HealthCheckOptions
        {
            Predicate = registro => registro.Tags.Contains(TagProntidao),
            ResponseWriter = EscreverStatusAsync
        }).RequireRateLimiting(PoliticasLimite.Health);

        return endpoints;
    }

    private static Task EscreverStatusAsync(HttpContext contexto, HealthReport relatorio)
    {
        contexto.Response.ContentType = "text/plain";
        return contexto.Response.WriteAsync(relatorio.Status.ToString());
    }
}
