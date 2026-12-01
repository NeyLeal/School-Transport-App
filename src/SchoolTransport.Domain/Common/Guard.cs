using System.Text.RegularExpressions;
using SchoolTransport.Domain.Exceptions;

namespace SchoolTransport.Domain.Common;

internal static partial class Guard
{
    [GeneratedRegex(@"^[A-Za-z0-9.!#$%&'*+/=?^_`{|}~-]+@([A-Za-z0-9]([A-Za-z0-9-]{0,61}[A-Za-z0-9])?\.)+[A-Za-z]{2,}$", RegexOptions.NonBacktracking | RegexOptions.CultureInvariant)]
    private static partial Regex PadraoEmail();

    public static string Obrigatorio(string? valor, string mensagem)
    {
        if (string.IsNullOrWhiteSpace(valor))
            throw new DomainException(mensagem);

        return valor.Trim();
    }

    public static string Obrigatorio(string? valor, string mensagem, int tamanhoMaximo)
    {
        var texto = Obrigatorio(valor, mensagem);

        if (texto.Length > tamanhoMaximo)
            throw new DomainException($"O texto deve ter no máximo {tamanhoMaximo} caracteres.");

        if (ContemCaractereInseguro(texto))
            throw new DomainException("O texto contém caracteres inválidos.");

        return texto;
    }

    public static Guid Obrigatorio(Guid valor, string mensagem)
    {
        if (valor == Guid.Empty)
            throw new DomainException(mensagem);

        return valor;
    }

    public static string Email(string? valor, string mensagem)
    {
        var email = Obrigatorio(valor, mensagem);

        if (email.Length > LimitesDeCampo.Email || !PadraoEmail().IsMatch(email))
            throw new DomainException(mensagem);

        return email.ToLowerInvariant();
    }

    internal static bool ContemCaractereInseguro(string texto)
    {
        foreach (var caractere in texto)
        {
            if (char.IsControl(caractere) || EhControleBidi(caractere))
                return true;
        }

        return false;
    }

    private static bool EhControleBidi(char caractere) =>
        caractere is >= '‪' and <= '‮'
        or >= '⁦' and <= '⁩'
        or '‎' or '‏' or '؜';
}
