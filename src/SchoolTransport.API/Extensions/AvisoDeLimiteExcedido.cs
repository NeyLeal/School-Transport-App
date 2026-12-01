namespace SchoolTransport.API.Extensions;

public sealed class AvisoDeLimiteExcedido(TimeProvider relogio)
{
    public const string PoliticaDesconhecida = "desconhecida";

    private static readonly TimeSpan Janela = TimeSpan.FromMinutes(1);

    private static readonly string[] Politicas =
    [
        PoliticasLimite.Login,
        PoliticasLimite.Registro,
        PoliticasLimite.Refresh,
        PoliticasLimite.Health,
        PoliticaDesconhecida
    ];

    private readonly object _trava = new();
    private readonly DateTimeOffset?[] _inicios = new DateTimeOffset?[Politicas.Length];
    private readonly long[] _suprimidas = new long[Politicas.Length];

    public static string Normalizar(string? politica)
    {
        var indice = Array.IndexOf(Politicas, politica);
        return indice < 0 ? PoliticaDesconhecida : Politicas[indice];
    }

    public bool TentarAvisar(string? politica, out long suprimidas)
    {
        var indice = Array.IndexOf(Politicas, Normalizar(politica));
        var agora = relogio.GetUtcNow();

        lock (_trava)
        {
            if (_inicios[indice] is { } inicio && agora - inicio < Janela)
            {
                _suprimidas[indice]++;
                suprimidas = 0;
                return false;
            }

            suprimidas = _suprimidas[indice];
            _suprimidas[indice] = 0;
            _inicios[indice] = agora;
            return true;
        }
    }
}
