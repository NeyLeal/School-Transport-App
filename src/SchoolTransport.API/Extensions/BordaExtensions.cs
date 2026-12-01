using System.Net;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.HttpsPolicy;
using Microsoft.Extensions.Options;

namespace SchoolTransport.API.Extensions;

public class HstsConfiguracaoOptions
{
    public const string Secao = "Hsts";
    public const int MaxAgeDiasMinimo = 365;

    public int MaxAgeDias { get; set; } = MaxAgeDiasMinimo;
}

public class ValidadorHstsConfiguracaoOptions : IValidateOptions<HstsConfiguracaoOptions>
{
    public ValidateOptionsResult Validate(string? name, HstsConfiguracaoOptions options) =>
        options.MaxAgeDias >= HstsConfiguracaoOptions.MaxAgeDiasMinimo
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail($"{HstsConfiguracaoOptions.Secao}:MaxAgeDias deve ser de pelo menos {HstsConfiguracaoOptions.MaxAgeDiasMinimo} dias.");
}

public static class BordaExtensions
{
    public const string SecaoProxies = "ForwardedHeaders:ProxiesConfiaveis";

    public static void ValidarHostsPermitidos(this IConfiguration configuration, bool desenvolvimento)
    {
        if (desenvolvimento)
            return;

        var hosts = (configuration["AllowedHosts"] ?? string.Empty)
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (hosts.Length == 0 || hosts.Contains("*"))
            throw new InvalidOperationException("AllowedHosts deve listar os hosts permitidos e não pode ser vazio nem '*' fora de Development.");
    }

    public static IReadOnlyList<string> LerProxiesConfiaveis(this IConfiguration configuration) =>
        (configuration.GetSection(SecaoProxies).Get<string[]>() ?? [])
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim())
            .ToList();

    public static void AplicarProxiesConfiaveis(this ForwardedHeadersOptions options, IReadOnlyList<string> proxies)
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        options.ForwardLimit = 1;
        options.KnownProxies.Clear();
        options.KnownIPNetworks.Clear();

        foreach (var proxy in proxies)
        {
            if (IPAddress.TryParse(proxy, out var endereco))
                options.KnownProxies.Add(endereco);
            else if (System.Net.IPNetwork.TryParse(proxy, out var rede))
                options.KnownIPNetworks.Add(rede);
            else
                throw new InvalidOperationException($"{SecaoProxies} contém um valor que não é IP nem rede CIDR.");
        }
    }

    public static IServiceCollection AddBorda(this IServiceCollection services, IConfiguration configuration)
    {
        var proxies = configuration.LerProxiesConfiaveis();

        if (proxies.Count > 0)
            services.Configure<ForwardedHeadersOptions>(options => options.AplicarProxiesConfiaveis(proxies));

        services.AddSingleton<IValidateOptions<HstsConfiguracaoOptions>, ValidadorHstsConfiguracaoOptions>();
        services.AddOptions<HstsConfiguracaoOptions>()
            .Bind(configuration.GetSection(HstsConfiguracaoOptions.Secao))
            .ValidateOnStart();
        services.AddOptions<HstsOptions>()
            .Configure<IOptions<HstsConfiguracaoOptions>>((hsts, configuracao) =>
            {
                hsts.MaxAge = TimeSpan.FromDays(configuracao.Value.MaxAgeDias);
                hsts.IncludeSubDomains = true;
                hsts.Preload = false;
            });

        return services;
    }

    public static IApplicationBuilder UseEncaminhamentoConfiavel(this IApplicationBuilder app, IConfiguration configuration) =>
        configuration.LerProxiesConfiaveis().Count > 0 ? app.UseForwardedHeaders() : app;

    public static IApplicationBuilder UseCabecalhosSeguros(this IApplicationBuilder app) =>
        app.Use(async (contexto, proximo) =>
        {
            contexto.Response.Headers.XContentTypeOptions = "nosniff";
            contexto.Response.Headers["Referrer-Policy"] = "no-referrer";
            await proximo();
        });
}
