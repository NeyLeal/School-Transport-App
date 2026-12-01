namespace SchoolTransport.Domain.Common;

public sealed record PoliticaBloqueioLogin(
    int MaximoFalhas,
    TimeSpan JanelaInicial,
    TimeSpan Teto,
    TimeSpan ReiniciarApos)
{
    public static PoliticaBloqueioLogin Padrao { get; } = new(
        5,
        TimeSpan.FromMinutes(15),
        TimeSpan.FromMinutes(60),
        TimeSpan.FromHours(24));

    public TimeSpan CalcularJanela(int falhasConsecutivas)
    {
        var excesso = Math.Min(Math.Max(falhasConsecutivas - MaximoFalhas, 0), 20);
        var segundos = JanelaInicial.TotalSeconds * Math.Pow(2, excesso);

        return TimeSpan.FromSeconds(Math.Min(segundos, Teto.TotalSeconds));
    }
}
