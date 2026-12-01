using System.Text;
using SchoolTransport.Domain.Exceptions;

namespace SchoolTransport.Application.Common;

internal static class Senha
{
    public const int TamanhoMinimo = 8;
    public const int BytesMaximos = 72;
    public const string CodigoCurta = "senha_curta";
    public const string CodigoLonga = "senha_longa";
    public const string CodigoComum = "senha_comum";

    public static void Validar(string? senha)
    {
        if (senha is null || senha.Length < TamanhoMinimo)
            throw new DomainException($"A senha deve ter pelo menos {TamanhoMinimo} caracteres.", CodigoCurta);

        if (Encoding.UTF8.GetByteCount(senha) > BytesMaximos)
            throw new DomainException($"A senha é longa demais. O máximo é de {BytesMaximos} bytes em UTF-8 (acentos e emojis ocupam mais de 1 byte).", CodigoLonga);

        if (SenhasComuns.EhComum(senha) || EhSequenciaTrivial(senha))
            throw new DomainException("Esta senha é muito comum. Escolha outra.", CodigoComum);
    }

    public static string NormalizarEmail(string? email) => (email ?? string.Empty).Trim().ToLowerInvariant();

    private static bool EhSequenciaTrivial(string senha)
    {
        var mesmoCaractere = true;
        var crescente = true;
        var decrescente = true;

        for (var i = 1; i < senha.Length; i++)
        {
            var anterior = char.ToLowerInvariant(senha[i - 1]);
            var atual = char.ToLowerInvariant(senha[i]);

            mesmoCaractere &= atual == anterior;
            crescente &= atual == anterior + 1;
            decrescente &= atual == anterior - 1;
        }

        return mesmoCaractere || crescente || decrescente;
    }
}
