using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Routing;
using SchoolTransport.API.Extensions;
using SchoolTransport.API.Hubs;
using SchoolTransport.API.Services;
using SchoolTransport.Application.Common;

namespace SchoolTransport.UnitTests.TempoReal;

public class ViagensHubTests
{
    private readonly VinculosFake _vinculos = new();
    private readonly GruposFake _grupos = new();

    private static VinculoTempoReal Equipe(Guid motoristaId) => new(motoristaId, null, []);

    [Fact]
    public async Task Ajudante_com_vinculo_ativo_entra_no_grupo_do_motorista()
    {
        var motoristaId = Guid.NewGuid();
        _vinculos.Resposta = (_, _) => Equipe(motoristaId);
        var registro = Cenario.CriarRegistro(_grupos);
        var (hub, contexto) = Cenario.CriarHub(Cenario.Usuario(Guid.NewGuid(), "Ajudante", motoristaId), _vinculos, _grupos, registro);

        await hub.OnConnectedAsync();

        Assert.False(contexto.Abortada);
        Assert.True(_grupos.Contem(contexto.ConnectionId, ViagensHub.GrupoMotorista(motoristaId)));
    }

    [Fact]
    public async Task Ajudante_inativo_ou_removido_e_recusado_mesmo_com_token_valido()
    {
        var motoristaId = Guid.NewGuid();
        var registro = Cenario.CriarRegistro(_grupos);
        var (hub, contexto) = Cenario.CriarHub(Cenario.Usuario(Guid.NewGuid(), "Ajudante", motoristaId), _vinculos, _grupos, registro);

        await hub.OnConnectedAsync();

        Assert.True(contexto.Abortada);
        Assert.False(_grupos.TemAlgumGrupo(contexto.ConnectionId));
        Assert.Equal(0, registro.TotalUsuarios);
    }

    [Fact]
    public async Task Ajudante_com_claim_de_outro_motorista_e_recusado()
    {
        var motoristaReal = Guid.NewGuid();
        var motoristaForjado = Guid.NewGuid();
        _vinculos.Resposta = (_, _) => Equipe(motoristaReal);
        var registro = Cenario.CriarRegistro(_grupos);
        var (hub, contexto) = Cenario.CriarHub(Cenario.Usuario(Guid.NewGuid(), "Ajudante", motoristaForjado), _vinculos, _grupos, registro);

        await hub.OnConnectedAsync();

        Assert.True(contexto.Abortada);
        Assert.False(_grupos.Contem(contexto.ConnectionId, ViagensHub.GrupoMotorista(motoristaForjado)));
        Assert.False(_grupos.Contem(contexto.ConnectionId, ViagensHub.GrupoMotorista(motoristaReal)));
    }

    [Fact]
    public async Task Conexao_sem_identificacao_do_usuario_e_recusada()
    {
        var registro = Cenario.CriarRegistro(_grupos);
        var (hub, contexto) = Cenario.CriarHub(Cenario.Usuario(null, "Motorista", Guid.NewGuid()), _vinculos, _grupos, registro);

        await hub.OnConnectedAsync();

        Assert.True(contexto.Abortada);
        Assert.Equal(0, _vinculos.Consultas);
    }

    [Fact]
    public async Task Conexao_sem_usuario_autenticado_e_recusada()
    {
        var registro = Cenario.CriarRegistro(_grupos);
        var (hub, contexto) = Cenario.CriarHub(null, _vinculos, _grupos, registro);

        await hub.OnConnectedAsync();

        Assert.True(contexto.Abortada);
        Assert.Equal(0, _vinculos.Consultas);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Admin")]
    [InlineData("Desconhecido")]
    [InlineData("99")]
    public async Task Perfil_ausente_ou_desconhecido_e_recusado(string? perfil)
    {
        _vinculos.Resposta = (_, _) => Equipe(Guid.NewGuid());
        var registro = Cenario.CriarRegistro(_grupos);
        var (hub, contexto) = Cenario.CriarHub(Cenario.Usuario(Guid.NewGuid(), perfil, Guid.NewGuid()), _vinculos, _grupos, registro);

        await hub.OnConnectedAsync();

        Assert.True(contexto.Abortada);
        Assert.False(_grupos.TemAlgumGrupo(contexto.ConnectionId));
        Assert.Equal(0, registro.TotalUsuarios);
    }

    [Fact]
    public async Task Motorista_entra_somente_no_proprio_grupo()
    {
        var motoristaId = Guid.NewGuid();
        var outroMotorista = Guid.NewGuid();
        _vinculos.Resposta = (_, _) => Equipe(motoristaId);
        var registro = Cenario.CriarRegistro(_grupos);
        var (hub, contexto) = Cenario.CriarHub(Cenario.Usuario(Guid.NewGuid(), "Motorista", motoristaId), _vinculos, _grupos, registro);

        await hub.OnConnectedAsync();

        Assert.True(_grupos.Contem(contexto.ConnectionId, ViagensHub.GrupoMotorista(motoristaId)));
        Assert.False(_grupos.Contem(contexto.ConnectionId, ViagensHub.GrupoMotorista(outroMotorista)));
    }

    [Fact]
    public async Task Motorista_com_claim_de_outro_motorista_e_recusado()
    {
        _vinculos.Resposta = (_, _) => Equipe(Guid.NewGuid());
        var registro = Cenario.CriarRegistro(_grupos);
        var (hub, contexto) = Cenario.CriarHub(Cenario.Usuario(Guid.NewGuid(), "Motorista", Guid.NewGuid()), _vinculos, _grupos, registro);

        await hub.OnConnectedAsync();

        Assert.True(contexto.Abortada);
        Assert.False(_grupos.TemAlgumGrupo(contexto.ConnectionId));
    }

    [Fact]
    public async Task Responsavel_entra_somente_nos_alunos_vinculados_no_banco_com_uma_consulta()
    {
        var responsavelId = Guid.NewGuid();
        var alunoA = Guid.NewGuid();
        var alunoB = Guid.NewGuid();
        var alunoAlheio = Guid.NewGuid();
        _vinculos.Resposta = (_, _) => new VinculoTempoReal(null, responsavelId, [alunoA, alunoB]);
        var registro = Cenario.CriarRegistro(_grupos);
        var (hub, contexto) = Cenario.CriarHub(Cenario.Usuario(Guid.NewGuid(), "Responsavel", null, responsavelId), _vinculos, _grupos, registro);

        await hub.OnConnectedAsync();

        Assert.True(_grupos.Contem(contexto.ConnectionId, ViagensHub.GrupoAluno(alunoA)));
        Assert.True(_grupos.Contem(contexto.ConnectionId, ViagensHub.GrupoAluno(alunoB)));
        Assert.False(_grupos.Contem(contexto.ConnectionId, ViagensHub.GrupoAluno(alunoAlheio)));
        Assert.Equal(1, _vinculos.Consultas);
    }

    [Fact]
    public async Task Responsavel_com_claim_de_outro_responsavel_e_recusado()
    {
        _vinculos.Resposta = (_, _) => new VinculoTempoReal(null, Guid.NewGuid(), [Guid.NewGuid()]);
        var registro = Cenario.CriarRegistro(_grupos);
        var (hub, contexto) = Cenario.CriarHub(Cenario.Usuario(Guid.NewGuid(), "Responsavel", null, Guid.NewGuid()), _vinculos, _grupos, registro);

        await hub.OnConnectedAsync();

        Assert.True(contexto.Abortada);
        Assert.False(_grupos.TemAlgumGrupo(contexto.ConnectionId));
    }

    [Fact]
    public async Task Aluno_vinculado_depois_entra_no_grupo_ao_reconectar()
    {
        var responsavelId = Guid.NewGuid();
        var alunoA = Guid.NewGuid();
        var alunoNovo = Guid.NewGuid();
        var alunos = new List<Guid> { alunoA };
        _vinculos.Resposta = (_, _) => new VinculoTempoReal(null, responsavelId, alunos.ToList());
        var registro = Cenario.CriarRegistro(_grupos);
        var usuario = Cenario.Usuario(Guid.NewGuid(), "Responsavel", null, responsavelId);
        var (primeiroHub, primeira) = Cenario.CriarHub(usuario, _vinculos, _grupos, registro);
        await primeiroHub.OnConnectedAsync();

        alunos.Add(alunoNovo);
        var (segundoHub, segunda) = Cenario.CriarHub(usuario, _vinculos, _grupos, registro);
        await segundoHub.OnConnectedAsync();

        Assert.False(_grupos.Contem(primeira.ConnectionId, ViagensHub.GrupoAluno(alunoNovo)));
        Assert.True(_grupos.Contem(segunda.ConnectionId, ViagensHub.GrupoAluno(alunoNovo)));
    }

    [Fact]
    public async Task Ajudante_removido_durante_a_conexao_e_desconectado_e_nao_recebe_eventos()
    {
        var usuarioId = Guid.NewGuid();
        var motoristaId = Guid.NewGuid();
        _vinculos.Resposta = (_, _) => Equipe(motoristaId);
        var registro = Cenario.CriarRegistro(_grupos);
        var (hub, contexto) = Cenario.CriarHub(Cenario.Usuario(usuarioId, "Ajudante", motoristaId), _vinculos, _grupos, registro);
        await hub.OnConnectedAsync();
        Assert.Single(_grupos.Destinatarios(ViagensHub.GrupoMotorista(motoristaId), id => id == contexto.ConnectionId && !contexto.Abortada));

        await registro.EncerrarConexoesDoUsuarioAsync(usuarioId);

        Assert.True(contexto.Abortada);
        Assert.Empty(_grupos.Destinatarios(ViagensHub.GrupoMotorista(motoristaId), id => id == contexto.ConnectionId && !contexto.Abortada));

        await hub.OnDisconnectedAsync(null);

        Assert.Equal(0, registro.TotalUsuarios);
    }

    [Fact]
    public async Task Duas_conexoes_do_mesmo_usuario_sao_encerradas_e_o_registro_esvazia_ao_desconectar()
    {
        var usuarioId = Guid.NewGuid();
        var motoristaId = Guid.NewGuid();
        _vinculos.Resposta = (_, _) => Equipe(motoristaId);
        var registro = Cenario.CriarRegistro(_grupos);
        var usuario = Cenario.Usuario(usuarioId, "Ajudante", motoristaId);
        var (hubA, contextoA) = Cenario.CriarHub(usuario, _vinculos, _grupos, registro);
        var (hubB, contextoB) = Cenario.CriarHub(usuario, _vinculos, _grupos, registro);
        await hubA.OnConnectedAsync();
        await hubB.OnConnectedAsync();

        await registro.EncerrarConexoesDoUsuarioAsync(usuarioId);

        Assert.True(contextoA.Abortada);
        Assert.True(contextoB.Abortada);

        await hubA.OnDisconnectedAsync(null);
        await hubB.OnDisconnectedAsync(null);

        Assert.Equal(0, registro.TotalUsuarios);
    }

    [Fact]
    public async Task Encerrar_conexoes_nao_afeta_outros_usuarios()
    {
        var motoristaId = Guid.NewGuid();
        _vinculos.Resposta = (_, _) => Equipe(motoristaId);
        var registro = Cenario.CriarRegistro(_grupos);
        var removido = Guid.NewGuid();
        var (hubRemovido, contextoRemovido) = Cenario.CriarHub(Cenario.Usuario(removido, "Ajudante", motoristaId), _vinculos, _grupos, registro);
        var (hubOutro, contextoOutro) = Cenario.CriarHub(Cenario.Usuario(Guid.NewGuid(), "Ajudante", motoristaId), _vinculos, _grupos, registro);
        await hubRemovido.OnConnectedAsync();
        await hubOutro.OnConnectedAsync();

        await registro.EncerrarConexoesDoUsuarioAsync(removido);

        Assert.True(contextoRemovido.Abortada);
        Assert.False(contextoOutro.Abortada);
    }

    [Fact]
    public async Task Responsavel_desvinculado_de_um_aluno_para_de_receber_so_desse_aluno()
    {
        var usuarioId = Guid.NewGuid();
        var responsavelId = Guid.NewGuid();
        var alunoA = Guid.NewGuid();
        var alunoB = Guid.NewGuid();
        _vinculos.Resposta = (_, _) => new VinculoTempoReal(null, responsavelId, [alunoA, alunoB]);
        var registro = Cenario.CriarRegistro(_grupos);
        var (hub, contexto) = Cenario.CriarHub(Cenario.Usuario(usuarioId, "Responsavel", null, responsavelId), _vinculos, _grupos, registro);
        await hub.OnConnectedAsync();

        await registro.RemoverAlunoDosGruposAsync(usuarioId, alunoA);

        Assert.False(_grupos.Contem(contexto.ConnectionId, ViagensHub.GrupoAluno(alunoA)));
        Assert.True(_grupos.Contem(contexto.ConnectionId, ViagensHub.GrupoAluno(alunoB)));
        Assert.False(contexto.Abortada);
    }

    [Fact]
    public async Task Logs_do_hub_nao_contem_nome_email_nem_token()
    {
        var logHub = new LogCapturado<ViagensHub>();
        var logRegistro = new LogCapturado<RegistroConexoesViagens>();
        var registro = Cenario.CriarRegistro(_grupos, logRegistro);
        var usuarioId = Guid.NewGuid();
        var (recusado, _) = Cenario.CriarHub(
            Cenario.Usuario(Guid.NewGuid(), "Ajudante", Guid.NewGuid(), null, "Maria Silva", "maria@exemplo.com"),
            _vinculos,
            _grupos,
            registro,
            logHub);
        var motoristaId = Guid.NewGuid();
        _vinculos.Resposta = (id, _) => id == usuarioId ? Equipe(motoristaId) : null;
        var (conectado, _) = Cenario.CriarHub(
            Cenario.Usuario(usuarioId, "Ajudante", motoristaId, null, "Maria Silva", "maria@exemplo.com"),
            _vinculos,
            _grupos,
            registro,
            logHub);

        await recusado.OnConnectedAsync();
        await conectado.OnConnectedAsync();
        await registro.EncerrarConexoesDoUsuarioAsync(usuarioId);

        var todas = string.Join('\n', logHub.Mensagens.Concat(logRegistro.Mensagens));
        Assert.NotEmpty(logHub.Mensagens);
        Assert.NotEmpty(logRegistro.Mensagens);
        Assert.DoesNotContain("Maria", todas);
        Assert.DoesNotContain("maria@exemplo.com", todas);
        Assert.DoesNotContain("access_token", todas);
        Assert.Contains(usuarioId.ToString(), todas);
    }

    [Fact]
    public void Hub_encerra_a_conexao_quando_o_token_vence()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddSignalR();
        var app = builder.Build();

        app.MapHubViagens();

        var opcoes = ((IEndpointRouteBuilder)app).DataSources
            .SelectMany(d => d.Endpoints)
            .Select(e => e.Metadata.GetMetadata<HttpConnectionDispatcherOptions>())
            .First(o => o is not null);
        Assert.True(opcoes!.CloseOnAuthenticationExpiration);
    }
}
