using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace SchoolTransport.API.Extensions;

public static class ValidacaoExtensions
{
    public const string MensagemValorInvalido = "Valor inválido.";
    public const string MensagemCorpoInvalido = "O corpo da requisição é inválido.";
    public const string ChaveCorpo = "corpo";

    public static IMvcBuilder AddRespostaDeValidacaoSegura(this IMvcBuilder builder) =>
        builder
            .AddMvcOptions(options => options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true)
            .ConfigureApiBehaviorOptions(options => options.InvalidModelStateResponseFactory = CriarResposta);

    public static IActionResult CriarResposta(ActionContext contexto)
    {
        var erros = new Dictionary<string, string[]>();

        foreach (var (chave, entrada) in contexto.ModelState)
        {
            if (entrada.Errors.Count == 0)
                continue;

            var mensagens = entrada.Errors
                .Select(erro => ContemDetalheInterno(erro) ? MensagemParaChave(chave) : erro.ErrorMessage)
                .Distinct()
                .ToArray();

            var nome = NormalizarChave(chave);
            erros[nome] = erros.TryGetValue(nome, out var existentes) ? [.. existentes, .. mensagens] : mensagens;
        }

        var problema = new ValidationProblemDetails(erros)
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Um ou mais campos são inválidos."
        };

        return new BadRequestObjectResult(problema)
        {
            ContentTypes = { "application/problem+json" }
        };
    }

    private static bool ContemDetalheInterno(ModelError erro) =>
        erro.Exception is not null
        || string.IsNullOrWhiteSpace(erro.ErrorMessage)
        || erro.ErrorMessage.Contains("Path:", StringComparison.Ordinal)
        || erro.ErrorMessage.Contains("LineNumber", StringComparison.Ordinal)
        || erro.ErrorMessage.Contains("$.", StringComparison.Ordinal);

    private static string MensagemParaChave(string chave) =>
        NormalizarChave(chave) == ChaveCorpo ? MensagemCorpoInvalido : MensagemValorInvalido;

    private static string NormalizarChave(string chave)
    {
        var nome = chave.StartsWith("$.", StringComparison.Ordinal) ? chave[2..] : chave;
        nome = nome.TrimStart('$');

        if (string.IsNullOrWhiteSpace(nome))
            return ChaveCorpo;

        var separador = nome.IndexOfAny(['.', '[']);
        var primeiro = separador > 0 ? nome[..separador] : nome;

        return char.ToLowerInvariant(primeiro[0]) + primeiro[1..];
    }
}
