using SchoolTransport.API.Extensions;

namespace SchoolTransport.UnitTests.Logs;

public class AvisoDeLimiteExcedidoTests
{
    private readonly RelogioManual relogio = new();

    [Fact]
    public void Cem_rejeicoes_simultaneas_na_mesma_janela_devem_gerar_um_aviso()
    {
        var aviso = new AvisoDeLimiteExcedido(relogio);
        var avisos = 0;

        Parallel.For(0, 100, _ =>
        {
            if (aviso.TentarAvisar(PoliticasLimite.Login, out _))
                Interlocked.Increment(ref avisos);
        });

        Assert.Equal(1, avisos);
    }

    [Fact]
    public void Apos_a_janela_o_novo_aviso_deve_trazer_as_suprimidas()
    {
        var aviso = new AvisoDeLimiteExcedido(relogio);

        for (var i = 0; i < 100; i++)
            aviso.TentarAvisar(PoliticasLimite.Login, out _);

        relogio.Avancar(TimeSpan.FromMinutes(1));

        Assert.True(aviso.TentarAvisar(PoliticasLimite.Login, out var suprimidas));
        Assert.Equal(99, suprimidas);
    }

    [Fact]
    public void Antes_do_fim_da_janela_nao_deve_avisar_de_novo()
    {
        var aviso = new AvisoDeLimiteExcedido(relogio);
        aviso.TentarAvisar(PoliticasLimite.Login, out _);

        relogio.Avancar(TimeSpan.FromSeconds(59));

        Assert.False(aviso.TentarAvisar(PoliticasLimite.Login, out _));
    }

    [Fact]
    public void Politicas_diferentes_devem_avisar_de_forma_independente()
    {
        var aviso = new AvisoDeLimiteExcedido(relogio);

        Assert.True(aviso.TentarAvisar(PoliticasLimite.Login, out _));
        Assert.True(aviso.TentarAvisar(PoliticasLimite.Registro, out _));
        Assert.False(aviso.TentarAvisar(PoliticasLimite.Login, out _));
        Assert.False(aviso.TentarAvisar(PoliticasLimite.Registro, out _));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("qualquer-coisa-do-atacante")]
    public void Politica_fora_do_conjunto_deve_usar_a_desconhecida(string? politica)
    {
        var aviso = new AvisoDeLimiteExcedido(relogio);

        Assert.Equal(AvisoDeLimiteExcedido.PoliticaDesconhecida, AvisoDeLimiteExcedido.Normalizar(politica));
        Assert.True(aviso.TentarAvisar(politica, out _));
        Assert.False(aviso.TentarAvisar("outro-valor", out _));
    }

    private sealed class RelogioManual : TimeProvider
    {
        private DateTimeOffset _agora = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => _agora;

        public void Avancar(TimeSpan tempo) => _agora += tempo;
    }
}
