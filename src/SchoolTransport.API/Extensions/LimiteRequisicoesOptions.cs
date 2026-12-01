using Microsoft.Extensions.Options;

namespace SchoolTransport.API.Extensions;

public class JanelaLimiteOptions
{
    public int Limite { get; set; }
    public int JanelaSegundos { get; set; }
}

public class LimiteRequisicoesOptions
{
    public const string Secao = "LimiteRequisicoes";

    public JanelaLimiteOptions Login { get; set; } = new() { Limite = 10, JanelaSegundos = 60 };
    public JanelaLimiteOptions Registro { get; set; } = new() { Limite = 5, JanelaSegundos = 3600 };
    public JanelaLimiteOptions Refresh { get; set; } = new() { Limite = 20, JanelaSegundos = 60 };
    public JanelaLimiteOptions Health { get; set; } = new() { Limite = 30, JanelaSegundos = 60 };
}

public class ValidadorLimiteRequisicoesOptions : IValidateOptions<LimiteRequisicoesOptions>
{
    public ValidateOptionsResult Validate(string? name, LimiteRequisicoesOptions options)
    {
        var politicas = new (string Nome, JanelaLimiteOptions? Janela)[]
        {
            (nameof(options.Login), options.Login),
            (nameof(options.Registro), options.Registro),
            (nameof(options.Refresh), options.Refresh),
            (nameof(options.Health), options.Health)
        };

        var erros = politicas
            .Where(x => x.Janela is null || x.Janela.Limite <= 0 || x.Janela.JanelaSegundos <= 0)
            .Select(x => $"{LimiteRequisicoesOptions.Secao}:{x.Nome} exige Limite e JanelaSegundos maiores que zero.")
            .ToList();

        return erros.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(erros);
    }
}
