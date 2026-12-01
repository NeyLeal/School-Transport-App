using System.Text.RegularExpressions;

namespace SchoolTransport.Contracts.Validacao;

public static partial class TextoSeguro
{
    [GeneratedRegex(@"^[A-Za-z0-9.!#$%&'*+/=?^_`{|}~-]+@([A-Za-z0-9]([A-Za-z0-9-]{0,61}[A-Za-z0-9])?\.)+[A-Za-z]{2,}$", RegexOptions.NonBacktracking | RegexOptions.CultureInvariant)]
    private static partial Regex PadraoEmail();

    public static bool ContemCaractereInseguro(string texto)
    {
        foreach (var caractere in texto)
        {
            if (char.IsControl(caractere) || EhControleBidi(caractere))
                return true;
        }

        return false;
    }

    public static bool EmailValido(string email) =>
        email.Length <= LimitesContrato.Email && PadraoEmail().IsMatch(email);

    private static bool EhControleBidi(char caractere) =>
        caractere is >= '‪' and <= '‮'
        or >= '⁦' and <= '⁩'
        or '‎' or '‏' or '؜';
}
