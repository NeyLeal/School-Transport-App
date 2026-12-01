using Microsoft.Extensions.Options;
using SchoolTransport.Domain.Common;

namespace SchoolTransport.API.Extensions;

public class BloqueioLoginOptions
{
    public const string Secao = "BloqueioLogin";

    public int MaximoFalhas { get; set; } = 5;
    public int JanelaInicialMinutos { get; set; } = 15;
    public int TetoMinutos { get; set; } = 60;
    public int ReiniciarAposHoras { get; set; } = 24;

    public PoliticaBloqueioLogin ParaPolitica() => new(
        MaximoFalhas,
        TimeSpan.FromMinutes(JanelaInicialMinutos),
        TimeSpan.FromMinutes(TetoMinutos),
        TimeSpan.FromHours(ReiniciarAposHoras));
}

public class ValidadorBloqueioLoginOptions : IValidateOptions<BloqueioLoginOptions>
{
    public ValidateOptionsResult Validate(string? name, BloqueioLoginOptions options)
    {
        var erros = new List<string>();

        if (options.MaximoFalhas <= 0)
            erros.Add($"{BloqueioLoginOptions.Secao}:MaximoFalhas deve ser maior que zero.");

        if (options.JanelaInicialMinutos <= 0)
            erros.Add($"{BloqueioLoginOptions.Secao}:JanelaInicialMinutos deve ser maior que zero.");

        if (options.TetoMinutos < options.JanelaInicialMinutos)
            erros.Add($"{BloqueioLoginOptions.Secao}:TetoMinutos não pode ser menor que a janela inicial.");

        if (options.ReiniciarAposHoras <= 0 || TimeSpan.FromHours(options.ReiniciarAposHoras) < TimeSpan.FromMinutes(options.TetoMinutos))
            erros.Add($"{BloqueioLoginOptions.Secao}:ReiniciarAposHoras deve ser maior que zero e não menor que o teto.");

        return erros.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(erros);
    }
}

public static class BloqueioLoginExtensions
{
    public static IServiceCollection AddBloqueioLogin(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IValidateOptions<BloqueioLoginOptions>, ValidadorBloqueioLoginOptions>();
        services.AddOptions<BloqueioLoginOptions>()
            .Bind(configuration.GetSection(BloqueioLoginOptions.Secao))
            .ValidateOnStart();
        services.AddSingleton(sp => sp.GetRequiredService<IOptions<BloqueioLoginOptions>>().Value.ParaPolitica());

        return services;
    }
}
