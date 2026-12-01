using SchoolTransport.Domain.Common;
using SchoolTransport.Domain.Entities;
using SchoolTransport.Domain.Enums;

namespace SchoolTransport.UnitTests.Domain;

public class UsuarioBloqueioLoginTests
{
    private static readonly DateTime Inicio = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
    private static readonly PoliticaBloqueioLogin Politica = PoliticaBloqueioLogin.Padrao;

    private static Usuario NovoUsuario() => new("Ana", "ana@teste.com", "hash", PerfilUsuario.Motorista);

    [Fact]
    public void Usuario_novo_nao_esta_bloqueado()
    {
        var usuario = NovoUsuario();

        Assert.Equal(0, usuario.FalhasLogin);
        Assert.Null(usuario.BloqueadoAte);
        Assert.False(usuario.EstaBloqueado(Inicio));
    }

    [Fact]
    public void Nao_deve_bloquear_antes_do_limite_de_falhas()
    {
        var usuario = NovoUsuario();

        for (var i = 1; i < Politica.MaximoFalhas; i++)
            Assert.False(usuario.RegistrarFalhaLogin(Inicio.AddSeconds(i), Politica));

        Assert.False(usuario.EstaBloqueado(Inicio.AddMinutes(1)));
    }

    [Fact]
    public void Deve_bloquear_na_falha_que_atinge_o_limite_pela_janela_inicial()
    {
        var usuario = NovoUsuario();

        for (var i = 1; i < Politica.MaximoFalhas; i++)
            usuario.RegistrarFalhaLogin(Inicio, Politica);

        var bloqueou = usuario.RegistrarFalhaLogin(Inicio, Politica);

        Assert.True(bloqueou);
        Assert.Equal(Inicio + Politica.JanelaInicial, usuario.BloqueadoAte);
        Assert.True(usuario.EstaBloqueado(Inicio.AddMinutes(14)));
        Assert.False(usuario.EstaBloqueado(Inicio.AddMinutes(15)));
    }

    [Fact]
    public void Janela_deve_crescer_a_cada_falha_apos_o_limite()
    {
        var usuario = NovoUsuario();

        for (var i = 0; i < Politica.MaximoFalhas; i++)
            usuario.RegistrarFalhaLogin(Inicio, Politica);

        var depoisDaPrimeiraJanela = Inicio.AddMinutes(16);
        usuario.RegistrarFalhaLogin(depoisDaPrimeiraJanela, Politica);

        Assert.Equal(depoisDaPrimeiraJanela + TimeSpan.FromMinutes(30), usuario.BloqueadoAte);
    }

    [Fact]
    public void Janela_nunca_deve_passar_do_teto()
    {
        var usuario = NovoUsuario();
        var agora = Inicio;

        for (var i = 0; i < 40; i++)
        {
            usuario.RegistrarFalhaLogin(agora, Politica);
            Assert.True(usuario.BloqueadoAte is null || usuario.BloqueadoAte.Value - agora <= Politica.Teto);
            agora = agora.AddMinutes(61);
        }

        Assert.Equal(Politica.Teto, usuario.BloqueadoAte!.Value - usuario.UltimaFalhaLoginEm!.Value);
    }

    [Fact]
    public void Contador_deve_reiniciar_apos_periodo_sem_falhas()
    {
        var usuario = NovoUsuario();

        for (var i = 0; i < Politica.MaximoFalhas - 1; i++)
            usuario.RegistrarFalhaLogin(Inicio, Politica);

        var bloqueou = usuario.RegistrarFalhaLogin(Inicio + Politica.ReiniciarApos, Politica);

        Assert.False(bloqueou);
        Assert.Equal(1, usuario.FalhasLogin);
        Assert.Null(usuario.BloqueadoAte);
    }

    [Fact]
    public void Deve_zerar_contador_e_bloqueio()
    {
        var usuario = NovoUsuario();

        for (var i = 0; i < Politica.MaximoFalhas; i++)
            usuario.RegistrarFalhaLogin(Inicio, Politica);

        usuario.ZerarFalhasLogin();

        Assert.Equal(0, usuario.FalhasLogin);
        Assert.Null(usuario.BloqueadoAte);
        Assert.Null(usuario.UltimaFalhaLoginEm);
        Assert.False(usuario.EstaBloqueado(Inicio));
    }
}
