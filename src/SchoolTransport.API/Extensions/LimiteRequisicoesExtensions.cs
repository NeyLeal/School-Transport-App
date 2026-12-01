using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace SchoolTransport.API.Extensions;

public static class PoliticasLimite
{
    public const string Login = "login";
    public const string Registro = "registro";
    public const string Refresh = "refresh";
    public const string Health = "health";
}

public static class LimiteRequisicoesExtensions
{
    public static IServiceCollection AddLimiteRequisicoes(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IValidateOptions<LimiteRequisicoesOptions>, ValidadorLimiteRequisicoesOptions>();
        services.AddOptions<LimiteRequisicoesOptions>()
            .Bind(configuration.GetSection(LimiteRequisicoesOptions.Secao))
            .ValidateOnStart();

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<AvisoDeLimiteExcedido>();

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(PoliticasLimite.Login, contexto => Particionar(contexto, Limites(contexto).Login));
            options.AddPolicy(PoliticasLimite.Registro, contexto => Particionar(contexto, Limites(contexto).Registro));
            options.AddPolicy(PoliticasLimite.Refresh, contexto => Particionar(contexto, Limites(contexto).Refresh));
            options.AddPolicy(PoliticasLimite.Health, contexto => Particionar(contexto, Limites(contexto).Health));
            options.OnRejected = RejeitarAsync;
        });

        return services;
    }

    public static RateLimitPartition<string> Particionar(HttpContext contexto, JanelaLimiteOptions janela) =>
        RateLimitPartition.GetFixedWindowLimiter(
            ChaveParticaoIp.Obter(contexto.Connection.RemoteIpAddress),
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = janela.Limite,
                Window = TimeSpan.FromSeconds(janela.JanelaSegundos),
                QueueLimit = 0,
                AutoReplenishment = true
            });

    private static LimiteRequisicoesOptions Limites(HttpContext contexto) =>
        contexto.RequestServices.GetRequiredService<IOptions<LimiteRequisicoesOptions>>().Value;

    private static async ValueTask RejeitarAsync(OnRejectedContext contexto, CancellationToken cancellationToken)
    {
        var http = contexto.HttpContext;
        http.Response.StatusCode = StatusCodes.Status429TooManyRequests;

        if (contexto.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
            http.Response.Headers.RetryAfter = Math.Ceiling(retryAfter.TotalSeconds).ToString(CultureInfo.InvariantCulture);

        RegistrarAviso(http);

        await http.RequestServices.GetRequiredService<IProblemDetailsService>().TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = http,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status429TooManyRequests,
                Title = "Muitas requisições",
                Detail = "Tente novamente mais tarde."
            }
        });
    }

    private static void RegistrarAviso(HttpContext http)
    {
        try
        {
            var politica = AvisoDeLimiteExcedido.Normalizar(
                http.GetEndpoint()?.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName);

            if (!http.RequestServices.GetRequiredService<AvisoDeLimiteExcedido>().TentarAvisar(politica, out var suprimidas))
                return;

            http.RequestServices.GetRequiredService<ILoggerFactory>()
                .CreateLogger("SchoolTransport.API.LimiteRequisicoes")
                .LogWarning(
                    "Requisição rejeitada pelo limite de requisições. Politica={Politica} Suprimidas={Suprimidas}",
                    politica,
                    suprimidas);
        }
        catch (Exception)
        {
        }
    }
}