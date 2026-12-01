using System.Text;

namespace SchoolTransport.Application.Common;

public static class DescricaoDeFalha
{
    private const int NiveisMaximos = 5;

    public static string De(Exception? excecao)
    {
        if (excecao is null)
            return "sem exceção";

        var texto = new StringBuilder();
        var atual = excecao;

        for (var nivel = 0; atual is not null && nivel < NiveisMaximos; nivel++, atual = atual.InnerException)
        {
            if (nivel > 0)
                texto.Append(" <- ");

            texto.Append(atual.GetType().FullName).Append(' ').Append(atual.StackTrace ?? "sem pilha");
        }

        return texto.ToString();
    }
}
